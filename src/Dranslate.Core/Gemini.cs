// Gemini 요청과 응답 해석. 맥 버전(Core.swift)의 Gemini 와 같다. 실제 연결은 앱의 GeminiClient 가 한다.
using System.Text.Json;
using System.Text.Json.Nodes;
using static Dranslate.Core.Strings;

namespace Dranslate.Core;

public static class Gemini
{
    /// <summary>모델을 따로 고르지 않으면(auto) 가장 빠른 Flash-Lite 를 쓴다. 목록을 아직 못 받았으면 이 별명(늘 최신 Flash-Lite)을 쓴다.</summary>
    public const string DefaultModel = "gemini-flash-lite-latest";
    public const string Auto = "auto";
    public const string Base = "https://generativelanguage.googleapis.com/v1beta";
    public const string KeyPage = "https://aistudio.google.com/apikey";

    public static string Instruction(string target) =>
        $"You are a translator. Translate the user's text into {Languages.EnglishName(target)}. " +
        "Reply with the translation only: no notes, no quotes, no explanation. " +
        "Keep line breaks, lists, numbers, code, URLs and proper names as they are.";

    /// <summary>채팅 답장용. 받은 메시지(replyTo)는 말투를 맞추는 참고로만 쓴다.</summary>
    public static string ReplyInstruction(string target, string replyTo) =>
        $"You are a translator helping someone reply in a chat. Translate the user's reply into {Languages.EnglishName(target)}. " +
        "Match the tone and formality of the message they are replying to, and make it sound like a natural chat message. " +
        "Reply with the translation only: no notes, no quotes, no explanation. " +
        "Keep line breaks, numbers, code, URLs and proper names as they are. " +
        "The message they are replying to is only for tone; do not translate it or answer it.\n\n" +
        "Message they are replying to:\n" + replyTo;

    /// <summary>생각(thinking)을 가장 짧게 하는 설정. 모델마다 받는 값이 달라서 앞에서부터 차례로 시도한다. null 은 설정을 아예 보내지 않는 것.</summary>
    public static readonly string?[] ThinkingChoices = ["minimal", "low", null];

    public static string Body(string text, string target, string? thinking, string? replyTo = null)
    {
        var instruction = replyTo != null ? ReplyInstruction(target, replyTo) : Instruction(target);
        var config = new JsonObject { ["temperature"] = 0.2 };
        if (thinking != null) config["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = thinking };
        var json = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = instruction }) },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = text }),
            }),
            ["generationConfig"] = config,
        };
        return json.ToJsonString();
    }

    private static string? Texts(string data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            if (!doc.RootElement.TryGetProperty("candidates", out var cands) || cands.ValueKind != JsonValueKind.Array
                || cands.GetArrayLength() == 0) return null;
            if (!cands[0].TryGetProperty("content", out var content) || !content.TryGetProperty("parts", out var parts)
                || parts.ValueKind != JsonValueKind.Array) return null;
            var sb = new System.Text.StringBuilder();
            foreach (var p in parts.EnumerateArray())
            {
                if (p.TryGetProperty("thought", out var th) && th.ValueKind == JsonValueKind.True) continue;
                if (p.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String) sb.Append(t.GetString());
            }
            return sb.ToString();
        }
        catch (JsonException) { return null; }
    }

    /// <summary>응답이 끝난 까닭(STOP, MAX_TOKENS, SAFETY 등). 마지막 조각에만 있다. 번역이 짧게 끊길 때 로그로 본다.</summary>
    public static string? FinishReason(string data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            if (doc.RootElement.TryGetProperty("candidates", out var cands) && cands.ValueKind == JsonValueKind.Array
                && cands.GetArrayLength() > 0 && cands[0].TryGetProperty("finishReason", out var f)
                && f.ValueKind == JsonValueKind.String) return f.GetString();
            if (doc.RootElement.TryGetProperty("promptFeedback", out var pf) && pf.TryGetProperty("blockReason", out var b)
                && b.ValueKind == JsonValueKind.String) return "BLOCKED:" + b.GetString();
            return null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>스트리밍 응답 한 조각(data: 줄)에서 글자만 꺼낸다. 앞뒤 빈칸도 그대로 둔다.</summary>
    public static string Chunk(string data) => Texts(data) ?? "";

    /// <summary>응답에서 번역문만 꺼낸다. 생각 과정(thought)은 뺀다.</summary>
    public static string? Parse(string data)
    {
        var t = Texts(data)?.Trim();
        return string.IsNullOrEmpty(t) ? null : t;
    }

    public static bool IsLite(string m) => m.Contains("flash-lite");
    public static bool IsPreview(string m) => m.Contains("preview");

    /// <summary>설정에서 고른 모델. auto 면 가장 새 안정판 Flash-Lite(가장 빠름), 없으면 시험판 Flash-Lite,
    /// 그다음 안정판 Flash, 끝으로 최신 Flash-Lite 별명.</summary>
    public static string Resolve(string choice, IReadOnlyList<string> available)
    {
        if (choice != Auto) return choice;
        var named = available.Where(m => !m.Contains("latest")).OrderByDescending(Version).ToList();
        return named.FirstOrDefault(m => IsLite(m) && !IsPreview(m))
            ?? named.FirstOrDefault(IsLite)
            ?? named.FirstOrDefault(m => !IsPreview(m))
            ?? DefaultModel;
    }

    /// <summary>번역이 늦을 때 한 번 바꿔 보낼 모델: 지금 것이 아닌 Flash-Lite(안정판·새것 먼저), 없으면 최신 Flash-Lite 별명.
    /// 바꿀 것이 없으면 null.</summary>
    public static string? Fallback(string current, IReadOnlyList<string> available) =>
        available.Where(m => IsLite(m) && m != current && !m.Contains("latest"))
            .OrderBy(IsPreview).ThenByDescending(Version).FirstOrDefault()
        ?? (current == DefaultModel ? null : DefaultModel);

    /// <summary>모델 목록에서 번역에 쓸 만한 것(글을 만들 수 있는 Flash 계열, 이미지·음성·실험판 제외)만 골라 늘어놓는다.
    /// 안정판을 새것부터 먼저, 시험판(preview)은 그 뒤에 둔다. 별명(latest)은 빼고 설정 창이 따로 보여 준다.</summary>
    public static List<string> UsableModels(string data)
        => UsableModels([data]);

    /// <summary>여러 쪽으로 나뉜 모델 목록을 합쳐서 고른다.</summary>
    public static List<string> UsableModels(IEnumerable<string> pages)
    {
        string[] skip = ["exp", "image", "tts", "audio", "live", "thinking", "embedding", "vision", "latest"];
        var names = new HashSet<string>();
        foreach (var data in pages)
        {
            try
            {
                using var doc = JsonDocument.Parse(data);
                if (!doc.RootElement.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Array) continue;
                foreach (var m in models.EnumerateArray())
                {
                    if (!m.TryGetProperty("supportedGenerationMethods", out var methods) || methods.ValueKind != JsonValueKind.Array
                        || !methods.EnumerateArray().Any(x => x.ValueKind == JsonValueKind.String && x.GetString() == "generateContent")) continue;
                    if (!m.TryGetProperty("name", out var nm) || nm.ValueKind != JsonValueKind.String) continue;
                    var n = nm.GetString()!.Replace("models/", "");
                    if (!n.Contains("flash") || skip.Any(n.Contains)) continue;
                    names.Add(n);
                }
            }
            catch (JsonException) { }
        }
        var list = names.ToList();
        list.Sort((a, b) =>
        {
            // 안정판이 먼저, 숫자가 큰(새) 모델이 먼저, 같은 세대면 lite 가 아닌 쪽이 먼저
            var pa = IsPreview(a); var pb = IsPreview(b);
            if (pa != pb) return pa ? 1 : -1;
            var va = Version(a); var vb = Version(b);
            if (va != vb) return vb.CompareTo(va);
            var la = a.Contains("lite"); var lb = b.Contains("lite");
            if (la != lb) return la ? 1 : -1;
            return string.CompareOrdinal(a, b);
        });
        return list;
    }

    /// <summary>모델 목록 응답에 다음 쪽이 있으면 그 표시(nextPageToken), 없으면 null.</summary>
    public static string? NextPageToken(string data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            return doc.RootElement.TryGetProperty("nextPageToken", out var t) && t.ValueKind == JsonValueKind.String
                   && t.GetString() is { Length: > 0 } s ? s : null;
        }
        catch (JsonException) { return null; }
    }

    public static double Version(string name)
    {
        foreach (var p in name.Split('-'))
            if (double.TryParse(p, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return v;
        return 0;
    }

    /// <summary>오류 응답에 생각 설정을 모른다는 말이 있으면 true. 그때는 다음 설정으로 다시 보낸다.</summary>
    public static bool IsThinkingError(int status, string body) =>
        status == 400 && body.Contains("think", StringComparison.OrdinalIgnoreCase);

    /// <summary>실패했을 때 사용자에게 보일 말.</summary>
    public static string ErrorMessage(int status, string data)
    {
        var detail = "";
        try
        {
            using var doc = JsonDocument.Parse(data);
            if (doc.RootElement.TryGetProperty("error", out var e) && e.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                detail = m.GetString() ?? "";
        }
        catch (JsonException) { }
        if (status is 401 or 403 || (status == 400 && detail.Contains("api key", StringComparison.OrdinalIgnoreCase)))
            return T("Gemini 키가 맞지 않아요. 설정에서 키를 다시 넣어 주세요.", "The Gemini key isn't valid. Enter it again in Settings.");
        if (status == 404)
            return T("이 Gemini 모델을 쓸 수 없어요. 설정에서 다른 모델을 골라 주세요.", "This Gemini model isn't available. Pick another one in Settings.");
        if (status == 429)
            return T("Gemini 무료 사용량을 다 썼어요. 잠시 뒤에 다시 해 보세요.", "You've used up the free Gemini quota for now. Try again later.");
        if (status is >= 500 and <= 599)
            return T("Gemini 서버가 잠시 응답하지 않아요. 조금 뒤에 다시 해 보세요.", "Gemini isn't responding right now. Try again in a moment.");
        return T("Gemini 번역에 실패했어요", "Gemini translation failed") + (detail.Length == 0 ? "" : $" ({detail})");
    }

    public static string NoKey => T("Gemini 키가 없어요. 설정에서 키를 넣어 주세요.", "No Gemini key yet. Add one in Settings.");
    public static string Timeout => T("Gemini 응답이 너무 늦어요. 구글 서버가 붐비는 것 같아요. 잠시 뒤 '다시 번역'을 눌러 보세요.",
                                      "Gemini is taking too long; Google's servers seem busy. Try 'Translate again' in a moment.");
    public static string Offline => T("인터넷에 연결되어 있지 않아 Gemini를 쓸 수 없어요.", "Can't reach Gemini. Check your internet connection.");
    public static string Empty => T("Gemini가 번역문을 돌려주지 않았어요. 다시 해 보세요.", "Gemini returned no translation. Try again.");
}
