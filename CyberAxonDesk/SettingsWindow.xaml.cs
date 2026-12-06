using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Threading;
using CyberAxonDesk.Keys;
using Microsoft.Win32;

namespace CyberAxonDesk;

/// <summary>App settings that are not about the D3: language, start and close, updates, data and log, about.</summary>
public partial class SettingsWindow : Window
{
    readonly AppSettings _settings;
    readonly string _languageAtOpen;
    readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    UpdateInfo? _update;

    public SettingsWindow(AppSettings settings, UpdateInfo? knownUpdate)
    {
        InitializeComponent();
        if (L.RightToLeft) FlowDirection = FlowDirection.RightToLeft;
        Themes.AttachGlass(this);
        _settings = settings;
        _languageAtOpen = settings.Language;
        ThemeText.Text = ThemeLabel(Themes.Current);
        LanguageText.Text = LanguageLabel(settings.Language);
        AutoStart.IsChecked = AppSettings.StartsWithWindows;
        CloseToTray.IsChecked = settings.CloseToTray;
        DarkWhenLocked.IsChecked = settings.DarkWhenLocked;
        DarkIdleButton.Content = DarkIdleLabel(settings.DarkAfterMinutes);
        LongPressButton.Content = L.F(L.Seconds, settings.LongPressMs / 1000.0);
        NightDimming.IsChecked = settings.NightDimming;
        NightFrom.Text = settings.NightFrom;
        NightTo.Text = settings.NightTo;
        NightLevelButton.Content = $"{settings.NightBrightness} %";
        NightRow.IsEnabled = settings.NightDimming;
        CheckUpdates.IsChecked = settings.CheckForUpdates;
        ShowOpenShortcut();
        AboutVersion.Text = L.F(L.VersionLine, UpdateCheck.Current.ToString(3));
        ShowUpdate(knownUpdate);
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); Toast.Visibility = Visibility.Collapsed; };
        Loaded += (_, _) => UppercaseSections(this);
    }

    /// <summary>Section titles in capitals, as in the main window (its strings are written in capitals; these are shared).</summary>
    void UppercaseSections(DependencyObject parent)
    {
        var section = (Style)FindResource("Section");
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is System.Windows.Controls.TextBlock t && t.Style == section) t.Text = t.Text.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
            UppercaseSections(child);
        }
    }

    void ShowToast(string message)
    {
        ToastText.Text = message;
        Toast.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // ---- language ----------------------------------------------------------------------------------

    static string LanguageLabel(string code) => code.Length == 0 ? L.SystemLanguage : L.NativeName(code);

    /// <summary>System language, then every language in its own name; the change applies after a restart.</summary>
    void Language_Click(object sender, RoutedEventArgs e)
    {
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = LanguageButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, MinWidth = LanguageButton.ActualWidth };
        foreach (var code in AppSettings.Languages.Prepend(""))
        {
            var item = new System.Windows.Controls.MenuItem { Header = LanguageLabel(code), IsChecked = code == _settings.Language };
            item.Click += (_, _) => SetLanguage(code);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    void SetLanguage(string code)
    {
        _settings.Language = code;
        _settings.Save();
        LanguageText.Text = LanguageLabel(code);
        ShowRestart();
    }

    /// <summary>Language and theme apply at the next start: the restart button shows while either differs from now.</summary>
    void ShowRestart() =>
        RestartRow.Visibility = _settings.Language == _languageAtOpen && Themes.Effective(_settings.Theme) == Themes.Current ? Visibility.Collapsed : Visibility.Visible;

    static string ThemeLabel(string theme) => theme switch
    {
        "light" => L.ThemeLight, "glassdark" => L.ThemeGlassDark, "glasslight" => L.ThemeGlassLight, _ => L.ThemeDark,
    };

    void Theme_Click(object sender, RoutedEventArgs e)
    {
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = ThemeButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, MinWidth = ThemeButton.ActualWidth };
        foreach (var theme in Themes.Names)
        {
            bool unavailable = Themes.IsGlass(theme) && !Themes.GlassSupported;
            var item = new System.Windows.Controls.MenuItem { Header = ThemeLabel(theme) + (unavailable ? " · " + L.NeedsWindows11 : ""), IsChecked = theme == _settings.Theme, IsEnabled = !unavailable };
            item.Click += (_, _) =>
            {
                _settings.Theme = theme;
                _settings.Save();
                ThemeText.Text = ThemeLabel(theme);
                ShowRestart();
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    void Restart_Click(object sender, RoutedEventArgs e)
    {
        Close();
        ((App)Application.Current).Restart();
    }

    // ---- start and close ---------------------------------------------------------------------------

    void AutoStart_Click(object sender, RoutedEventArgs e)
    {
        try { AppSettings.StartsWithWindows = AutoStart.IsChecked == true; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or System.Runtime.InteropServices.COMException)
        {
            Log.Error("Start with Windows could not be changed", ex);
            ShowToast(ex.Message);
        }
        AutoStart.IsChecked = AppSettings.StartsWithWindows;
    }

    static string DarkIdleLabel(int minutes) => minutes <= 0 ? L.Never : L.F(L.AfterMinutes, minutes);

    void DarkIdle_Click(object sender, RoutedEventArgs e)
    {
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = DarkIdleButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, MinWidth = DarkIdleButton.ActualWidth };
        foreach (int minutes in AppSettings.DarkAfterChoices)
        {
            var item = new System.Windows.Controls.MenuItem { Header = DarkIdleLabel(minutes), IsChecked = minutes == _settings.DarkAfterMinutes };
            item.Click += (_, _) =>
            {
                _settings.DarkAfterMinutes = minutes;
                _settings.Save();
                DarkIdleButton.Content = DarkIdleLabel(minutes);
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    void NightDimming_Click(object sender, RoutedEventArgs e)
    {
        _settings.NightDimming = NightDimming.IsChecked == true;
        _settings.Save();
        NightRow.IsEnabled = _settings.NightDimming;
    }

    /// <summary>A time is kept only when it reads as HH:mm; otherwise the box goes back to the saved one.</summary>
    void NightTime_LostFocus(object sender, RoutedEventArgs e)
    {
        var box = (System.Windows.Controls.TextBox)sender;
        if (AppSettings.ParseTime(box.Text) is not { } t)
        {
            ShowToast(L.ErrTime);
            box.Text = box == NightFrom ? _settings.NightFrom : _settings.NightTo;
            return;
        }
        var text = t.ToString(@"hh\:mm", System.Globalization.CultureInfo.InvariantCulture);
        box.Text = text;
        if (box == NightFrom) _settings.NightFrom = text; else _settings.NightTo = text;
        _settings.Save();
    }

    static readonly int[] NightLevels = [5, 10, 15, 20, 30, 40, 50];

    void NightLevel_Click(object sender, RoutedEventArgs e)
    {
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = NightLevelButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, MinWidth = NightLevelButton.ActualWidth };
        foreach (int level in NightLevels)
        {
            var item = new System.Windows.Controls.MenuItem { Header = $"{level} %", IsChecked = level == _settings.NightBrightness };
            item.Click += (_, _) => { _settings.NightBrightness = level; _settings.Save(); NightLevelButton.Content = $"{level} %"; };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    /// <summary>Only the offered times can be chosen (TouchTracker.LongPressChoices); the window applies it when Settings closes.</summary>
    void LongPress_Click(object sender, RoutedEventArgs e)
    {
        var menu = new System.Windows.Controls.ContextMenu { PlacementTarget = LongPressButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, MinWidth = LongPressButton.ActualWidth };
        foreach (int ms in Device.TouchTracker.LongPressChoices)
        {
            var item = new System.Windows.Controls.MenuItem { Header = L.F(L.Seconds, ms / 1000.0), IsChecked = ms == _settings.LongPressMs };
            item.Click += (_, _) =>
            {
                _settings.LongPressMs = ms;
                _settings.Save();
                LongPressButton.Content = L.F(L.Seconds, ms / 1000.0);
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    void DarkWhenLocked_Click(object sender, RoutedEventArgs e)
    {
        _settings.DarkWhenLocked = DarkWhenLocked.IsChecked == true;
        _settings.Save();
    }

    void ShowOpenShortcut() => OpenShortcut.Text = _settings.OpenShortcut.Length > 0 ? _settings.OpenShortcut : L.OpenShortcutNone;

    /// <summary>Records the combination pressed in the box, as the key editor does; Delete or Backspace removes it.</summary>
    void OpenShortcut_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        if (key is System.Windows.Input.Key.Tab or System.Windows.Input.Key.Escape) return;
        e.Handled = true;
        var mods = System.Windows.Input.Keyboard.Modifiers;
        if (mods == System.Windows.Input.ModifierKeys.None && key is System.Windows.Input.Key.Delete or System.Windows.Input.Key.Back) { SaveOpenShortcut(""); return; }
        var text = NativeInput.Describe(mods, key);
        OpenShortcut.Text = text;
        if (GlobalHotkey.TryParse(text, out _, out _)) SaveOpenShortcut(text);
    }

    void OpenShortcut_LostFocus(object sender, RoutedEventArgs e) => ShowOpenShortcut(); // a half-pressed combination is dropped

    void SaveOpenShortcut(string text)
    {
        var app = (App)Application.Current;
        if (!app.SetOpenShortcut(text))
        {
            app.SetOpenShortcut(_settings.OpenShortcut); // keep the one that worked
            ShowToast(L.F(L.OpenShortcutTaken, text));
            ShowOpenShortcut();
            return;
        }
        _settings.OpenShortcut = text;
        _settings.Save();
        ShowOpenShortcut();
        if (text.Length > 0) ShowToast(L.F(L.OpenShortcutSet, text));
    }

    void CloseToTray_Click(object sender, RoutedEventArgs e)
    {
        _settings.CloseToTray = CloseToTray.IsChecked == true;
        _settings.Save();
    }

    // ---- updates -----------------------------------------------------------------------------------

    void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        _settings.CheckForUpdates = CheckUpdates.IsChecked == true;
        _settings.Save();
    }

    async void CheckNow_Click(object sender, RoutedEventArgs e)
    {
        CheckNowButton.IsEnabled = false;
        UpdateStatus.Text = L.Checking;
        try
        {
            var found = await UpdateCheck.FindNewer();
            _settings.LastUpdateCheck = DateTime.Now;
            _settings.Save();
            Log.Info(found == null ? "Update check: up to date" : $"Update check: {found.Tag} available");
            ShowUpdate(found);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException)
        {
            Log.Warn("Update check failed: " + ex.Message);
            UpdateStatus.Text = L.UpdateCheckFailed;
        }
        finally { CheckNowButton.IsEnabled = true; }
    }

    void ShowUpdate(UpdateInfo? found)
    {
        _update = found;
        OpenReleaseButton.Visibility = found == null ? Visibility.Collapsed : Visibility.Visible;
        // Without a verifiable installer on the release, the page is the way: the button opens it instead.
        InstallButton.Visibility = found == null ? Visibility.Collapsed : Visibility.Visible;
        InstallButton.Content = found?.CanInstall == true ? L.F(L.DownloadAndInstall, found.InstallerSize / 1048576.0) : L.OpenDownloadPage;
        UpdateStatus.Text = found != null ? L.F(found.CanInstall ? L.UpdateAvailable : L.UpdateAvailablePageOnly, found.Version.ToString(3))
            : _settings.LastUpdateCheck is { } when ? L.F(L.UpToDate, UpdateCheck.Current.ToString(3), when.ToString("g"))
            : "";
    }

    void OpenRelease_Click(object sender, RoutedEventArgs e) => Open(_update?.PageUrl ?? UpdateCheck.Repository + "/releases");

    async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_update is not { } update) return;
        if (!update.CanInstall) { Open(update.PageUrl); return; }
        InstallButton.IsEnabled = CheckNowButton.IsEnabled = false;
        DownloadProgress.Visibility = Visibility.Visible;
        DownloadProgress.Value = 0;
        UpdateStatus.Text = L.F(L.Downloading, update.Version.ToString(3));
        try
        {
            Log.Info($"Downloading {update.Tag} ({update.InstallerSize} bytes)");
            var path = await UpdateCheck.DownloadInstaller(update, new Progress<double>(p => DownloadProgress.Value = p));
            Log.Info($"{update.Tag} downloaded and verified (SHA-256); running the installer");
            UpdateStatus.Text = L.Installing;
            UpdateCheck.RunInstaller(path);
            // Setup waits for this app to be gone, installs, and starts the new version when it is done.
            Close();
            ((App)Application.Current).Quit();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidDataException
                                       or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Error($"Update to {update.Tag} failed", ex);
            UpdateStatus.Text = L.F(L.UpdateFailed, ex.Message);
            DownloadProgress.Visibility = Visibility.Collapsed;
            InstallButton.IsEnabled = CheckNowButton.IsEnabled = true;
        }
    }

    // ---- data and log ------------------------------------------------------------------------------

    void OpenData_Click(object sender, RoutedEventArgs e) => Open(AppSettings.DataFolder);
    void OpenLogs_Click(object sender, RoutedEventArgs e) => App.OpenLogFolder();

    void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = L.BackupFilter, FileName = $"CyberAxon-keys-{DateTime.Now:yyyy-MM-dd}.zip" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            ProfileBackup.Export(AppSettings.DataFolder, dlg.FileName);
            Log.Info("Keys exported");
            ShowToast(L.KeysExported);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Keys export failed", ex);
            ShowToast(L.F(L.ErrBackup, ex.Message));
        }
    }

    void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = L.BackupFilter };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            int pages = ProfileBackup.Validate(dlg.FileName);
            if (MessageBox.Show(this, L.F(L.ImportConfirm, pages), L.ImportKeys, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            ProfileBackup.Import(dlg.FileName, AppSettings.DataFolder);
            Log.Info($"Keys imported ({pages} pages); restarting");
            Close();
            ((App)Application.Current).Restart(); // the window holds the profile in memory: reload it
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Log.Error("Keys import failed", ex);
            ShowToast(L.F(L.ErrBackup, ex.Message));
        }
    }

    /// <summary>Settings back to their defaults (keys, pictures and the Startup shortcut are not settings); then a restart.</summary>
    void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, L.ResetConfirm, L.ResetSettings, MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
        try { new AppSettings { LastSeenVersion = _settings.LastSeenVersion }.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { ShowToast(L.F(L.ErrSave, ex.Message)); return; }
        Log.Info("Settings reset to defaults; restarting");
        Close();
        ((App)Application.Current).Restart();
    }

    // ---- about ---------------------------------------------------------------------------------------

    void OpenRepo_Click(object sender, RoutedEventArgs e) => Open(UpdateCheck.Repository);
    void Report_Click(object sender, RoutedEventArgs e) => Open(UpdateCheck.Repository + "/issues/new/choose");
    void Releases_Click(object sender, RoutedEventArgs e) => Open(UpdateCheck.Repository + "/releases");

    void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { ShowToast(ex.Message); }
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}
