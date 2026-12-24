using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace UnicodeSymbolPicker;

public partial class MainWindow
{
    private const int FirstHotKeyId = 1;
    private const int SecondHotKeyId = 2;

    private readonly PickerSettings settings = new();
    private readonly StartupRegistration startup = new();
    private TrayIcon? trayIcon;
    private bool exiting;
    private bool recordingShortcut;
    private int registeredHotKeyId;

    private void OpenConfigurationDirectory(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ConfigurationDirectory.Path);
            Process.Start(new ProcessStartInfo(ConfigurationDirectory.Path) { UseShellExecute = true });
            ConfigurationStatus.Text = ConfigurationDirectory.Path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            ConfigurationStatus.Text = "无法打开配置目录。";
        }
    }

    private void ResetOrdinarySorting(object sender, RoutedEventArgs e)
    {
        if (!symbolLayout.ResetOrdinaryOrders())
        {
            ConfigurationStatus.Text = "无法重置排序。";
            return;
        }
        RefreshResults();
        ShowRecent();
        ConfigurationStatus.Text = "已重置普通区域排序，收藏栏排序已保留。";
    }

    internal void Open(bool fromStartup)
    {
        if (exiting)
            return;

        if (settings.ShouldStartInTray(fromStartup))
        {
            new WindowInteropHelper(this).EnsureHandle();
            ShowInTray();
            return;
        }
        ShowPanel(forceTopmost: false);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || exiting || !settings.CloseToTray)
            return;

        e.Cancel = true;
        ShowInTray();
    }

    protected override void OnClosed(EventArgs e)
    {
        exiting = true;
        ReplaceShortcutRegistration(0);
        trayIcon?.Dispose();
        base.OnClosed(e);
    }

    private void ShowInTray()
    {
        trayIcon ??= new TrayIcon(() => ShowPanel(forceTopmost: false), ExitFromTray);
        trayIcon.Visible = true;
        Hide();
    }

    private void ExitFromTray()
    {
        exiting = true;
        Close();
    }

    private async void MinimizePanel(object sender, RoutedEventArgs e)
    {
        if (NativeMethods.ForegroundWindow() == handle)
            await ReturnFocus();
        NativeMethods.MinimizeWindow(handle);
    }

    private void ShowPanel(bool forceTopmost)
    {
        if (!IsVisible)
            Show();
        if (WindowState == WindowState.Minimized)
            NativeMethods.RestoreWindow(handle);
        if (forceTopmost)
            SetPinned(true);
        SetSettingsVisible(false);
        NativeMethods.RaiseWindow(handle, Topmost);
        if (trayIcon is not null)
            trayIcon.Visible = false;
    }

    private async void OnRevealHotKey()
    {
        if (recordingShortcut)
        {
            FinishShortcutRecording("快捷键保持为 " + settings.Shortcut.DisplayName);
            await ReturnFocus();
            return;
        }
        ShowPanel(forceTopmost: true);
    }

    private async void ToggleSettings(object sender, RoutedEventArgs e)
    {
        SetSettingsVisible(SettingsPage.Visibility != Visibility.Visible);
        if (NativeMethods.ForegroundWindow() == handle)
            await ReturnFocus();
    }

    private void SetSettingsVisible(bool visible)
    {
        if (recordingShortcut)
            FinishShortcutRecording("");
        PickerPage.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
        SettingsPage.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        SettingsButton.Content = visible ? "返回" : "设置";
        if (visible)
            RefreshStartupOption();
    }

    private void RefreshStartupOption()
    {
        bool readable = startup.TryRead(out bool enabled);
        StartupOption.IsChecked = enabled;
        StartupOption.IsEnabled = readable;
        StartupStatus.Text = readable ? "当前 Windows 账户登录后运行。" : "无法读取 Windows 自启动设置。";
        RefreshStartupPresentation();
    }

    private void RefreshStartupPresentation()
    {
        StartupPresentation.Visibility = settings.CloseToTray ? Visibility.Visible : Visibility.Collapsed;
        StartupWindowOption.IsChecked = !settings.StartInTray;
        StartupTrayOption.IsChecked = settings.StartInTray;
    }

    private void StartupChanged(object sender, RoutedEventArgs e)
    {
        if (startup.TrySet(StartupOption.IsChecked == true))
        {
            RefreshStartupOption();
            return;
        }
        RefreshStartupOption();
        StartupStatus.Text = "无法保存 Windows 自启动设置。";
    }

    private void CloseToTrayChanged(object sender, RoutedEventArgs e)
    {
        if (settings.SaveCloseToTray(CloseToTrayOption.IsChecked == true))
        {
            TraySettingsStatus.Text = "";
            RefreshStartupPresentation();
            return;
        }
        CloseToTrayOption.IsChecked = settings.CloseToTray;
        TraySettingsStatus.Text = "无法保存托盘设置。";
    }

    private void StartupPresentationChanged(object sender, RoutedEventArgs e)
    {
        bool startInTray = StartupTrayOption.IsChecked == true;
        if (startInTray && !startup.TryEnsureLaunchArgument())
        {
            RefreshStartupPresentation();
            StartupStatus.Text = "无法更新 Windows 自启动项，已保留原启动方式。";
            return;
        }

        bool saved = settings.SaveStartInTray(startInTray);
        RefreshStartupOption();
        if (!saved)
            StartupStatus.Text = "无法保存启动方式。";
    }

    private async void ShortcutEnabledChanged(object sender, RoutedEventArgs e)
    {
        bool wasRecording = recordingShortcut;
        if (wasRecording)
            FinishShortcutRecording("");

        bool enabled = ShortcutEnabledOption.IsChecked == true;
        if (!TrySetShortcutEnabled(enabled))
            ShortcutEnabledOption.IsChecked = settings.ShortcutEnabled;

        if (wasRecording && NativeMethods.ForegroundWindow() == handle)
            await ReturnFocus();
    }

    private bool TrySetShortcutEnabled(bool enabled)
    {
        int newId = enabled ? RegisterShortcut(settings.Shortcut) : 0;
        if (enabled && newId == 0)
        {
            ShortcutStatus.Text = $"{settings.Shortcut.DisplayName} 无法注册，请试试其他组合。";
            return false;
        }
        if (!settings.SaveShortcutEnabled(enabled))
        {
            if (newId != 0)
                NativeMethods.UnregisterHotKey(handle, newId);
            ShortcutStatus.Text = "无法保存快捷键开关。";
            return false;
        }
        ReplaceShortcutRegistration(newId);
        UpdateShortcutDisplay();
        return true;
    }

    private async void ToggleShortcutRecording(object sender, RoutedEventArgs e)
    {
        if (recordingShortcut)
        {
            FinishShortcutRecording("");
            await ReturnFocus();
            return;
        }
        if (!ActivateForInput())
        {
            ShortcutStatus.Text = "无法取得键盘焦点，请重试。";
            return;
        }
        recordingShortcut = true;
        ShortcutRecorder.Focusable = true;
        ShortcutRecorder.Text = "按下新组合";
        RecordShortcutButton.Content = "取消";
        ShortcutStatus.Text = "按下含修饰键的组合，或单独按功能键。按 Esc 取消。";
        ShortcutRecorder.Focus();
    }

    private async void CaptureShortcut(object sender, KeyEventArgs e)
    {
        if (!recordingShortcut)
            return;
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (RevealShortcut.IsModifier(key) || e.IsRepeat)
            return;
        if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            FinishShortcutRecording("");
            await ReturnFocus();
            return;
        }

        var candidate = new RevealShortcut(Keyboard.Modifiers, key);
        if (!candidate.IsValid)
        {
            ShortcutStatus.Text = "请使用带 Ctrl、Alt、Shift 或 Win 的组合，或单独按功能键（F12 除外）。";
            return;
        }

        if (!SaveShortcut(candidate))
            return;
        FinishShortcutRecording(settings.ShortcutEnabled
            ? $"已保存 {candidate.DisplayName}"
            : $"已保存 {candidate.DisplayName}。开启全局快捷键后生效。");
        await ReturnFocus();
    }

    private bool SaveShortcut(RevealShortcut candidate)
    {
        if (candidate == settings.Shortcut && registeredHotKeyId != 0)
            return true;

        int newId = settings.ShortcutEnabled ? RegisterShortcut(candidate) : 0;
        if (settings.ShortcutEnabled && newId == 0)
        {
            ShortcutStatus.Text = $"{candidate.DisplayName} 无法注册，请试试其他组合。";
            return false;
        }
        if (!settings.SaveShortcut(candidate))
        {
            if (newId != 0)
                NativeMethods.UnregisterHotKey(handle, newId);
            ShortcutStatus.Text = "无法保存快捷键。";
            return false;
        }
        ReplaceShortcutRegistration(newId);
        return true;
    }

    private int RegisterShortcut(RevealShortcut shortcut)
    {
        int id = registeredHotKeyId == FirstHotKeyId ? SecondHotKeyId : FirstHotKeyId;
        return NativeMethods.RegisterRevealHotKey(handle, id, shortcut) ? id : 0;
    }

    private void ReplaceShortcutRegistration(int newId)
    {
        if (registeredHotKeyId != 0)
            NativeMethods.UnregisterHotKey(handle, registeredHotKeyId);
        registeredHotKeyId = newId;
    }

    private void FinishShortcutRecording(string status)
    {
        recordingShortcut = false;
        ShortcutRecorder.Focusable = false;
        RecordShortcutButton.Content = "更改";
        UpdateShortcutDisplay();
        if (status.Length != 0)
            ShortcutStatus.Text = status;
    }

    private void UpdateShortcutDisplay()
    {
        ShortcutRecorder.Text = settings.Shortcut.DisplayName;
        ShortcutStatus.Text = !settings.ShortcutEnabled ? "全局快捷键已关闭，已保留当前组合。"
            : registeredHotKeyId == 0
            ? "快捷键未注册，可以录制其他组合。"
            : "面板最小化或收进托盘时，也可以用快捷键呼出并置顶。";
    }
}
