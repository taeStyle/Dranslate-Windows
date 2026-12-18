// 번역 창. 고른 글 옆에, 모든 창 위에 뜨고 키보드 포커스를 가져간다. Esc 로 닫는다.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Dranslate.Core;
using static Dranslate.Core.Strings;

namespace Dranslate;

public partial class TranslationWindow : Window
{
    /// <summary>글 바깥 부분의 높이: 위 막대 44, 선 1, 글 위아래 여백 24, 아래 줄 30</summary>
    private const double Chrome = 99;
    private const double TextPadding = 16;

    private string source = "";
    private string? sourceLang;
    private string target = "en";
    /// <summary>설정한 내 언어. 받은 글이 이 언어면 내가 쓴 글을 옮기는 중이므로 답장 쓰기를 숨긴다.</summary>
    private string mine = "ko";
    private string result = "";
    private string? error;
    private bool busy;
    private string? copied;
    private int serial;
    private CancellationTokenSource? cts;
    private DateTime lastResize = DateTime.MinValue;
    private bool updatingTarget;

    // 답장 쓰기. 받은 메시지(source)의 언어(sourceLang)로 옮기고, 내 언어(target)로 되돌려 보인다.
    private bool replying;
    private string replyResult = "";
    private string replyBack = "";
    private string? replyError;
    private bool replyBusy;
    private int replySerial;
    private CancellationTokenSource? replyCts;
    private bool sendQueued;
    private string lastSent = "";
    private DateTime lastSentAt = DateTime.MinValue;
    private int replyLines;

    private RectD anchor;     // 고른 글의 자리(픽셀)
    private PointD? pointer;  // 마우스 자리(픽셀)

    internal event Action? OpenSettingsRequested;

    public TranslationWindow()
    {
        InitializeComponent();
        Theme.Apply(this);
        SourceInitialized += (_, _) => Theme.Decorate(this);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                // 쓰던 답장이 있으면 첫 Esc 는 답장 칸만 접는다. 실수로 날리지 않게.
                if (replying && ReplyBox.Text.Length > 0) CloseReply();
                else Hide();
                return;
            }
            if (replying && ReplyBox.IsKeyboardFocusWithin && Keyboard.Modifiers == ModifierKeys.None)
            {
                // Enter 는 옮기기, Shift+Enter 는 줄 바꿈(글 상자가 알아서 한다).
                // 한글 입력기는 글자를 조합하는 중에 누른 Enter 를 ImeProcessed 로 보낸다. 그 글자가 글 상자에 들어간 뒤에 옮긴다.
                // 일본어·중국어 입력기의 Enter 는 후보를 고르는 것이라 옮기지 않는다.
                var imeEnter = e.Key == Key.ImeProcessed && e.ImeProcessedKey == Key.Enter
                               && InputLanguageManager.Current.CurrentInputLanguage.TwoLetterISOLanguageName == "ko";
                if (e.Key == Key.Enter || imeEnter)
                {
                    if (e.Key == Key.Enter) e.Handled = true;
                    SendSoon();
                }
            }
        };
        new WindowInteropHelper(this).EnsureHandle();
    }

    // MARK: 열기

    internal void Show(Grab g)
    {
        anchor = g.Rect ?? new RectD((g.Pointer?.X ?? 0) - 1, (g.Pointer?.Y ?? 0) - 10, 2, 20);
        pointer = g.Pointer;
        source = g.Text;
        sourceLang = LanguageDetector.Detect(g.Text);
        var system = Languages.SystemDefault(Native.PreferredUiLanguages());
        mine = App.Settings.ResolvedTarget(Native.PreferredUiLanguages());
        target = Languages.EffectiveTarget(sourceLang, mine, system);
        ResetReply();
        Present();
        Run();
    }

    internal void ShowMessage(string text, PointD near)
    {
        Cancel();
        ResetReply();
        anchor = new RectD(near.X - 1, near.Y - 10, 2, 20);
        pointer = null;
        source = ""; sourceLang = null; result = ""; busy = false;
        error = text;
        Present();
    }

    private void Present()
    {
        // 다른 프로그램이 창을 최소화해 두었을 수도 있다
        if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
        Theme.Apply(this);
        Refresh();
        Layout();
        if (!IsVisible) Show();
        Activate();
        Native.ForceForeground(new WindowInteropHelper(this).Handle);
        Activate();
        App.Log($"present visible={IsVisible} fg={Native.IsOurs(Native.GetForegroundWindow())} error={error != null}");
        // 결과 글 상자에 포커스를 두어 Ctrl+C, Ctrl+A 가 바로 되게 한다. 답장 중이면 답장 칸에.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (replying) ReplyBox.Focus(); else ResultBox.Focus(); });
    }

    // MARK: 번역

    private void Cancel()
    {
        serial++;
        cts?.Cancel();
        cts = null;
    }

    private async void Run()
    {
        Cancel();
        var my = serial;
        result = ""; error = null; busy = true; copied = null;
        Refresh();
        Layout();
        var c = cts = new CancellationTokenSource();
        try
        {
            var task = GeminiClient.TranslateAsync(source, target, partial =>
            {
                if (my != serial) return;
                result = partial;
                busy = false;
                Refresh();
                // 창 크기는 너무 자주 바꾸지 않는다
                if ((DateTime.Now - lastResize).TotalMilliseconds > 200) { lastResize = DateTime.Now; Layout(); }
            }, c.Token);
            Refresh(); // 아래 줄에 이번에 쓰는 모델을 보인다
            var r = await task;
            if (my != serial) return;
            result = r;
            busy = false;
        }
        catch (GeminiException e)
        {
            if (my != serial) return;
            error = e.Message;
            busy = false;
        }
        catch (OperationCanceledException) { return; }
        Refresh();
        Layout();
    }

    // MARK: 화면

    private void Refresh()
    {
        BusyText.Text = T("번역 중…", "Translating…");
        CopyAllText.Text = copied == "all" ? T("복사됨", "Copied") : T("전체 복사", "Copy All");
        CopyAllIcon.Text = copied == "all" ? "" : "";
        CopySelButton.Content = copied == "sel" ? T("복사됨", "Copied") : T("선택 복사", "Copy Selected");
        CopyAllButton.ToolTip = T("번역문 전체를 클립보드에 복사", "Copy the whole translation");
        CopySelButton.ToolTip = T("번역문에서 고른 부분만 복사", "Copy only the part you selected");
        CloseButton.ToolTip = T("닫기 (Esc)", "Close (Esc)");
        CopyAllButton.IsEnabled = result.Length > 0;
        CopySelButton.IsEnabled = ResultBox.SelectionLength > 0;

        LangPanel.Visibility = error == null || source.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        SourceLabel.Text = sourceLang != null ? Languages.Name(sourceLang, Ui) : T("자동 감지", "Detected");
        FillTargets();

        BusyPanel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ErrorPanel.Visibility = !busy && error != null ? Visibility.Visible : Visibility.Collapsed;
        ResultBox.Visibility = !busy && error == null ? Visibility.Visible : Visibility.Collapsed;
        ErrorText.Text = error ?? "";
        var keyProblem = error != null && (error == Gemini.NoKey || error.Contains(T("키", "key")) || error.Contains(T("모델", "model")));
        SettingsButton.Visibility = keyProblem ? Visibility.Visible : Visibility.Collapsed;
        SettingsButton.Content = T("설정 열기", "Open Settings");
        if (ResultBox.Text != result)
        {
            ResultBox.Text = result;
            ResultBox.ScrollToHome();
        }

        // 번역 중이거나 끝났으면 실제로 쓴 모델(늦어서 바꿨을 수 있다)
        FooterText.Text = "Gemini · " + (GeminiClient.LastModel ?? GeminiClient.Model);
        FooterLink.Content = T("다시 번역", "Translate again");
        FooterLink.Visibility = source.Length > 0 && !busy ? Visibility.Visible : Visibility.Collapsed;
        ReplyLink.Content = replying ? T("답장 닫기", "Close reply") : T("답장 쓰기", "Reply");
        ReplyLink.ToolTip = T("답장을 쓰면 받은 메시지의 언어와 말투로 옮겨요", "Write a reply and get it in the sender's language and tone");
        ReplyLink.Visibility = CanReply || replying ? Visibility.Visible : Visibility.Collapsed;
        RefreshReply();
    }

    /// <summary>받은 메시지의 언어를 알고, 그 언어가 내 언어(설정)와 번역 언어 모두와 다르고, 번역이 끝났을 때만 답장을 쓸 수 있다.</summary>
    private bool CanReply => source.Length > 0 && sourceLang != null && sourceLang != target && sourceLang != mine
                             && !busy && error == null && result.Length > 0;

    private void RefreshReply()
    {
        ReplyPanel.Visibility = replying ? Visibility.Visible : Visibility.Collapsed;
        if (!replying) return;
        var to = sourceLang != null ? Languages.Name(sourceLang, Ui) : "";
        ReplyHint.Text = T($"답장을 쓰고 Enter 를 누르면 {to}로 옮겨 복사해요 (줄 바꿈은 Shift+Enter)",
                           $"Write a reply and press Enter to translate it into {to} and copy it (Shift+Enter for a new line)");
        ReplyButton.Content = T("옮기기", "Translate");
        ReplyButton.IsEnabled = ReplyBox.Text.Trim().Length > 0;
        ReplyBusyText.Text = T("옮기는 중…", "Translating…");
        ReplyBusyPanel.Visibility = replyBusy && replyResult.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ReplyCopyButton.Content = copied == "reply" ? T("복사됨 · 채팅 창에 Ctrl+V", "Copied · Ctrl+V in your chat") : T("다시 복사", "Copy again");
        ReplyCopyButton.Visibility = replyResult.Length > 0 && !replyBusy ? Visibility.Visible : Visibility.Collapsed;
        ReplyError.Text = replyError ?? "";
        ReplyError.Visibility = replyError != null ? Visibility.Visible : Visibility.Collapsed;
        if (ReplyResult.Text != replyResult) ReplyResult.Text = replyResult;
        ReplyResult.Visibility = replyResult.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        BackText.Text = replyBack.Length > 0 ? T("되돌려 보면: ", "Back-translated: ") + replyBack : "";
        BackText.Visibility = replyBack.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void FillTargets()
    {
        updatingTarget = true;
        if (TargetBox.Items.Count != Languages.Codes.Length || (string?)((ComboBoxItem)TargetBox.Items[0]).Tag == null
            || ((ComboBoxItem)TargetBox.Items[0]).Content as string != Languages.Name(Languages.Codes[0], Ui))
        {
            TargetBox.Items.Clear();
            foreach (var c in Languages.Codes) TargetBox.Items.Add(new ComboBoxItem { Content = Languages.Name(c, Ui), Tag = c });
        }
        TargetBox.SelectedIndex = Array.IndexOf(Languages.Codes, target);
        updatingTarget = false;
    }

    /// <summary>재어 본 높이가 실제로 그린 높이보다 모자랄 때 더하는 높이(DIP).</summary>
    private double grow;
    private int growTries;

    /// <summary>글 길이에 맞춰 창 크기를 정하고, 고른 글 옆에 둔다.</summary>
    private void Layout() => Layout(false);

    private void Layout(bool correcting)
    {
        if (!correcting) { grow = 0; growTries = 0; }
        var text = result.Length > 0 ? result : error ?? source;
        var p = pointer ?? new PointD(anchor.MidX, anchor.MidY);
        var (work, scale) = Native.Monitor((int)p.X, (int)p.Y);
        // 계산은 그 모니터의 DIP 로 한다
        var screen = new RectD(work.Left, work.Top, work.Width, work.Height).Scale(1 / scale);
        var extra = error != null ? (SettingsButton.Visibility == Visibility.Visible ? 40 : 0) : 0;
        var size = Placement.Size(TextWidth(text), w => TextHeight(text, w), Chrome + extra + grow, TextPadding, screen);
        var max = Placement.MaxSize(screen).Height;
        var h = new WindowInteropHelper(this).Handle;
        int x, y;
        if (replying)
        {
            // 답장 칸 높이만큼 키운다. 답장 칸이 있으면 화면의 60% 까지 쓴다. 넘치면 위의 번역문이 스크롤된다.
            max = Math.Max(max, Math.Round(screen.Height * 0.6));
            ReplyPanel.Measure(new Size(Math.Max(10, size.Width - 26), double.PositiveInfinity));
            size = new SizeD(size.Width, Math.Min(size.Height + ReplyPanel.DesiredSize.Height, max));
            // 이미 떠 있는 창은 그 자리에 둔다(사용자가 옮겼을 수 있다). 아래가 화면을 넘으면 위로 올린다.
            Native.GetWindowRect(h, out var r);
            x = r.Left;
            y = Math.Max(work.Top, Math.Min(r.Top, work.Top + work.Height - (int)Math.Round(size.Height * scale)));
        }
        else
        {
            var o = Placement.Origin(size, anchor.Scale(1 / scale), screen, pointer is { } pp ? new PointD(pp.X / scale, pp.Y / scale) : null);
            x = (int)Math.Round(o.X * scale); y = (int)Math.Round(o.Y * scale);
        }

        int cw = (int)Math.Round(size.Width * scale), ch = (int)Math.Round(size.Height * scale);
        // 먼저 옮겨서 그 모니터의 배율을 받게 한 뒤 크기를 정한다
        Native.SetWindowPos(h, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        Native.SetWindowPos(h, Native.HWND_TOPMOST, x, y, cw, ch, Native.SWP_NOACTIVATE);
        App.Log($"layout scale={scale} size={size} px={cw}x{ch} reply={replying}");
        // 글꼴과 줄 간격 때문에 미리 잰 높이가 실제보다 작을 수 있다. 그려 본 뒤 넘치면, 최대 크기 안에서 창을 키운다.
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () =>
        {
            App.Log($"after window={ActualWidth:F0}x{ActualHeight:F0} box={ResultBox.ActualWidth:F0}x{ResultBox.ActualHeight:F0} extent={ResultBox.ExtentHeight:F0} viewport={ResultBox.ViewportHeight:F0}");
            if (ResultBox.Visibility != Visibility.Visible) return;
            var over = ResultBox.ExtentHeight - ResultBox.ViewportHeight;
            if (over > 0.5 && size.Height < max && growTries < 3)
            {
                growTries++;
                grow += over + 2;
                Layout(true);
            }
        });
    }

    private TextBlock Measurer(double? width) => new()
    {
        FontFamily = ResultBox.FontFamily,
        FontSize = ResultBox.FontSize,
        TextWrapping = width == null ? TextWrapping.NoWrap : TextWrapping.Wrap,
    };

    /// <summary>한 줄로 늘어놓았을 때 가장 긴 줄의 너비.</summary>
    private double TextWidth(string s)
    {
        var max = 0.0;
        foreach (var line in s.Split('\n'))
        {
            var tb = Measurer(null);
            tb.Text = line;
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            max = Math.Max(max, tb.DesiredSize.Width);
        }
        return max + 6; // 글 상자 안쪽 여백
    }

    /// <summary>너비 width 로 줄을 바꿨을 때의 높이. 글 상자는 TextBlock 보다 줄 간격이 넓어서, 같은 모양의 글 상자로 잰다.</summary>
    private double TextHeight(string s, double width)
    {
        var tb = new TextBox
        {
            Text = s.Length == 0 ? " " : s,
            FontFamily = ResultBox.FontFamily,
            FontSize = ResultBox.FontSize,
            TextWrapping = TextWrapping.Wrap,
            Template = ResultBox.Template,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
        };
        tb.ApplyTemplate();
        tb.Measure(new Size(Math.Max(10, width), double.PositiveInfinity));
        // 창 테두리와 반올림으로 마지막 줄 아래가 잘리지 않게 조금 남긴다
        return tb.DesiredSize.Height + 8;
    }

    // MARK: 버튼

    private void Header_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement fe && (fe == Header || fe is TextBlock { Parent: StackPanel { Name: "LangPanel" } }))
            DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Hide();

    private void Target_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (updatingTarget || TargetBox.SelectedItem is not ComboBoxItem { Tag: string code } || code == target) return;
        App.Settings.Target = code;
        App.SaveSettings();
        target = code;
        if (source.Length > 0) Run();
    }

    private void Retry_Click(object sender, RoutedEventArgs e) => Run();

    // MARK: 답장

    private void Reply_Click(object sender, RoutedEventArgs e)
    {
        if (replying) { CloseReply(); return; }
        replying = true;
        replyLines = 0;
        Refresh();
        Layout();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => ReplyBox.Focus());
    }

    /// <summary>답장 칸만 접는다. 쓰던 글은 남겨 두어 다시 열면 이어 쓸 수 있다.</summary>
    private void CloseReply()
    {
        CancelReply();
        replying = false;
        Refresh();
        Layout();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => ResultBox.Focus());
    }

    /// <summary>새 글을 번역하거나 창을 닫으면 답장은 처음부터.</summary>
    private void ResetReply()
    {
        CancelReply();
        replying = false;
        replyResult = ""; replyBack = ""; replyError = null;
        lastSent = "";
        if (copied == "reply") copied = null;
        ReplyBox.Text = "";
        RefreshReply();
    }

    private void CancelReply()
    {
        replySerial++;
        replyCts?.Cancel();
        replyCts = null;
        replyBusy = false;
    }

    private void ReplySend_Click(object sender, RoutedEventArgs e) => SendSoon();

    private void ReplyCopy_Click(object sender, RoutedEventArgs e) => Copy("reply", replyResult, 4000);

    private void ReplyBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!replying) return;
        ReplyButton.IsEnabled = ReplyBox.Text.Trim().Length > 0;
        // 줄 수가 바뀌면 창 높이를 다시 맞춘다(입력 칸은 몇 줄까지 커진다)
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var lines = ReplyBox.LineCount;
            if (lines > 0 && lines != replyLines) { replyLines = lines; Layout(); }
        });
    }

    /// <summary>입력기가 마지막 글자를 글 상자에 넣은 다음에 옮긴다. 같은 Enter 가 두 번 와도 한 번만.</summary>
    private void SendSoon()
    {
        if (sendQueued) return;
        sendQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { sendQueued = false; RunReply(); });
    }

    private async void RunReply()
    {
        var text = ReplyBox.Text.Trim();
        if (!replying || text.Length == 0 || sourceLang == null) return;
        if (text == lastSent && (DateTime.Now - lastSentAt).TotalMilliseconds < 800) return;
        lastSent = text; lastSentAt = DateTime.Now;

        CancelReply();
        var my = replySerial;
        var to = sourceLang;
        var back = target;
        replyResult = ""; replyBack = ""; replyError = null; replyBusy = true;
        if (copied == "reply") copied = null;
        RefreshReply();
        Layout();
        var c = replyCts = new CancellationTokenSource();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            // 받은 메시지를 함께 보내 그 말투(격식, 반말·존댓말)에 맞춘다
            var r = await GeminiClient.TranslateAsync(text, to, partial =>
            {
                if (my != replySerial) return;
                replyResult = partial;
                RefreshReply();
                if ((DateTime.Now - lastResize).TotalMilliseconds > 200) { lastResize = DateTime.Now; Layout(); }
            }, c.Token, replyTo: source);
            if (my != replySerial) return;
            replyResult = r.Trim();
            replyBusy = false;
            App.Log($"reply: {to} in {clock.ElapsedMilliseconds} ms");
        }
        catch (GeminiException e)
        {
            if (my != replySerial) return;
            replyError = e.Message;
            replyBusy = false;
            RefreshReply();
            Layout();
            return;
        }
        catch (OperationCanceledException) { return; }

        // 채팅 창에 바로 붙여 넣을 수 있게 복사해 둔다(붙여 넣기는 사용자가 한다)
        Copy("reply", replyResult, 4000);
        RefreshReply();
        Layout();

        // 뜻이 맞게 옮겨졌는지 내 언어로 되돌려 보인다. 안 되면 조용히 넘어간다.
        try
        {
            var b = await GeminiClient.TranslateAsync(replyResult, back, _ => { }, c.Token);
            if (my != replySerial) return;
            replyBack = b.Trim();
            App.Log($"reply: back to {back} in {clock.ElapsedMilliseconds} ms");
        }
        catch (GeminiException e) { App.Log("reply: back-translation failed: " + e.Message); return; }
        catch (OperationCanceledException) { return; }
        RefreshReply();
        Layout();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        OpenSettingsRequested?.Invoke();
    }

    private void Result_SelectionChanged(object sender, RoutedEventArgs e) =>
        CopySelButton.IsEnabled = ResultBox.SelectionLength > 0;

    private void CopyAll_Click(object sender, RoutedEventArgs e) => Copy("all", result);
    private void CopySel_Click(object sender, RoutedEventArgs e) => Copy("sel", ResultBox.SelectedText);

    private async void Copy(string which, string text, int showMs = 1200)
    {
        if (text.Length == 0) return;
        try { Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.COMException) { return; }
        copied = which;
        Refresh();
        await Task.Delay(showMs);
        if (copied == which) { copied = null; Refresh(); }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Alt+F4 등으로 닫아도 숨기기만 한다(다음에 다시 쓴다)
        if (App.Quitting) return;
        e.Cancel = true;
        Hide();
    }

    internal new void Hide()
    {
        App.Log("hide " + new System.Diagnostics.StackTrace(1, false).GetFrame(0)?.GetMethod()?.Name);
        Cancel();
        ResetReply();
        base.Hide();
    }

    internal bool Contains(PointD screenPx)
    {
        if (!IsVisible) return false;
        Native.GetWindowRect(new WindowInteropHelper(this).Handle, out var r);
        return screenPx.X >= r.Left && screenPx.X <= r.Right && screenPx.Y >= r.Top && screenPx.Y <= r.Bottom;
    }
}
