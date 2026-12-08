// Dranslate 앱 시작. 트레이 아이콘으로 상주하며, 드래그와 단축키로 번역 창을 연다.
using System.IO;
using System.Windows;
using Dranslate.Core;
using static Dranslate.Core.Strings;
using Forms = System.Windows.Forms;

namespace Dranslate;

public partial class App : Application
{
    public static AppSettings Settings { get; private set; } = new();
    public static bool Quitting { get; private set; }
    public static new App Current => (App)Application.Current;

    private static readonly string SettingsPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName, "settings.json");

    private Mutex? single;
    private Forms.NotifyIcon? tray;
    private MouseWatcher? watcher;
    private HotKey? hotKey;
    private BubbleWindow? bubble;
    private TranslationWindow? translation;
    private SettingsWindow? settingsWindow;
    private Grab? pending;
    private Shortcut? registered;
    private bool? registeredOn;
    private bool paused;

    /// <summary>단축키를 다른 앱이 이미 쓰고 있으면 true. 설정 창에서 알려 준다.</summary>
    public bool ShortcutTaken { get; private set; }

    private static string? logPath;

    /// <summary>개발할 때만(--log) 무슨 일이 있었는지 %LOCALAPPDATA%\Dranslate\debug.log 에 적는다.</summary>
    public static void Log(string s)
    {
        if (logPath == null) return;
        try { File.AppendAllText(logPath, $"{DateTime.Now:HH:mm:ss.fff} {s}{Environment.NewLine}"); } catch (IOException) { }
    }

    public static void SaveSettings()
    {
        try { Settings.Save(SettingsPath); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // 한 번만 뜬다. 이미 떠 있으면 그쪽 설정 창을 연다.
        single = new Mutex(true, @"Local\Dranslate.SingleInstance", out var first);
        var openEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Dranslate.OpenSettings");
        if (!first)
        {
            openEvent.Set();
            Quitting = true;
            Shutdown();
            return;
        }
        new Thread(() =>
        {
            while (openEvent.WaitOne()) Dispatcher.BeginInvoke(OpenSettings);
        }) { IsBackground = true }.Start();

        if (e.Args.Contains("--log"))
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName);
            Directory.CreateDirectory(dir);
            logPath = Path.Combine(dir, "debug.log");
        }
        DispatcherUnhandledException += (_, x) => { Log("ERROR " + x.Exception); };
        Settings = AppSettings.Load(SettingsPath);
        Strings.Choice = Parse(Settings.Language);
        LoginItem.Refresh();

        translation = new TranslationWindow();
        translation.OpenSettingsRequested += OpenSettings;
        bubble = new BubbleWindow();
        bubble.Clicked += () =>
        {
            bubble.HideBubble();
            if (pending != null) translation.Show(pending);
        };

        watcher = new MouseWatcher(Dispatcher);
        watcher.Selected += OnDragged;
        watcher.OtherInput += p => { if (!bubble.Contains(p)) bubble.HideBubble(); };
        watcher.Start();

        hotKey = new HotKey();
        hotKey.Pressed += () => _ = TranslateNow();
        ApplyShortcut();

        MakeTray();

        // 개발할 때: --try "글" 로 화면 가운데 글을 번역해 본다
        var args = e.Args;
        var i = Array.IndexOf(args, "--try");
        if (i >= 0 && i + 1 < args.Length)
        {
            Native.GetCursorPos(out var c);
            var (work, _) = Native.Monitor(c.X, c.Y);
            var cx = work.Left + work.Width / 2.0; var cy = work.Top + work.Height / 2.0;
            translation.Show(new Grab(args[i + 1], new RectD(cx - 150, cy, 300, 40)));
        }
        else if (!KeyStore.Has || args.Contains("--settings"))
        {
            // 처음에는 Gemini 키를 넣도록 설정 창을 연다
            OpenSettings();
        }
    }

    // MARK: 트레이

    private void MakeTray()
    {
        var iconStream = GetResourceStream(new Uri("pack://application:,,,/Assets/AppIcon.ico"))!.Stream;
        tray = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(iconStream, Forms.SystemInformation.SmallIconSize),
            Text = AppName,
            Visible = true,
            ContextMenuStrip = new Forms.ContextMenuStrip(),
        };
        tray.ContextMenuStrip.Opening += (_, _) => BuildMenu();
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) OpenSettings(); };
        BuildMenu();
    }

    // 메뉴는 열 때마다 새로 만든다(단축키나 언어가 바뀌었을 수 있다)
    private void BuildMenu()
    {
        var m = tray!.ContextMenuStrip!;
        m.Items.Clear();
        var go = new Forms.ToolStripMenuItem(T("고른 글 번역하기", "Translate Selection"));
        if (Settings.ShortcutOn) go.ShortcutKeyDisplayString = Settings.Shortcut.Display;
        // 메뉴를 여는 순간 원래 앱의 포커스가 트레이로 넘어오므로, 메뉴가 닫힌 뒤 앞 창으로 돌아가 읽는다
        go.Click += async (_, _) => { await Task.Delay(250); await TranslateNow(); };
        m.Items.Add(go);
        if (!KeyStore.Has)
        {
            var k = new Forms.ToolStripMenuItem("⚠ " + T("Gemini 키 넣기…", "Add Gemini Key…"));
            k.Click += (_, _) => OpenSettings();
            m.Items.Add(k);
        }
        m.Items.Add(new Forms.ToolStripSeparator());
        var s = new Forms.ToolStripMenuItem(T("설정…", "Settings…"));
        s.Click += (_, _) => OpenSettings();
        m.Items.Add(s);
        m.Items.Add(new Forms.ToolStripSeparator());
        var q = new Forms.ToolStripMenuItem(T($"{AppName} 종료", $"Quit {AppName}"));
        q.Click += (_, _) => Quit();
        m.Items.Add(q);
    }

    public void RefreshTexts()
    {
        BuildMenu();
        bubble!.ToolTip = T("번역하기", "Translate");
    }

    // MARK: 단축키

    public void ApplyShortcut()
    {
        var s = Settings.Shortcut; var on = Settings.ShortcutOn && !paused;
        if (s == registered && on == registeredOn) return;
        registered = s;
        registeredOn = on;
        if (on) ShortcutTaken = !hotKey!.Register(s);
        else { hotKey!.Unregister(); ShortcutTaken = false; }
    }

    /// <summary>설정 창에서 새 단축키를 받는 동안에는 잠시 끈다.</summary>
    public void PauseShortcut(bool pause)
    {
        paused = pause;
        ApplyShortcut();
    }

    // MARK: 번역 열기

    private async void OnDragged(PointD start, PointD up)
    {
        if (Settings.DragMode == DragMode.Off) return;
        if (translation!.Contains(start) || bubble!.Contains(start)) return;
        // 앱이 고른 글을 정리할 틈을 조금 준다
        await Task.Delay(120);
        var g = await SelectionReader.ReadAsync(start, up);
        if (g == null) return;
        var fallback = new RectD(Math.Min(start.X, up.X), Math.Min(start.Y, up.Y) - 10,
                                 Math.Max(Math.Abs(up.X - start.X), 2), Math.Abs(up.Y - start.Y) + 20);
        // 앱에 따라 엉뚱하게 큰 사각형을 주기도 한다. 마우스를 뗀 곳이 그 안에 없으면 끈 자리로 대신한다.
        var rect = g.Rect is { } r && r.Inflate(40).Contains(up) ? r : fallback;
        var grab = g with { Rect = rect, Pointer = up };
        if (Settings.DragMode == DragMode.Instant) translation.Show(grab);
        else
        {
            pending = grab;
            bubble!.ShowNear(up);
        }
    }

    /// <summary>단축키나 메뉴로 부를 때. 고른 글을 읽고, 읽을 수 없으면 Ctrl+C 로 복사해서 읽는다.</summary>
    private async Task TranslateNow()
    {
        bubble!.HideBubble();
        Native.GetCursorPos(out var c);
        var mouse = new PointD(c.X, c.Y);
        var g = await SelectionReader.ReadAsync();
        if (g != null)
        {
            translation!.Show(g with { Pointer = mouse });
            return;
        }
        var text = await SelectionReader.CopySelectionAsync();
        if (text != null) translation!.Show(new Grab(text, null, mouse));
        else translation!.ShowMessage(T("번역할 글을 먼저 드래그해서 골라 주세요.", "Select some text first, then try again."), mouse);
    }

    public void OpenSettings()
    {
        if (settingsWindow == null)
        {
            settingsWindow = new SettingsWindow();
            settingsWindow.Closed += (_, _) => settingsWindow = null;
            settingsWindow.Show();
        }
        if (settingsWindow.WindowState == WindowState.Minimized) settingsWindow.WindowState = WindowState.Normal;
        settingsWindow.Activate();
        Native.ForceForeground(new System.Windows.Interop.WindowInteropHelper(settingsWindow).Handle);
    }

    private void Quit()
    {
        Quitting = true;
        watcher?.Dispose();
        hotKey?.Dispose();
        if (tray != null) { tray.Visible = false; tray.Dispose(); }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Quitting = true;
        if (tray != null) tray.Visible = false;
        base.OnExit(e);
    }
}
