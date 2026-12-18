// 설정 창: 여는 방법(드래그, 단축키), 번역(목표 언어, Gemini 키와 모델), 일반(로그인할 때 열기, 화면 언어).
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Dranslate.Core;
using static Dranslate.Core.Strings;

namespace Dranslate;

public partial class SettingsWindow : Window
{
    private bool loading;
    private bool recording;
    private bool checking;

    public SettingsWindow()
    {
        InitializeComponent();
        Theme.Apply(this);
        SourceInitialized += (_, _) => Theme.Decorate(this);
        KeyBox.PasswordChanged += (_, _) => UpdateKeyButton();
        Load();
        // 목록을 아직 못 받았으면 창을 열 때 받아 온다
        Loaded += async (_, _) => { if (S.GeminiModels.Count == 0) await RefreshModels(); };
    }

    private static AppSettings S => App.Settings;

    private void Load()
    {
        loading = true;
        Title = T($"{AppName} 설정", $"{AppName} Settings");

        OpenHead.Text = T("여는 방법", "How to open");
        DragLabel.Text = T("글을 드래그하면", "When you select text");
        DragBox.Items.Clear();
        foreach (var m in DragModes.All) DragBox.Items.Add(new ComboBoxItem { Content = DragModes.Name(m), Tag = m });
        DragBox.SelectedIndex = Array.IndexOf(DragModes.All, S.DragMode);

        KeyOn.Content = T("단축키", "Shortcut");
        KeyOn.IsChecked = S.ShortcutOn;
        DefaultKeyButton.Content = T("기본값", "Default");
        ShowShortcut();

        RightClickLabel.Text = T("오른쪽 클릭 메뉴", "Right-click menu");
        RightClickNote.Text = T(
            "Windows에는 macOS의 '서비스'처럼 모든 앱이 함께 쓰는 오른쪽 클릭 메뉴가 없어서 지금은 지원하지 않아요. 드래그나 단축키를 써 주세요.",
            "Windows has no right-click menu shared by every app (like macOS Services), so this isn't supported yet. Use drag or the shortcut instead.");

        TranslateHead.Text = T("번역", "Translation");
        TargetLabel.Text = T("번역할 언어", "Translate into");
        TargetBox.Items.Clear();
        var system = Languages.SystemDefault(Native.PreferredUiLanguages());
        TargetBox.Items.Add(new ComboBoxItem { Content = T("Windows 언어 따라가기", "Same as Windows") + $" ({Languages.Name(system, Ui)})", Tag = "auto" });
        foreach (var c in Languages.Codes) TargetBox.Items.Add(new ComboBoxItem { Content = Languages.Name(c, Ui), Tag = c });
        TargetBox.SelectedIndex = S.Target == "auto" ? 0 : Array.IndexOf(Languages.Codes, S.Target) + 1;

        KeyLinkText.Text = T("Gemini 키 무료로 받기 (Google AI Studio) ↗", "Get a free Gemini key (Google AI Studio) ↗");
        ModelLabel.Text = T("모델", "Model");
        FillModels();
        PrivacyNote.Text = T(
            "Gemini를 쓰면 고른 글이 구글로 보내져요. 무료로 쓰는 동안에는 구글이 그 글을 서비스 개선에 쓸 수 있으니, 비밀이 담긴 글은 번역하지 마세요. 키는 이 PC의 Windows 자격 증명 관리자에만 저장돼요.",
            "With Gemini, the text you select is sent to Google. On the free tier Google may use it to improve its services, so don't translate private text. Your key is stored only in this PC's Windows Credential Manager.");
        WhyHead.Text = T("왜 Gemini만 연결하나요?", "Why only Gemini?");
        WhyNote.Text = T(
            "Windows에는 맥의 애플 번역처럼 무료로 쓸 수 있는 번역 기능이 들어 있지 않아요. ChatGPT나 Claude 같은 다른 AI는 매달 내는 구독(ChatGPT Plus 등)을 다른 앱에 연결할 수 없어요. 연결하려면 회사마다 'API 키'를 따로 만들고, 구독료와 별도로 쓴 만큼 돈을 내야 해요. Gemini는 구글 계정만 있으면 키를 무료로 만들 수 있고 무료 사용량이 있어서, 돈을 더 내지 않고 AI 번역을 쓸 수 있어요.",
            "Windows has no free built-in translation like Apple Translation on the Mac. Other AIs like ChatGPT and Claude can't be connected through your monthly subscription (such as ChatGPT Plus). Each one needs a separate \"API key\" that is billed per use, on top of the subscription. Gemini gives you a free key with just a Google account, plus a free quota, so you can use AI translation without paying extra.");
        ShowKeyStatus();

        GeneralHead.Text = T("일반", "General");
        LoginBox.Content = T("Windows에 로그인할 때 열기", "Open at sign-in");
        LoginBox.IsChecked = LoginItem.Enabled;
        UiLabel.Text = T("언어", "Language");
        UiBox.Items.Clear();
        foreach (var l in new[] { UiLang.Auto, UiLang.Ko, UiLang.En }) UiBox.Items.Add(new ComboBoxItem { Content = Name(l), Tag = l });
        UiBox.SelectedIndex = Strings.Choice switch { UiLang.Ko => 1, UiLang.En => 2, _ => 0 };

        var v = typeof(App).Assembly.GetName().Version;
        VersionText.Text = $"{AppName} {v?.ToString(3)}";
        loading = false;
    }

    private void FillModels()
    {
        ModelBox.Items.Clear();
        var auto = Gemini.Resolve(Gemini.Auto, S.GeminiModels);
        ModelBox.Items.Add(new ComboBoxItem { Content = T("자동: 가장 빠른 모델 (추천)", "Auto: fastest model (recommended)"), Tag = Gemini.Auto, ToolTip = auto });
        ModelBox.Items.Add(new ComboBoxItem { Content = T("늘 최신 Flash-Lite", "Always the newest Flash-Lite") + $" ({Gemini.DefaultModel})", Tag = Gemini.DefaultModel });
        foreach (var m in S.GeminiModels.Where(m => !m.Contains("latest")))
            ModelBox.Items.Add(new ComboBoxItem { Content = Gemini.IsPreview(m) ? m + T(" (시험판)", " (preview)") : m, Tag = m });
        if (!ModelBox.Items.Cast<ComboBoxItem>().Any(i => (string)i.Tag == S.GeminiModel))
            ModelBox.Items.Add(new ComboBoxItem { Content = S.GeminiModel, Tag = S.GeminiModel });
        ModelBox.SelectedItem = ModelBox.Items.Cast<ComboBoxItem>().First(i => (string)i.Tag == S.GeminiModel);
        RefreshButton.Content = T("목록 새로고침", "Refresh list");
        RefreshButton.IsEnabled = KeyStore.Has && !checking;
        ModelState.Text = S.GeminiModels.Count == 0
            ? T("모델 목록을 아직 받지 못했어요.", "The model list hasn't been loaded yet.")
            : T($"모델 {S.GeminiModels.Count}개 · 자동이면 {auto}", $"{S.GeminiModels.Count} models · Auto uses {auto}");
    }

    /// <summary>저장된 키로 모델 목록을 다시 받는다.</summary>
    private async Task RefreshModels()
    {
        if (checking || !KeyStore.Has) return;
        checking = true;
        RefreshButton.IsEnabled = false;
        ModelState.Text = T("모델 목록을 받는 중…", "Loading the model list…");
        string? problem = null;
        try { await GeminiClient.RefreshModelsAsync(); }
        catch (GeminiException ex) { problem = ex.Message; }
        finally { checking = false; }
        loading = true;
        FillModels();
        loading = false;
        UpdateKeyButton();
        if (problem != null) ModelState.Text = problem;
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshModels();

    private void ShowKeyStatus()
    {
        var has = KeyStore.Has;
        KeyStatus.Text = has ? T("✓ Gemini 키가 저장되어 있어요", "✓ A Gemini key is saved")
                             : T("Gemini 키를 넣어 주세요", "Add your Gemini key");
        KeyStatus.Foreground = (System.Windows.Media.Brush)Resources[has ? "Ok" : "Warn"];
        UpdateKeyButton();
    }

    private void UpdateKeyButton()
    {
        var empty = KeyBox.Password.Length == 0;
        SaveButton.Content = checking ? T("확인 중…", "Checking…")
            : empty && KeyStore.Has ? T("키 지우기", "Remove key") : T("저장", "Save");
        SaveButton.IsEnabled = !checking && (!empty || KeyStore.Has);
    }

    // MARK: 여는 방법

    private void Drag_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (loading || DragBox.SelectedItem is not ComboBoxItem { Tag: DragMode m }) return;
        S.DragMode = m;
        App.SaveSettings();
    }

    private void KeyOn_Changed(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        S.ShortcutOn = KeyOn.IsChecked == true;
        App.SaveSettings();
        App.Current.ApplyShortcut();
        ShowShortcut();
    }

    private void ShowShortcut()
    {
        KeyButton.Content = recording ? T("키를 누르세요…", "Press keys…") : S.Shortcut.Display;
        KeyButton.IsEnabled = S.ShortcutOn;
        DefaultKeyButton.Visibility = S.Shortcut == Shortcut.Standard ? Visibility.Collapsed : Visibility.Visible;
        DefaultKeyButton.IsEnabled = S.ShortcutOn;
        string warn = "";
        if (S.ShortcutOn && S.Shortcut.SystemUse is { } use)
            warn = T($"Windows의 '{use}' 단축키와 겹쳐요. 다른 키를 골라 주세요.", $"This is Windows' \"{use}\" shortcut. Pick another one.");
        else if (S.ShortcutOn && App.Current.ShortcutTaken)
            warn = T("다른 앱이 이 단축키를 쓰고 있어요. 다른 키를 골라 주세요.", "Another app uses this shortcut. Pick another one.");
        else if (recording)
            warn = T("Ctrl, Alt 가운데 하나와 함께 누르세요. 그만두려면 Esc.", "Hold Ctrl or Alt with a key. Esc to cancel.");
        KeyWarn.Text = warn;
        KeyWarn.Visibility = warn.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Key_Click(object sender, RoutedEventArgs e)
    {
        if (recording) StopRecording();
        else
        {
            recording = true;
            App.Current.PauseShortcut(true); // 지금 단축키를 눌러도 번역 창이 뜨지 않게
            ShowShortcut();
        }
    }

    private void Key_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!recording) return;
        e.Handled = true;
        var key = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, _ => e.Key };
        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        var mods = Keyboard.Modifiers;
        if (key == Key.Escape && mods == ModifierKeys.None) { StopRecording(); return; }
        if (Shortcut.IsModifierKey(vk)) return; // 아직 보조 키만 눌렀다
        uint m = 0;
        if (mods.HasFlag(ModifierKeys.Control)) m |= Shortcut.Control;
        if (mods.HasFlag(ModifierKeys.Alt)) m |= Shortcut.Alt;
        if (mods.HasFlag(ModifierKeys.Shift)) m |= Shortcut.Shift;
        if (mods.HasFlag(ModifierKeys.Windows)) m |= Shortcut.Win;
        var s = new Shortcut(vk, m);
        if (!s.IsUsable) { System.Media.SystemSounds.Beep.Play(); return; }
        S.Shortcut = s;
        App.SaveSettings();
        StopRecording();
    }

    private void Key_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (recording) StopRecording();
    }

    private void StopRecording()
    {
        recording = false;
        App.Current.PauseShortcut(false);
        App.Current.ApplyShortcut();
        ShowShortcut();
    }

    private void DefaultKey_Click(object sender, RoutedEventArgs e)
    {
        S.Shortcut = Shortcut.Standard;
        App.SaveSettings();
        App.Current.ApplyShortcut();
        ShowShortcut();
    }

    // MARK: 번역

    private void Target_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (loading || TargetBox.SelectedItem is not ComboBoxItem { Tag: string code }) return;
        S.Target = code;
        App.SaveSettings();
    }

    private void Model_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (loading || ModelBox.SelectedItem is not ComboBoxItem { Tag: string m }) return;
        S.GeminiModel = m;
        App.SaveSettings();
    }

    private void KeyBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SaveButton.IsEnabled) Save_Click(sender, e);
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var k = KeyBox.Password.Trim();
        if (k.Length == 0)
        {
            KeyStore.Set(null);
            KeyState.Text = T("키를 지웠어요.", "Key removed.");
            ShowKeyStatus();
            return;
        }
        checking = true;
        UpdateKeyButton();
        try
        {
            var list = await GeminiClient.CheckAsync(k);
            KeyStore.Set(k);
            S.GeminiModels = list;
            S.ModelsCheckedAt = DateTime.UtcNow;
            App.SaveSettings();
            loading = true;
            FillModels();
            loading = false;
            KeyBox.Clear();
            KeyState.Text = T("연결됐어요. 이제 Gemini로 번역해요.", "Connected. Translations now use Gemini.");
        }
        catch (GeminiException ex)
        {
            KeyState.Text = ex.Message;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            KeyState.Text = T("키를 Windows 자격 증명 관리자에 저장하지 못했어요.", "Couldn't save the key to Windows Credential Manager.");
        }
        finally
        {
            checking = false;
            ShowKeyStatus();
        }
    }

    private void KeyLink_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(Gemini.KeyPage) { UseShellExecute = true });

    // MARK: 일반

    private void Login_Changed(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        try { LoginItem.Enabled = LoginBox.IsChecked == true; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            loading = true;
            LoginBox.IsChecked = LoginItem.Enabled;
            loading = false;
        }
    }

    private void Ui_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (loading || UiBox.SelectedItem is not ComboBoxItem { Tag: UiLang l }) return;
        Strings.Choice = l;
        S.Language = Code(l);
        App.SaveSettings();
        App.Current.RefreshTexts();
        Load();
    }

    protected override void OnClosed(EventArgs e)
    {
        if (recording) StopRecording();
        base.OnClosed(e);
    }
}
