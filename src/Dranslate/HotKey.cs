// 전역 단축키. RegisterHotKey 로 등록하고, 보이지 않는 메시지 창으로 받는다.
using System.Windows.Interop;
using Dranslate.Core;
using static Dranslate.Native;

namespace Dranslate;

internal sealed class HotKey : IDisposable
{
    private const int Id = 0x4452; // 'DR'
    private readonly HwndSource source;
    private bool registered;

    public event Action? Pressed;

    public HotKey()
    {
        source = new HwndSource(new HwndSourceParameters("Dranslate hotkey") { ParentWindow = new IntPtr(-3) }); // HWND_MESSAGE
        source.AddHook(WndProc);
    }

    /// <summary>다른 앱이 이미 쓰고 있으면 false.</summary>
    public bool Register(Shortcut s)
    {
        Unregister();
        registered = RegisterHotKey(source.Handle, Id, s.Mods | MOD_NOREPEAT, s.Vk);
        return registered;
    }

    public void Unregister()
    {
        if (registered) UnregisterHotKey(source.Handle, Id);
        registered = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == WM_HOTKEY && w.ToInt32() == Id)
        {
            handled = true;
            Pressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        source.Dispose();
    }
}
