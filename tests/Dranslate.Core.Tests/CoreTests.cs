// 화면 없이 Core 의 계산을 확인한다. 맥 버전 Tests.swift 와 같은 것을 Windows 좌표로 본다.
using Dranslate.Core;

namespace Dranslate.Core.Tests;

public class LanguageTests
{
    public LanguageTests() => Strings.Choice = UiLang.Ko;

    [Theory]
    [InlineData("en-US", "en")]
    [InlineData("ko_KR", "ko")]
    [InlineData("zh-Hant-TW", "zh-Hant")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("zh-HK", "zh-Hant")]
    [InlineData("pt-BR", "pt")]
    public void Normalize(string id, string code) => Assert.Equal(code, Languages.Normalize(id));

    [Fact] public void UnknownLanguageIsNull() => Assert.Null(Languages.Normalize("sv"));

    [Fact] public void FirstSupportedSystemLanguage() => Assert.Equal("ko", Languages.SystemDefault(["sv-SE", "ko-KR", "en"]));
    [Fact] public void NoSupportedLanguageMeansEnglish() => Assert.Equal("en", Languages.SystemDefault(["sv-SE"]));

    [Fact] public void NameInKorean() => Assert.Equal("영어", Languages.Name("en", "ko"));
    [Fact] public void EnglishNameForAi() => Assert.Equal("Korean", Languages.EnglishName("ko"));
    [Fact] public void EveryCodeHasNames() => Assert.All(Languages.Codes, c => Assert.NotEqual(c, Languages.Name(c, "ko")));

    [Theory]
    [InlineData("en", "ko", "ko", "ko")]      // 영어 글은 한국어로
    [InlineData("ko", "ko", "ko", "en")]      // 한국어 글을 한국어로 하려면 영어로
    [InlineData("en", "en", "ja", "ja")]      // 영어 글을 영어로 하려면 Windows 언어로
    [InlineData("en", "en", "en", "ko")]      // Windows 언어도 영어면 한국어로
    [InlineData(null, "ko", "ko", "ko")]      // 언어를 모르면 그대로
    public void EffectiveTarget(string? source, string target, string system, string expected) =>
        Assert.Equal(expected, Languages.EffectiveTarget(source, target, system));

    [Fact]
    public void ResolvedTargetFollowsWindows()
    {
        var s = new AppSettings();
        Assert.Equal("ko", s.ResolvedTarget(["ko-KR"]));
        s.Target = "ja";
        Assert.Equal("ja", s.ResolvedTarget(["ko-KR"]));
    }
}

public class DetectorTests
{
    [Theory]
    [InlineData("안녕하세요. 오늘 날씨가 좋네요.", "ko")]
    [InlineData("Apple의 내장 번역기는 Mac에서 실행되므로 선택한 텍스트가 Mac을 떠나지 않습니다.", "ko")]
    [InlineData("Select any text on your PC and the translation appears right next to it.", "en")]
    [InlineData("Hello", "en")]
    [InlineData("今日はいい天気ですね。", "ja")]
    [InlineData("我们今天去学校，这个问题很难。", "zh-Hans")]
    [InlineData("我們今天去學校，這個問題很難。", "zh-Hant")]
    [InlineData("Привет, как у тебя дела?", "ru")]
    [InlineData("Привіт, як справи? Це їжа.", "uk")]
    [InlineData("مرحبا كيف حالك", "ar")]
    [InlineData("สวัสดีครับ วันนี้อากาศดี", "th")]
    [InlineData("नमस्ते, आप कैसे हैं?", "hi")]
    [InlineData("Je ne sais pas ce que vous voulez dire avec cette phrase.", "fr")]
    [InlineData("Ich weiß nicht, was du damit sagen willst. Das ist schön.", "de")]
    [InlineData("No sé qué quieres decir con esta frase, pero está muy bien.", "es")]
    [InlineData("Tôi không biết bạn muốn nói gì với câu này.", "vi")]
    [InlineData("Dit is een zin in het Nederlands en het is niet moeilijk.", "nl")]
    public void Detects(string text, string code) => Assert.Equal(code, LanguageDetector.Detect(text));

    [Theory]
    [InlineData("")]
    [InlineData("12345 !?")]
    public void UnknownIsNull(string text) => Assert.Null(LanguageDetector.Detect(text));
}

public class PlacementTests
{
    private static readonly RectD Screen = new(0, 0, 1512, 944);
    private static readonly SizeD Size = new(400, 200);
    private static RectD Sel(double x, double w = 100) => new(x, 424, w, 20);

    [Fact]
    public void MaxSizeIsThirtyPercent()
    {
        Assert.Equal(new SizeD(454, 283), Placement.MaxSize(Screen));
        Assert.Equal(360, Placement.MaxSize(new RectD(0, 0, 1024, 640)).Width); // 작은 화면에서도 버튼이 들어갈 만큼
    }

    [Fact]
    public void ShortTextSmallWindow() =>
        Assert.Equal(new SizeD(360, 120), Placement.Size(80, _ => 20, 99, 16, Screen));

    [Fact]
    public void LongTextStopsAtMaxSize() =>
        Assert.Equal(Placement.MaxSize(Screen), Placement.Size(5000, _ => 900, 99, 16, Screen));

    [Fact]
    public void MiddleTextOpensRightAlignedToTop()
    {
        var p = Placement.Origin(Size, Sel(700), Screen);
        Assert.Equal(810, p.X);
        Assert.Equal(424, p.Y); // 창 윗변을 글 윗변에 맞춘다
    }

    [Fact] public void LeftTextOpensRight() => Assert.Equal(150, Placement.Origin(Size, Sel(40), Screen).X);
    [Fact] public void RightTextOpensLeft() => Assert.Equal(1300 - 10 - 400, Placement.Origin(Size, Sel(1300), Screen).X);

    [Fact] // 가운데라도 오른쪽에 자리가 없으면 왼쪽에
    public void NoRoomRightGoesLeft() => Assert.Equal(720 - 10 - 400, Placement.Origin(Size, Sel(720, 400), Screen).X);

    [Fact] // 양옆에 자리가 없으면 글 아래에
    public void WideLineGoesBelow() => Assert.Equal(new PointD(20, 454), Placement.Origin(Size, Sel(20, 1470), Screen));

    [Fact]
    public void NeverLeavesScreen()
    {
        var top = Placement.Origin(Size, new RectD(700, 0, 100, 14), Screen);
        Assert.True(top.Y >= Screen.Top);
        var bottom = Placement.Origin(Size, new RectD(700, 930, 100, 14), Screen);
        Assert.True(bottom.Y + Size.Height <= Screen.Bottom);
    }

    [Fact] // 오른쪽에 있는 두 번째 모니터
    public void SecondMonitor() =>
        Assert.Equal(1710, Placement.Origin(Size, new RectD(1600, 500, 100, 20), new RectD(1512, 0, 1920, 1080)).X);

    [Fact] // 화면을 거의 다 덮는 큰 선택: 화면 구석이 아니라 마우스 옆에
    public void HugeSelectionNearMouse()
    {
        Assert.Equal(new PointD(820, 620), Placement.Origin(Size, Screen, Screen, new PointD(800, 600)));
        Assert.Equal(new PointD(980, 630), Placement.Origin(Size, Screen, Screen, new PointD(1400, 850)));
    }

    [Fact] // 스크롤해서 안 보이는 곳까지 이어진 선택은 보이는 부분만 본다
    public void OffscreenSelectionUsesVisiblePart() =>
        Assert.Equal(new PointD(810, 0), Placement.Origin(Size, new RectD(300, -2000, 500, 2600), Screen));

    [Fact] // 선택이 화면에 없으면 마우스 옆
    public void NoVisibleSelection() =>
        Assert.Equal(new PointD(520, 520), Placement.Origin(Size, new RectD(5000, 5000, 10, 10), Screen, new PointD(500, 500)));

    [Fact]
    public void BubbleStaysOnScreen()
    {
        Assert.Equal(new PointD(110, 110), Placement.Bubble(new PointD(100, 100), new SizeD(32, 32), Screen));
        Assert.Equal(new PointD(1480, 912), Placement.Bubble(new PointD(1510, 940), new SizeD(32, 32), Screen));
    }
}

public class ShortcutTests
{
    public ShortcutTests() => Strings.Choice = UiLang.Ko;

    [Fact] public void Default() => Assert.Equal("Ctrl+Alt+E", Shortcut.Standard.Display);
    [Fact] public void DefaultIsFree() => Assert.Null(Shortcut.Standard.SystemUse);
    [Fact] public void CtrlCIsCopy() => Assert.Equal("복사", new Shortcut(0x43, Shortcut.Control).SystemUse);
    [Fact] public void TaskManager() => Assert.Equal("작업 관리자", new Shortcut(0x1B, Shortcut.Control | Shortcut.Shift).SystemUse);
    [Fact] public void WinKeysAreTaken() => Assert.NotNull(new Shortcut(0x45, Shortcut.Win).SystemUse);
    [Fact] public void ShiftOnlyIsNotUsable() => Assert.False(new Shortcut(0x45, Shortcut.Shift).IsUsable);
    [Fact] public void ModifierAloneIsNotUsable() => Assert.False(new Shortcut(0x11, Shortcut.Control).IsUsable);

    [Theory]
    [InlineData(0x70u, "F1")]
    [InlineData(0x20u, "Space")]
    [InlineData(0x31u, "1")]
    [InlineData(0xBFu, "/")]
    public void KeyNames(uint vk, string name) => Assert.Equal(name, Shortcut.KeyName(vk));
}

public class SettingsTests
{
    [Fact]
    public void SaveAndLoad()
    {
        var path = Path.Combine(Path.GetTempPath(), "dranslate-test-" + Guid.NewGuid() + ".json");
        try
        {
            var s = new AppSettings
            {
                DragMode = DragMode.Instant, Target = "ja", ShortcutOn = false,
                Shortcut = new Shortcut(0x54, Shortcut.Control | Shortcut.Shift), GeminiModels = ["gemini-3.8-flash"],
                ModelsCheckedAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            };
            s.Thinking["gemini-3.8-flash"] = 1;
            s.Save(path);
            Assert.DoesNotContain("Display", File.ReadAllText(path)); // 계산한 값은 저장하지 않는다
            var back = AppSettings.Load(path);
            Assert.Equal(DragMode.Instant, back.DragMode);
            Assert.Equal("ja", back.Target);
            Assert.False(back.ShortcutOn);
            Assert.Equal(s.Shortcut, back.Shortcut);
            Assert.Equal(["gemini-3.8-flash"], back.GeminiModels);
            Assert.Equal(1, back.Thinking["gemini-3.8-flash"]);
            Assert.Equal(s.ModelsCheckedAt, back.ModelsCheckedAt);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ModelsStale()
    {
        var now = new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc);
        Assert.True(new AppSettings().ModelsStale(now));                                             // 목록이 없으면 받는다
        Assert.True(new AppSettings { GeminiModels = ["a"] }.ModelsStale(now));                       // 받은 때를 모르면 받는다
        Assert.False(new AppSettings { GeminiModels = ["a"], ModelsCheckedAt = now.AddDays(-2) }.ModelsStale(now));
        Assert.True(new AppSettings { GeminiModels = ["a"], ModelsCheckedAt = now.AddDays(-8) }.ModelsStale(now));
        Assert.True(new AppSettings { ModelsCheckedAt = now }.ModelsStale(now));                     // 받았어도 비었으면 다시
    }

    [Fact]
    public void BrokenFileGivesDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), "dranslate-test-" + Guid.NewGuid() + ".json");
        File.WriteAllText(path, "{ not json");
        try { Assert.Equal(Shortcut.Standard, AppSettings.Load(path).Shortcut); }
        finally { File.Delete(path); }
    }
}

public class GeminiTests
{
    public GeminiTests() => Strings.Choice = UiLang.Ko;

    [Fact]
    public void BodyHasLanguageTextAndThinking()
    {
        var body = Gemini.Body("Hello", "ko", "minimal");
        Assert.Contains("Korean", body);
        Assert.Contains("Hello", body);
        Assert.Contains("thinkingLevel", body);
        Assert.Contains("minimal", body);
        Assert.DoesNotContain("thinking", Gemini.Body("Hello", "ko", null));
    }

    [Fact]
    public void BodyEscapesText()
    {
        var body = Gemini.Body("say \"hi\"\n", "ko", null);
        using var doc = System.Text.Json.JsonDocument.Parse(body);
        Assert.Equal("say \"hi\"\n", doc.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString());
    }

    [Fact]
    public void ReplyInstructionHasLanguageToneAndMessage()
    {
        var s = Gemini.ReplyInstruction("en", "Hey, you free tonight?");
        Assert.Contains("English", s);
        Assert.Contains("tone", s);
        Assert.Contains("translation only", s);
        Assert.EndsWith("Hey, you free tonight?", s);
    }

    [Fact]
    public void BodyUsesReplyInstructionOnlyWithContext()
    {
        static string Sys(string body)
        {
            using var doc = System.Text.Json.JsonDocument.Parse(body);
            return doc.RootElement.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!;
        }
        var reply = Gemini.Body("좋아, 8시에 봐", "en", null, replyTo: "Wanna grab dinner? \"8pm\"");
        Assert.Equal(Gemini.ReplyInstruction("en", "Wanna grab dinner? \"8pm\""), Sys(reply));
        using (var doc = System.Text.Json.JsonDocument.Parse(reply))
            Assert.Equal("좋아, 8시에 봐", doc.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.Equal(Gemini.Instruction("en"), Sys(Gemini.Body("좋아", "en", null)));
    }

    [Fact] public void ChunkKeepsSpaces() =>
        Assert.Equal(" 안녕", Gemini.Chunk("""{"candidates":[{"content":{"parts":[{"text":" 안녕"}]}}]}"""));

    [Fact] public void ChunkIgnoresJunk() => Assert.Equal("", Gemini.Chunk("[DONE]"));

    [Fact]
    public void FinishReasonReadsLastChunk()
    {
        Assert.Equal("STOP", Gemini.FinishReason("""{"candidates":[{"content":{"parts":[{"text":"."}]},"finishReason":"STOP"}]}"""));
        Assert.Equal("BLOCKED:SAFETY", Gemini.FinishReason("""{"promptFeedback":{"blockReason":"SAFETY"}}"""));
        Assert.Null(Gemini.FinishReason("""{"candidates":[{"content":{"parts":[{"text":"a"}]}}]}"""));
        Assert.Null(Gemini.FinishReason("[DONE]"));
    }

    [Fact]
    public void Resolve()
    {
        string[] avail = ["gemini-3.8-flash", "gemini-3.6-flash", "gemini-3.5-flash-lite", "gemini-flash-latest"];
        Assert.Equal("gemini-3.5-flash-lite", Gemini.Resolve("auto", avail));         // 자동이면 가장 새 Flash-Lite
        Assert.Equal("gemini-3.8-flash", Gemini.Resolve("auto", ["gemini-3.8-flash"])); // Lite 가 없으면 Flash
        Assert.Equal("gemini-flash-lite-latest", Gemini.Resolve("auto", []));          // 목록이 없으면 최신 Flash-Lite 별명
        Assert.Equal("gemini-3.8-flash", Gemini.Resolve("gemini-3.8-flash", avail));   // 직접 고른 모델은 그대로
        // 순서와 상관없이 가장 새 안정판 Lite, 시험판 Lite 보다 안정판 Lite
        Assert.Equal("gemini-3.5-flash-lite",
            Gemini.Resolve("auto", ["gemini-3.1-flash-lite", "gemini-3.9-flash-lite-preview", "gemini-3.5-flash-lite"]));
        Assert.Equal("gemini-3.9-flash-lite-preview", Gemini.Resolve("auto", ["gemini-3.9-flash-lite-preview", "gemini-3.8-flash"]));
        Assert.Equal("gemini-3.8-flash", Gemini.Resolve("auto", ["gemini-4-flash-preview", "gemini-3.8-flash"]));
        Assert.Equal("gemini-flash-lite-latest", Gemini.Resolve("auto", ["gemini-4-flash-preview"]));
    }

    [Fact]
    public void ModelPages()
    {
        const string p1 = """{"models":[{"name":"models/gemini-3.1-flash-lite","supportedGenerationMethods":["generateContent"]}],"nextPageToken":"abc"}""";
        const string p2 = """{"models":[{"name":"models/gemini-3.5-flash-lite","supportedGenerationMethods":["generateContent"]}]}""";
        Assert.Equal("abc", Gemini.NextPageToken(p1));
        Assert.Null(Gemini.NextPageToken(p2));
        Assert.Null(Gemini.NextPageToken("junk"));
        Assert.Equal(["gemini-3.5-flash-lite", "gemini-3.1-flash-lite"], Gemini.UsableModels([p1, p2])); // 두 쪽을 합친다
    }

    [Fact]
    public void Fallback()
    {
        string[] avail = ["gemini-3.8-flash", "gemini-3.5-flash-lite", "gemini-3.1-flash-lite", "gemini-3.9-flash-lite-preview"];
        Assert.Equal("gemini-3.1-flash-lite", Gemini.Fallback("gemini-3.5-flash-lite", avail));   // 다른 안정판 Lite
        Assert.Equal("gemini-3.5-flash-lite", Gemini.Fallback("gemini-3.8-flash", avail));
        Assert.Equal("gemini-flash-lite-latest", Gemini.Fallback("gemini-3.5-flash-lite", ["gemini-3.5-flash-lite"]));
        Assert.Null(Gemini.Fallback("gemini-flash-lite-latest", []));                              // 바꿀 것이 없다
    }

    [Fact]
    public void ParseSkipsThoughts()
    {
        Assert.Equal("안녕하세요", Gemini.Parse("""{"candidates":[{"content":{"parts":[{"text":"생각 중","thought":true},{"text":"안녕하세요\n"}]}}]}"""));
        Assert.Null(Gemini.Parse("{}"));
    }

    [Fact]
    public void UsableModelsNewestFlashFirst()
    {
        const string list = """
        {"models":[
         {"name":"models/gemini-2.5-flash","supportedGenerationMethods":["generateContent"]},
         {"name":"models/gemini-3.8-flash","supportedGenerationMethods":["generateContent","countTokens"]},
         {"name":"models/gemini-3.8-flash-lite","supportedGenerationMethods":["generateContent"]},
         {"name":"models/gemini-3-flash-preview","supportedGenerationMethods":["generateContent"]},
         {"name":"models/gemini-3.8-flash-image","supportedGenerationMethods":["generateContent"]},
         {"name":"models/gemini-3.5-pro","supportedGenerationMethods":["generateContent"]},
         {"name":"models/gemini-flash-lite-latest","supportedGenerationMethods":["generateContent"]},
         {"name":"models/gemini-3.8-flash-preview-tts","supportedGenerationMethods":["generateContent"]},
         {"name":"models/text-embedding-004","supportedGenerationMethods":["embedContent"]}]}
        """;
        // 안정판 새것부터, 시험판은 뒤에. 이미지·음성·별명·Pro 는 뺀다.
        Assert.Equal(["gemini-3.8-flash", "gemini-3.8-flash-lite", "gemini-2.5-flash", "gemini-3-flash-preview"],
            Gemini.UsableModels(list));
    }

    [Fact]
    public void ErrorMessages()
    {
        Assert.Contains("무료 사용량", Gemini.ErrorMessage(429, ""));
        Assert.Contains("키", Gemini.ErrorMessage(403, ""));
        Assert.Contains("키", Gemini.ErrorMessage(400, """{"error":{"message":"API key not valid."}}"""));
        Assert.Contains("(boom)", Gemini.ErrorMessage(400, """{"error":{"message":"boom"}}"""));
        Assert.True(Gemini.IsThinkingError(400, "thinking_level is not supported"));
        Assert.False(Gemini.IsThinkingError(429, "thinking"));
    }
}
