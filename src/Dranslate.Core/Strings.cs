// 화면 언어. 기본은 Windows 언어를 따라가고(한국어 Windows면 한국어, 그 밖에는 영어), 앱에서 직접 고를 수도 있다.
using System.Globalization;

namespace Dranslate.Core;

public enum UiLang { Auto, En, Ko }

public static class Strings
{
    public const string AppName = "Dranslate";

    /// <summary>설정에서 고른 화면 언어.</summary>
    public static UiLang Choice { get; set; } = UiLang.Auto;

    /// <summary>Windows 표시 언어. 시험할 때 바꿀 수 있다.</summary>
    public static Func<string> SystemUi { get; set; } = () => CultureInfo.CurrentUICulture.Name;

    public static bool Korean => Choice switch
    {
        UiLang.Ko => true,
        UiLang.En => false,
        _ => SystemUi().StartsWith("ko", StringComparison.OrdinalIgnoreCase),
    };

    /// <summary>언어 이름을 고를 때 쓰는 코드: "ko" 또는 "en".</summary>
    public static string Ui => Korean ? "ko" : "en";

    public static string Name(UiLang l) => l switch
    {
        UiLang.Auto => T("Windows 언어 따라가기", "Same as Windows"),
        UiLang.En => "English",
        _ => "한국어",
    };

    public static UiLang Parse(string? s) => s switch
    {
        "ko" => UiLang.Ko,
        "en" => UiLang.En,
        _ => UiLang.Auto,
    };

    public static string Code(UiLang l) => l switch { UiLang.Ko => "ko", UiLang.En => "en", _ => "auto" };

    /// <summary>한국어와 영어 중 지금 언어에 맞는 쪽을 고른다.</summary>
    public static string T(string ko, string en) => Korean ? ko : en;
}
