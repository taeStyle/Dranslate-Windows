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
    private string result = "";
    private string? error;
    private bool busy;
    private string? copied;
    private int serial;
    private CancellationTokenSource? cts;
    private DateTime lastResize = DateTime.MinValue;
    private bool updatingTarget;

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
            if (e.Key == Key.Escape) { e.Handled = true; Hide(); }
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
        target = Languages.EffectiveTarget(sourceLang, App.Settings.ResolvedTarget(Native.PreferredUiLanguages()), system);
        Present();
        Run();
    }

    internal void ShowMessage(string text, PointD near)
    {
        Cancel();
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
        // 결과 글 상자에 포커스를 두어 Ctrl+C, Ctrl+A 가 바로 되게 한다
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => ResultBox.Focus());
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
        var o = Placement.Origin(size, anchor.Scale(1 / scale), screen, pointer is { } pp ? new PointD(pp.X / scale, pp.Y / scale) : null);

        var h = new WindowInteropHelper(this).Handle;
        int x = (int)Math.Round(o.X * scale), y = (int)Math.Round(o.Y * scale);
        int cw = (int)Math.Round(size.Width * scale), ch = (int)Math.Round(size.Height * scale);
        // 먼저 옮겨서 그 모니터의 배율을 받게 한 뒤 크기를 정한다
        Native.SetWindowPos(h, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        Native.SetWindowPos(h, Native.HWND_TOPMOST, x, y, cw, ch, Native.SWP_NOACTIVATE);
        App.Log($"layout scale={scale} size={size} px={cw}x{ch}");
        // 글꼴과 줄 간격 때문에 미리 잰 높이가 실제보다 작을 수 있다. 그려 본 뒤 넘치면, 최대 크기 안에서 창을 키운다.
        var max = Placement.MaxSize(screen).Height;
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

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        OpenSettingsRequested?.Invoke();
    }

    private void Result_SelectionChanged(object sender, RoutedEventArgs e) =>
        CopySelButton.IsEnabled = ResultBox.SelectionLength > 0;

    private void CopyAll_Click(object sender, RoutedEventArgs e) => Copy("all", result);
    private void CopySel_Click(object sender, RoutedEventArgs e) => Copy("sel", ResultBox.SelectedText);

    private async void Copy(string which, string text)
    {
        if (text.Length == 0) return;
        try { Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.COMException) { return; }
        copied = which;
        Refresh();
        await Task.Delay(1200);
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
        base.Hide();
    }

    internal bool Contains(PointD screenPx)
    {
        if (!IsVisible) return false;
        Native.GetWindowRect(new WindowInteropHelper(this).Handle, out var r);
        return screenPx.X >= r.Left && screenPx.X <= r.Right && screenPx.Y >= r.Top && screenPx.Y <= r.Bottom;
    }
}
