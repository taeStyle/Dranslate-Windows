// 다른 앱에서 마우스로 글을 끌어 고르거나 두 번 눌러 고르면 알려 준다.
// 저수준 마우스 훅(WH_MOUSE_LL)은 따로 둔 스레드에서 돌린다. 앱 화면이 바빠도 마우스가 느려지지 않게.
using System.Windows.Threading;
using Dranslate.Core;
using static Dranslate.Native;

namespace Dranslate;

internal sealed class MouseWatcher : IDisposable
{
    /// <summary>끌어서 고르기가 끝났다: (누른 곳, 뗀 곳) 픽셀 좌표.</summary>
    public event Action<PointD, PointD>? Selected;

    /// <summary>다른 곳을 누르거나 스크롤했다(번역 버튼을 치울 때). 누른 곳 픽셀 좌표.</summary>
    public event Action<PointD>? OtherInput;

    private readonly Dispatcher ui;
    private Thread? thread;
    private uint threadId;
    private IntPtr hook;
    private HookProc? proc;

    private POINT downAt;
    private uint lastDownTime;
    private POINT lastDownAt;
    private int clicks;

    public MouseWatcher(Dispatcher ui) => this.ui = ui;

    public void Start()
    {
        if (thread != null) return;
        var ready = new ManualResetEventSlim();
        thread = new Thread(() =>
        {
            threadId = GetCurrentThreadId();
            proc = Callback;
            hook = SetWindowsHookEx(WH_MOUSE_LL, proc, GetModuleHandle(null), 0);
            ready.Set();
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        })
        { IsBackground = true, Name = "Dranslate mouse hook" };
        thread.Start();
        ready.Wait(2000);
    }

    /// <summary>훅 함수는 아주 빨리 끝나야 한다. 일은 화면 스레드에 넘기고 바로 돌아온다.</summary>
    private IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var msg = (int)wParam;
            var info = System.Runtime.InteropServices.Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            var p = info.pt;
            switch (msg)
            {
                case WM_LBUTTONDOWN:
                    var dt = info.time - lastDownTime;
                    var near = Math.Abs(p.X - lastDownAt.X) <= GetSystemMetrics(SM_CXDOUBLECLK)
                            && Math.Abs(p.Y - lastDownAt.Y) <= GetSystemMetrics(SM_CYDOUBLECLK);
                    clicks = dt <= GetDoubleClickTime() && near ? clicks + 1 : 1;
                    lastDownTime = info.time;
                    lastDownAt = p;
                    downAt = p;
                    ui.BeginInvoke(() => OtherInput?.Invoke(new PointD(p.X, p.Y)));
                    break;
                case WM_LBUTTONUP:
                    var start = downAt;
                    var dragged = Math.Sqrt(Math.Pow(p.X - start.X, 2) + Math.Pow(p.Y - start.Y, 2)) > 6;
                    if (dragged || clicks >= 2)
                        ui.BeginInvoke(() => Selected?.Invoke(new PointD(start.X, start.Y), new PointD(p.X, p.Y)));
                    break;
                case WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_MOUSEWHEEL or WM_MOUSEHWHEEL:
                    ui.BeginInvoke(() => OtherInput?.Invoke(new PointD(p.X, p.Y)));
                    break;
            }
        }
        return CallNextHookEx(hook, code, wParam, lParam);
    }

    public void Dispose()
    {
        if (threadId != 0) PostThreadMessage(threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        thread = null;
    }
}
