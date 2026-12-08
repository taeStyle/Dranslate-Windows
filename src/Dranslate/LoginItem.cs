// Windows 에 로그인할 때 열기. 사용자 계정의 Run 키에 넣는다(관리자 권한이 필요 없다).
using Microsoft.Win32;

namespace Dranslate;

internal static class LoginItem
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Dranslate";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public static bool Enabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(Name) is string s && s.Length > 0;
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(Name, Command);
            else k.DeleteValue(Name, false);
        }
    }

    /// <summary>앱을 옮긴 뒤에도 켜져 있으면 새 경로로 고쳐 둔다.</summary>
    public static void Refresh()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (k?.GetValue(Name) is string s && s != Command) k.SetValue(Name, Command);
    }
}
