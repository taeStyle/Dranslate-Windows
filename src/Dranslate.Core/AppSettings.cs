// 앱 설정. %APPDATA%\Dranslate\settings.json 에 둔다(Gemini 키만 Windows 자격 증명 관리자에).
using System.Text.Json;
using System.Text.Json.Serialization;
using static Dranslate.Core.Strings;

namespace Dranslate.Core;

public enum DragMode { Button, Instant, Off }

public static class DragModes
{
    public static readonly DragMode[] All = [DragMode.Button, DragMode.Instant, DragMode.Off];

    public static string Name(DragMode m) => m switch
    {
        DragMode.Button => T("옆에 번역 버튼 보이기", "Show a translate button"),
        DragMode.Instant => T("바로 번역 창 열기", "Open the translation right away"),
        _ => T("아무것도 안 하기", "Do nothing"),
    };
}

public sealed class AppSettings
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public DragMode DragMode { get; set; } = DragMode.Button;

    /// <summary>"auto" 면 Windows 언어를 따라간다.</summary>
    public string Target { get; set; } = "auto";

    public string GeminiModel { get; set; } = Gemini.Auto;
    public List<string> GeminiModels { get; set; } = [];

    /// <summary>모델 목록을 마지막으로 받은 때(UTC). 오래되면 앱이 다시 받는다.</summary>
    public DateTime? ModelsCheckedAt { get; set; }

    /// <summary>목록이 비었거나 7일이 지났으면 다시 받는다.</summary>
    public bool ModelsStale(DateTime nowUtc) =>
        GeminiModels.Count == 0 || ModelsCheckedAt is not { } t || nowUtc - t > TimeSpan.FromDays(7);

    public Shortcut Shortcut { get; set; } = Shortcut.Standard;
    public bool ShortcutOn { get; set; } = true;

    /// <summary>화면 언어: "auto", "ko", "en".</summary>
    public string Language { get; set; } = "auto";

    /// <summary>모델마다 통한 생각(thinking) 설정의 번호(Gemini.ThinkingChoices).</summary>
    public Dictionary<string, int> Thinking { get; set; } = [];

    public string ResolvedTarget(IEnumerable<string> systemLanguages) =>
        Target == "auto" ? Languages.SystemDefault(systemLanguages) : Target;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options);
                if (s != null)
                {
                    s.Shortcut ??= Shortcut.Standard;
                    s.GeminiModels ??= [];
                    s.Thinking ??= [];
                    return s;
                }
            }
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        return new AppSettings();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
        File.Move(tmp, path, overwrite: true);
    }
}
