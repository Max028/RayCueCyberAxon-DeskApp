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
    bool _loading = true;

    public SettingsWindow(AppSettings settings, UpdateInfo? knownUpdate)
    {
        InitializeComponent();
        _settings = settings;
        _languageAtOpen = settings.Language;
        (settings.Language switch { "it" => LangIt, "en" => LangEn, _ => LangSystem }).IsChecked = true;
        AutoStart.IsChecked = AppSettings.StartsWithWindows;
        CloseToTray.IsChecked = settings.CloseToTray;
        DarkWhenLocked.IsChecked = settings.DarkWhenLocked;
        CheckUpdates.IsChecked = settings.CheckForUpdates;
        ShowOpenShortcut();
        AboutVersion.Text = L.F(L.VersionLine, UpdateCheck.Current.ToString(3));
        ShowUpdate(knownUpdate);
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); Toast.Visibility = Visibility.Collapsed; };
        Loaded += (_, _) => UppercaseSections(this);
        _loading = false;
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

    void Language_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.Language = LangIt.IsChecked == true ? "it" : LangEn.IsChecked == true ? "en" : "";
        _settings.Save();
        RestartRow.Visibility = _settings.Language == _languageAtOpen ? Visibility.Collapsed : Visibility.Visible;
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
