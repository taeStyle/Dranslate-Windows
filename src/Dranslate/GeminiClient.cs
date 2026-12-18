// Gemini 연결. 번역문은 만들어지는 대로(스트리밍) 조금씩 보여 준다.
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using Dranslate.Core;

namespace Dranslate;

internal sealed class GeminiException(string message) : Exception(message);

internal static class GeminiClient
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    /// <summary>번역 하나에 기다리는 최대 시간.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(45);
    /// <summary>첫 글자가 이 안에 안 오면 서버가 붐비는 것으로 보고 다른 Flash-Lite 로 한 번 바꿔 보낸다.</summary>
    private static readonly TimeSpan FirstLimit = TimeSpan.FromSeconds(12);

    /// <summary>설정대로라면 쓸 모델.</summary>
    public static string Model => Gemini.Resolve(App.Settings.GeminiModel, App.Settings.GeminiModels);

    /// <summary>마지막 번역에 실제로 쓴 모델(늦어서 바꿨으면 바꾼 모델).</summary>
    public static string? LastModel { get; private set; }

    private static HttpRequestMessage Request(string path, string key, string? body = null)
    {
        var r = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, $"{Gemini.Base}/{path}");
        r.Headers.Add("x-goog-api-key", key);
        if (body != null) r.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return r;
    }

    private static GeminiException NetworkError(Exception e, CancellationToken userCancel) =>
        e is OperationCanceledException && !userCancel.IsCancellationRequested
            ? new GeminiException(Gemini.Timeout) : new GeminiException(Gemini.Offline);

    /// <summary>한 모델로 해 본 결과. Slow 면 다른 모델로 다시 보내 볼 만하다(아직 아무 글자도 안 보였다).</summary>
    private sealed record Attempt(string? Text, GeminiException? Error, bool Slow);

    /// <summary>번역문이 만들어지는 대로 onText 로 보내고(화면 스레드에서), 다 되면 전체를 돌려준다.
    /// 첫 글자가 늦거나 서버가 잠시 안 되면 다른 Flash-Lite 로 한 번 더 보낸다.</summary>
    public static async Task<string> TranslateAsync(string text, string target, Action<string> onText, CancellationToken ct,
                                                    string? replyTo = null)
    {
        var key = KeyStore.Get();
        if (string.IsNullOrEmpty(key)) throw new GeminiException(Gemini.NoKey);
        var model = Model;
        LastModel = model;
        var a = await TryModelAsync(model, key, text, target, onText, ct, replyTo);
        if (a.Slow && Gemini.Fallback(model, App.Settings.GeminiModels) is { } other)
        {
            App.Log($"gemini: {model} slow or busy, trying {other}");
            LastModel = other;
            var b = await TryModelAsync(other, key, text, target, onText, ct, replyTo);
            if (b.Text != null) return b.Text;
            throw b.Error!;
        }
        if (a.Text != null) return a.Text;
        throw a.Error!;
    }

    private static async Task<Attempt> TryModelAsync(string model, string key, string text, string target,
                                                     Action<string> onText, CancellationToken ct, string? replyTo)
    {
        var path = $"models/{model}:streamGenerateContent?alt=sse";
        var clock = Stopwatch.StartNew();

        // 생각 단계가 길면 번역이 한참 늦게 뜬다. 가장 짧은 설정부터 보내고, 그 모델이 모르는 값이면 다음 것으로.
        // 통한 설정은 모델마다 기억해 둔다.
        var order = Enumerable.Range(0, Gemini.ThinkingChoices.Length).ToList();
        if (App.Settings.Thinking.TryGetValue(model, out var remembered) && remembered < order.Count)
        {
            order.Remove(remembered);
            order.Insert(0, remembered);
        }

        var last = new GeminiException(Gemini.ErrorMessage(0, ""));
        foreach (var i in order)
        {
            using var overall = CancellationTokenSource.CreateLinkedTokenSource(ct);
            overall.CancelAfter(Limit);
            // 첫 글자까지만 짧게 기다린다. 글자가 오기 시작하면 이 한도는 푼다.
            using var first = CancellationTokenSource.CreateLinkedTokenSource(overall.Token);
            first.CancelAfter(FirstLimit);
            HttpResponseMessage resp;
            try
            {
                resp = await Http.SendAsync(Request(path, key, Gemini.Body(text, target, Gemini.ThinkingChoices[i], replyTo)),
                                            HttpCompletionOption.ResponseHeadersRead, first.Token);
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                App.Log($"gemini: {model} no answer after {clock.ElapsedMilliseconds} ms ({e.GetType().Name})");
                var err = NetworkError(e, ct);
                return new Attempt(null, err, e is OperationCanceledException);
            }
            using (resp)
            {
                var status = (int)resp.StatusCode;
                App.Log($"gemini: {model} thinking={Gemini.ThinkingChoices[i] ?? "none"} status={status} headers={clock.ElapsedMilliseconds} ms");
                if (status != 200)
                {
                    string body;
                    try { body = await resp.Content.ReadAsStringAsync(overall.Token); }
                    catch (Exception e) when (e is IOException or HttpRequestException or OperationCanceledException)
                    {
                        ct.ThrowIfCancellationRequested();
                        body = "";
                    }
                    last = new GeminiException(Gemini.ErrorMessage(status, body));
                    // 생각 설정을 모르는 모델: 다음 설정으로 다시 보낸다
                    if (Gemini.IsThinkingError(status, body)) continue;
                    // 서버가 붐비거나(503 등), 이 모델을 못 쓰거나(404), 이 모델의 한도를 다 썼으면(429, 한도는 모델마다 따로) 다른 모델로 넘겨 볼 만하다
                    return new Attempt(null, last, status is 404 or 429 or >= 500);
                }
                if (!App.Settings.Thinking.TryGetValue(model, out var old) || old != i)
                {
                    App.Settings.Thinking[model] = i;
                    App.SaveSettings();
                }
                var sb = new StringBuilder();
                string? finish = null;
                try
                {
                    using var stream = await resp.Content.ReadAsStreamAsync(first.Token);
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    while (await reader.ReadLineAsync(first.Token) is { } line)
                    {
                        if (!line.StartsWith("data:")) continue;
                        var piece = Gemini.Chunk(line[5..]);
                        finish = Gemini.FinishReason(line[5..]) ?? finish;
                        if (piece.Length == 0) continue;
                        if (sb.Length == 0)
                        {
                            first.CancelAfter(Timeout.InfiniteTimeSpan);
                            App.Log($"gemini: {model} first text at {clock.ElapsedMilliseconds} ms");
                        }
                        sb.Append(piece);
                        onText(sb.ToString());
                    }
                }
                catch (Exception e) when (e is IOException or HttpRequestException or OperationCanceledException)
                {
                    ct.ThrowIfCancellationRequested();
                    App.Log($"gemini: {model} stream stopped after {clock.ElapsedMilliseconds} ms, {sb.Length} chars ({e.GetType().Name})");
                    if (sb.Length == 0) return new Attempt(null, NetworkError(e, ct), e is OperationCanceledException);
                }
                App.Log($"gemini: {model} done at {clock.ElapsedMilliseconds} ms, {sb.Length} chars, finish={finish ?? "-"}");
                var t = sb.ToString().Trim();
                if (t.Length == 0) return new Attempt(null, new GeminiException(Gemini.Empty), false);
                return new Attempt(t, null, false);
            }
        }
        return new Attempt(null, last, false);
    }

    /// <summary>키가 맞는지 보고, 쓸 수 있는 모델 목록을 가져온다. 목록이 길면 다음 쪽도 받는다.</summary>
    public static async Task<List<string>> CheckAsync(string key)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            var pages = new List<string>();
            string? token = null;
            for (var n = 0; n < 5; n++)
            {
                var path = "models?pageSize=1000" + (token == null ? "" : "&pageToken=" + Uri.EscapeDataString(token));
                using var resp = await Http.SendAsync(Request(path, key), cts.Token);
                var body = await resp.Content.ReadAsStringAsync(cts.Token);
                if (!resp.IsSuccessStatusCode) throw new GeminiException(Gemini.ErrorMessage((int)resp.StatusCode, body));
                pages.Add(body);
                token = Gemini.NextPageToken(body);
                if (token == null) break;
            }
            return Gemini.UsableModels(pages);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            throw NetworkError(e, CancellationToken.None);
        }
    }

    /// <summary>저장된 키로 모델 목록을 다시 받아 설정에 넣는다. 키가 없으면 null.</summary>
    public static async Task<List<string>?> RefreshModelsAsync()
    {
        var key = KeyStore.Get();
        if (string.IsNullOrEmpty(key)) return null;
        var list = await CheckAsync(key);
        App.Settings.GeminiModels = list;
        App.Settings.ModelsCheckedAt = DateTime.UtcNow;
        App.SaveSettings();
        App.Log($"models: {list.Count} ({string.Join(", ", list)})");
        return list;
    }
}
