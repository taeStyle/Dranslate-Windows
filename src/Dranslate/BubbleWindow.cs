// 고른 글 옆에 뜨는 작은 번역 버튼. 다른 앱의 포커스를 빼앗지 않고(WS_EX_NOACTIVATE) 한 번에 눌린다.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dranslate.Core;
using static Dranslate.Native;

namespace Dranslate;

internal sealed class BubbleWindow : Window
{
    private const double Side = 32;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(6) };

    public event Action? Clicked;

    public BubbleWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Width = Side;
        Height = Side;
        Cursor = Cursors.Hand;
        ToolTip = Strings.T("번역하기", "Translate");

        var img = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/Assets/AppIcon64.png")),
            Width = 28, Height = 28,
        };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        Content = new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0xFF, 0xFF, 0xFF)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Child = img,
        };
        MouseLeftButtonUp += (_, e) => { e.Handled = true; Clicked?.Invoke(); };
        timer.Tick += (_, _) => HideBubble();

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        };
        new WindowInteropHelper(this).EnsureHandle();
    }

    /// <summary>마우스를 뗀 곳(픽셀) 오른쪽 아래에 띄운다.</summary>
    public void ShowNear(PointD p)
    {
        var (work, scale) = Monitor((int)p.X, (int)p.Y);
        var screen = new RectD(work.Left, work.Top, work.Width, work.Height);
        var side = Side * scale;
        var o = Placement.Bubble(p, new SizeD(side, side), screen);
        var h = new WindowInteropHelper(this).Handle;
        SetWindowPos(h, HWND_TOPMOST, (int)o.X, (int)o.Y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
        SetWindowPos(h, HWND_TOPMOST, (int)o.X, (int)o.Y, (int)side, (int)side, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        if (!IsVisible) Show();
        timer.Stop();
        timer.Start();
    }

    public void HideBubble()
    {
        timer.Stop();
        if (IsVisible) Hide();
    }

    public bool Contains(PointD p)
    {
        if (!IsVisible) return false;
        GetWindowRect(new WindowInteropHelper(this).Handle, out var r);
        return p.X >= r.Left && p.X <= r.Right && p.Y >= r.Top && p.Y <= r.Bottom;
    }
}
