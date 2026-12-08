// 밝은/어두운 모드 색과, 창 모양(둥근 모서리, 어두운 제목 표시줄).
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using static Dranslate.Native;

namespace Dranslate;

internal static class Theme
{
    public static bool Dark
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
    }

    public static readonly Color Orange = Color.FromRgb(0xC2, 0x56, 0x0C);

    /// <summary>창 리소스에 색을 넣는다. XAML 에서 {DynamicResource Bg} 처럼 쓴다.</summary>
    public static void Apply(FrameworkElement root)
    {
        var d = Dark;
        Set(root, "Bg", d ? Color.FromRgb(0x2B, 0x2B, 0x2B) : Color.FromRgb(0xF9, 0xF9, 0xF9));
        Set(root, "Card", d ? Color.FromRgb(0x32, 0x32, 0x32) : Colors.White);
        Set(root, "Fg", d ? Color.FromRgb(0xF2, 0xF2, 0xF2) : Color.FromRgb(0x1B, 0x1B, 0x1B));
        Set(root, "Sub", d ? Color.FromRgb(0xA8, 0xA8, 0xA8) : Color.FromRgb(0x6B, 0x6B, 0x6B));
        Set(root, "Line", d ? Color.FromRgb(0x45, 0x45, 0x45) : Color.FromRgb(0xE3, 0xE3, 0xE3));
        Set(root, "Btn", d ? Color.FromRgb(0x3C, 0x3C, 0x3C) : Color.FromRgb(0xEE, 0xEE, 0xEE));
        Set(root, "BtnHover", d ? Color.FromRgb(0x48, 0x48, 0x48) : Color.FromRgb(0xE2, 0xE2, 0xE2));
        Set(root, "Accent", d ? Color.FromRgb(0x60, 0xA5, 0xFA) : Color.FromRgb(0x00, 0x67, 0xC0));
        Set(root, "Warn", d ? Color.FromRgb(0xF5, 0xA6, 0x23) : Color.FromRgb(0xB4, 0x5F, 0x06));
        Set(root, "Ok", d ? Color.FromRgb(0x6C, 0xCB, 0x5F) : Color.FromRgb(0x0F, 0x7B, 0x0F));
        Set(root, "Select", d ? Color.FromRgb(0x26, 0x4F, 0x78) : Color.FromRgb(0xB3, 0xD7, 0xFF));
    }

    private static void Set(FrameworkElement root, string key, Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        root.Resources[key] = b;
    }

    /// <summary>Windows 11 의 둥근 모서리와, 어두운 모드면 어두운 제목 표시줄.</summary>
    public static void Decorate(Window w)
    {
        var h = new WindowInteropHelper(w).EnsureHandle();
        var round = DWMWCP_ROUND;
        DwmSetWindowAttribute(h, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        var dark = Dark ? 1 : 0;
        DwmSetWindowAttribute(h, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }
}
