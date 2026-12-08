// 번역할 언어 목록과 목표 언어 규칙. 맥 버전(Core.swift)의 Languages 와 같다.
namespace Dranslate.Core;

public static class Languages
{
    /// <summary>번역할 언어로 고를 수 있는 언어. 맥 버전과 같은 20개.</summary>
    public static readonly string[] Codes =
    [
        "ko", "en", "ja", "zh-Hans", "zh-Hant", "es", "fr", "de", "it", "pt",
        "ru", "vi", "th", "id", "ar", "hi", "tr", "pl", "nl", "uk",
    ];

    private static readonly Dictionary<string, (string Ko, string En)> Names = new()
    {
        ["ko"] = ("한국어", "Korean"),
        ["en"] = ("영어", "English"),
        ["ja"] = ("일본어", "Japanese"),
        ["zh-Hans"] = ("중국어(간체)", "Chinese, Simplified"),
        ["zh-Hant"] = ("중국어(번체)", "Chinese, Traditional"),
        ["es"] = ("스페인어", "Spanish"),
        ["fr"] = ("프랑스어", "French"),
        ["de"] = ("독일어", "German"),
        ["it"] = ("이탈리아어", "Italian"),
        ["pt"] = ("포르투갈어", "Portuguese"),
        ["ru"] = ("러시아어", "Russian"),
        ["vi"] = ("베트남어", "Vietnamese"),
        ["th"] = ("태국어", "Thai"),
        ["id"] = ("인도네시아어", "Indonesian"),
        ["ar"] = ("아랍어", "Arabic"),
        ["hi"] = ("힌디어", "Hindi"),
        ["tr"] = ("튀르키예어", "Turkish"),
        ["pl"] = ("폴란드어", "Polish"),
        ["nl"] = ("네덜란드어", "Dutch"),
        ["uk"] = ("우크라이나어", "Ukrainian"),
    };

    /// <summary>그 언어의 이름을 화면 언어(ui: "ko" 또는 "en")로 쓴다. 예: ui 가 "ko" 면 en → "영어".</summary>
    public static string Name(string code, string ui) =>
        Names.TryGetValue(code, out var n) ? (ui == "ko" ? n.Ko : n.En) : code;

    /// <summary>AI 에게 보낼 때 쓰는 영어 이름.</summary>
    public static string EnglishName(string code) => Name(code, "en");

    /// <summary>"en-US", "zh-TW", "pt-BR" 같은 이름을 위 목록의 이름으로 바꾼다. 목록에 없으면 null.</summary>
    public static string? Normalize(string id)
    {
        var l = id.Replace('_', '-').ToLowerInvariant();
        if (l.StartsWith("zh"))
            return l.Contains("hant") || l.EndsWith("-tw") || l.EndsWith("-hk") || l.EndsWith("-mo") ? "zh-Hant" : "zh-Hans";
        var b = l.Split('-')[0];
        return Codes.FirstOrDefault(c => c == b);
    }

    /// <summary>Windows 언어 설정 순서대로 보고, 목록에 있는 첫 언어. 없으면 영어.</summary>
    public static string SystemDefault(IEnumerable<string> preferred) =>
        preferred.Select(Normalize).FirstOrDefault(c => c != null) ?? "en";

    /// <summary>
    /// 고른 글이 이미 번역할 언어로 쓰여 있으면, 그대로 보여 주는 대신 다른 언어로 옮긴다.
    /// 한국어 Windows 에서 한국어 글을 고르면 영어로, 영어 글을 영어로 옮기려 하면 Windows 언어(그것도 영어면 한국어)로.
    /// </summary>
    public static string EffectiveTarget(string? source, string target, string system)
    {
        if (source == null || source != target) return target;
        if (target != "en") return "en";
        return system != "en" ? system : "ko";
    }
}
