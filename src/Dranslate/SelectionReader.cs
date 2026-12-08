// 다른 앱에서 고른 글과 그 위치를 읽는다.
// 먼저 UI Automation 의 TextPattern 으로 읽고, 안 되는 앱에서는(단축키로 부를 때만) Ctrl+C 로 복사해 읽은 뒤 클립보드를 되돌린다.
// 읽은 글은 번역에만 쓰고 어디에도 남기지 않는다.
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using Dranslate.Core;
using static Dranslate.Native;

namespace Dranslate;

/// <summary>고른 글과, 화면에서 그 글이 있는 자리(픽셀). 자리를 모르면 null.</summary>
internal sealed record Grab(string Text, RectD? Rect, PointD? Pointer = null);

internal static class SelectionReader
{
    /// <summary>UI Automation 은 앱에 따라 느리거나 멈출 수 있어서, 화면 스레드가 아닌 곳에서 시간을 정해 두고 묻는다.</summary>
    public static async Task<Grab?> ReadAsync(PointD? pressedAt = null, PointD? at = null, int timeoutMs = 1500)
    {
        var task = Task.Run(() =>
        {
            try { return Read(pressedAt, at); }
            catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException
                                          or System.Runtime.InteropServices.COMException or ArgumentException) { return null; }
        });
        var done = await Task.WhenAny(task, Task.Delay(timeoutMs));
        return done == task ? task.Result : null;
    }

    private static Grab? Read(PointD? pressedAt, PointD? at)
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || IsOurs(fg)) return null;

        var focused = AutomationElement.FocusedElement;
        App.Log($"uia fg={ClassName(fg)} focus={Describe(focused)} pressed={pressedAt}");
        if (focused != null && focused.Current.ProcessId == Environment.ProcessId) return null;

        // 글을 고른 곳(포커스가 있는 곳)과 그 위쪽에서 TextPattern 을 찾는다.
        // 찾지 못하면 마우스를 뗀 자리의 요소에서 다시 찾는다.
        var hit = FromFocus(focused, pressedAt);
        if (hit == null && at is { } p)
        {
            App.Log("uia focus: none, trying point");
            try { hit = FromElement(AutomationElement.FromPoint(new Point(p.X, p.Y)), pressedAt); }
            catch (ElementNotAvailableException) { }
        }
        return hit;
    }

    private static Grab? FromFocus(AutomationElement? focused, PointD? pressedAt) =>
        focused == null ? null : FromElement(focused, pressedAt);

    private static Grab? FromElement(AutomationElement? el, PointD? pressedAt)
    {
        var walker = TreeWalker.ControlViewWalker;
        for (var depth = 0; el != null && depth < 10; depth++)
        {
            if (el.Current.ProcessId == Environment.ProcessId) return null;
            if (el.TryGetCurrentPattern(TextPattern.Pattern, out var pat) && pat is TextPattern tp)
            {
                App.Log($"uia  text pattern at depth {depth}: {Describe(el)}");
                var g = FromPattern(el, tp, pressedAt);
                if (g != null) return g;
            }
            el = walker.GetParent(el);
        }
        return null;
    }

    private static Grab? FromPattern(AutomationElement el, TextPattern tp, PointD? pressedAt)
    {
        // 창을 끌어 옮긴 것과 글을 고른 것을 가른다: 누른 곳이 이 글 상자 안이어야 한다
        if (pressedAt is { } pa)
        {
            var b = el.Current.BoundingRectangle;
            if (!b.IsEmpty && b.Width > 1 && !new RectD(b.X, b.Y, b.Width, b.Height).Inflate(4).Contains(pa))
            {
                App.Log($"uia  pressed point outside box {b}");
                return null;
            }
        }
        if (tp.SupportedTextSelection == SupportedTextSelection.None) { App.Log("uia  no selection support"); return null; }
        TextPatternRange[] ranges;
        try { ranges = tp.GetSelection(); }
        catch (InvalidOperationException) { return null; }
        var text = string.Join("\n", ranges.Select(r => r.GetText(20000)).Where(s => !string.IsNullOrEmpty(s))).Trim();
        if (text.Length == 0) { App.Log($"uia  empty selection ({ranges.Length} ranges)"); return null; }

        RectD? rect = null;
        foreach (var r in ranges)
        {
            Rect[] rects;
            try { rects = r.GetBoundingRectangles(); }
            catch (InvalidOperationException) { continue; }
            foreach (var x in rects)
            {
                if (x.IsEmpty || (x.Width <= 1 && x.Height <= 1)) continue;
                var rd = new RectD(x.X, x.Y, x.Width, x.Height);
                rect = rect is { } u ? u.Union(rd) : rd;
            }
        }
        App.Log($"uia  read {text.Length} chars, rect={rect}");
        return new Grab(text, rect);
    }

    /// <summary>
    /// 브라우저(Edge, Chrome)의 PDF 보기인지. 이 보기는 고른 글을 UI Automation 으로 알려 주지 않아서,
    /// 드래그했을 때도 Ctrl+C 로 읽어야 한다. 창 제목이나 문서 주소에 ".pdf" 가 있으면 PDF 로 본다.
    /// </summary>
    public static async Task<bool> IsBrowserPdfAsync(PointD at)
    {
        var task = Task.Run(() =>
        {
            try { return IsBrowserPdf(at); }
            catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException
                                          or System.Runtime.InteropServices.COMException or ArgumentException) { return false; }
        });
        var done = await Task.WhenAny(task, Task.Delay(1000));
        return done == task && task.Result;
    }

    private static bool IsBrowserPdf(PointD at)
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || IsOurs(fg) || ClassName(fg) != "Chrome_WidgetWin_1") return false;
        if (WindowTitle(fg).Contains(".pdf", StringComparison.OrdinalIgnoreCase)) { App.Log("pdf: title"); return true; }
        // 제목에 파일 이름이 없으면, 마우스 아래 문서들의 주소를 본다
        var el = AutomationElement.FromPoint(new Point(at.X, at.Y));
        var walker = TreeWalker.ControlViewWalker;
        for (var depth = 0; el != null && depth < 12; depth++)
        {
            if (el.Current.ControlType == ControlType.Document
                && el.TryGetCurrentPattern(ValuePattern.Pattern, out var vp) && vp is ValuePattern v)
            {
                var url = v.Current.Value ?? "";
                var path = url.Split('?', '#')[0];
                if (path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                    || url.Contains("pdf", StringComparison.OrdinalIgnoreCase) && url.StartsWith("chrome-extension:"))
                {
                    App.Log("pdf: document address");
                    return true;
                }
            }
            el = walker.GetParent(el);
        }
        App.Log("pdf: no");
        return false;
    }

    private static string WindowTitle(IntPtr hwnd)
    {
        var sb = new System.Text.StringBuilder(512);
        GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    /// <summary>기록용 요소 설명. 글 내용은 적지 않는다.</summary>
    private static string Describe(AutomationElement? e)
    {
        if (e == null) return "null";
        try
        {
            var c = e.Current;
            return $"{c.ControlType.ProgrammaticName.Replace("ControlType.", "")}/{c.ClassName}/{c.FrameworkId} box={c.BoundingRectangle}";
        }
        catch (ElementNotAvailableException) { return "gone"; }
    }

    // MARK: Ctrl+C 로 읽기

    /// <summary>Ctrl+C 를 보내면 안 되는 창: 터미널에서 Ctrl+C 는 실행 중인 프로그램을 멈춘다.</summary>
    private static readonly string[] Terminals = ["ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS", "mintty", "PuTTY", "VirtualConsoleClass"];

    /// <summary>
    /// UI Automation 으로 읽을 수 없는 앱에서는 Ctrl+C 를 대신 눌러 복사한 뒤, 클립보드를 원래대로 돌려놓는다.
    /// 화면 스레드에서 불러야 한다(클립보드는 STA 에서만 쓸 수 있다).
    /// </summary>
    public static async Task<string?> CopySelectionAsync()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || IsOurs(fg) || Terminals.Contains(ClassName(fg))) return null;

        // 단축키의 Ctrl, Alt, Shift 를 아직 누르고 있으면 Ctrl+C 가 다른 조합이 된다. 뗄 때까지 잠깐 기다린다.
        for (var i = 0; i < 40; i++)
        {
            if (!KeyDown(0x10) && !KeyDown(0x11) && !KeyDown(0x12) && !KeyDown(0x5B) && !KeyDown(0x5C)) break;
            await Task.Delay(25);
        }

        var saved = SaveClipboard();
        var before = GetClipboardSequenceNumber();
        SendCtrlC();
        for (var i = 0; i < 24 && GetClipboardSequenceNumber() == before; i++) await Task.Delay(25);
        if (GetClipboardSequenceNumber() == before) return null;
        await Task.Delay(30); // 앱이 클립보드를 다 채울 틈

        string? text = null;
        for (var i = 0; i < 5 && text == null; i++)
        {
            try { text = Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
            catch (System.Runtime.InteropServices.COMException) { await Task.Delay(30); }
        }
        RestoreClipboard(saved);
        var t = text?.Trim();
        return string.IsNullOrEmpty(t) ? null : t;
    }

    private static void SendCtrlC()
    {
        static INPUT Key(ushort vk, bool up) => new()
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = up ? KEYEVENTF_KEYUP : 0 } },
        };
        INPUT[] inputs = [Key(0x11, false), Key(0x43, false), Key(0x43, true), Key(0x11, true)];
        SendInput((uint)inputs.Length, inputs, System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
    }

    private static DataObject? SaveClipboard()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var src = Clipboard.GetDataObject();
                if (src == null) return null;
                var copy = new DataObject();
                var any = false;
                foreach (var f in src.GetFormats(false))
                {
                    try
                    {
                        var d = src.GetData(f, false);
                        if (d == null) continue;
                        copy.SetData(f, d, false);
                        any = true;
                    }
                    catch (Exception e) when (e is System.Runtime.InteropServices.COMException or OutOfMemoryException
                                                  or InvalidOperationException or NotSupportedException) { }
                }
                return any ? copy : null;
            }
            catch (System.Runtime.InteropServices.COMException) { Thread.Sleep(20); }
        }
        return null;
    }

    private static void RestoreClipboard(DataObject? saved)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (saved == null) { Clipboard.Clear(); return; }
                // 되돌린 내용이 Windows 클립보드 기록(Win+V)에 한 번 더 쌓이지 않게 한다
                saved.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]), false);
                saved.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4]), false);
                Clipboard.SetDataObject(saved, true);
                return;
            }
            catch (System.Runtime.InteropServices.COMException) { Thread.Sleep(30); }
        }
    }
}
