// Gemini 연결. 번역문은 만들어지는 대로(스트리밍) 조금씩 보여 준다.
using System.IO;
using System.Net.Http;
using System.Text;
using Dranslate.Core;

namespace Dranslate;

internal sealed class GeminiException(string message) : Exception(message);

internal static class GeminiClient
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(45);

    public static string Model => Gemini.Resolve(App.Settings.GeminiModel, App.Settings.GeminiModels);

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

    /// <summary>번역문이 만들어지는 대로 onText 로 보내고(화면 스레드에서), 다 되면 전체를 돌려준다.</summary>
    public static async Task<string> TranslateAsync(string text, string target, Action<string> onText, CancellationToken ct)
    {
        var key = KeyStore.Get();
        if (string.IsNullOrEmpty(key)) throw new GeminiException(Gemini.NoKey);
        var model = Model;
        var path = $"models/{model}:streamGenerateContent?alt=sse";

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
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(Limit);
            HttpResponseMessage resp;
            try
            {
                resp = await Http.SendAsync(Request(path, key, Gemini.Body(text, target, Gemini.ThinkingChoices[i])),
                                            HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                throw NetworkError(e, ct);
            }
            using (resp)
            {
                var status = (int)resp.StatusCode;
                if (status != 200)
                {
                    var body = await resp.Content.ReadAsStringAsync(timeout.Token);
                    last = new GeminiException(Gemini.ErrorMessage(status, body));
                    // 생각 설정을 모르는 모델: 다음 설정으로 다시 보낸다
                    if (Gemini.IsThinkingError(status, body)) continue;
                    throw last;
                }
                if (!App.Settings.Thinking.TryGetValue(model, out var old) || old != i)
                {
                    App.Settings.Thinking[model] = i;
                    App.SaveSettings();
                }
                var sb = new StringBuilder();
                try
                {
                    using var stream = await resp.Content.ReadAsStreamAsync(timeout.Token);
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    while (await reader.ReadLineAsync(timeout.Token) is { } line)
                    {
                        if (!line.StartsWith("data:")) continue;
                        var piece = Gemini.Chunk(line[5..]);
                        if (piece.Length == 0) continue;
                        sb.Append(piece);
                        onText(sb.ToString());
                    }
                }
                catch (Exception e) when (e is IOException or HttpRequestException or OperationCanceledException)
                {
                    ct.ThrowIfCancellationRequested();
                    if (sb.Length == 0) throw NetworkError(e, ct);
                }
                var t = sb.ToString().Trim();
                if (t.Length == 0) throw new GeminiException(Gemini.Empty);
                return t;
            }
        }
        throw last;
    }

    /// <summary>키가 맞는지 보고, 쓸 수 있는 모델 목록을 가져온다.</summary>
    public static async Task<List<string>> CheckAsync(string key)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            using var resp = await Http.SendAsync(Request("models?pageSize=200", key), cts.Token);
            var body = await resp.Content.ReadAsStringAsync(cts.Token);
            if (!resp.IsSuccessStatusCode) throw new GeminiException(Gemini.ErrorMessage((int)resp.StatusCode, body));
            return Gemini.UsableModels(body);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            throw NetworkError(e, CancellationToken.None);
        }
    }
}
