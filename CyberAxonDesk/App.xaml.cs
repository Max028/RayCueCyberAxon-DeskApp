using System.Diagnostics;
using System.IO;
using System.Windows;
using Forms = System.Windows.Forms;

namespace CyberAxonDesk;

/// <summary>
/// One instance per user. Lives in the notification area so the keys keep working with the window closed;
/// "--tray" (used when starting with Windows) starts without showing the window.
/// </summary>
public partial class App : Application
{
    const string InstanceName = "CyberAxonDesk.Instance";
    Mutex? _instance;
    EventWaitHandle? _showSignal, _quitSignal;
    Forms.NotifyIcon? _tray;
    GlobalHotkey? _hotkey;

    /// <summary>Changes the shortcut that opens the app; false when another program already uses that combination.</summary>
    public bool SetOpenShortcut(string shortcut) => _hotkey?.Set(shortcut) ?? false;
    MainWindow? _window;
    bool _trayHintShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // The palette before any window: the styles read it once. --theme=… overrides it (screenshots of each theme).
        var theme = e.Args.FirstOrDefault(a => a.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase))?[8..] ?? AppSettings.Load().Theme;
        Themes.Load(this, theme);
        // Rendering a screenshot or exporting a screensaver never opens the D3: it may run beside the app in use.
        if (e.Args.Any(a => a.StartsWith("--screenshot=", StringComparison.OrdinalIgnoreCase) || a.StartsWith("--export-saver=", StringComparison.OrdinalIgnoreCase)))
        {
            _window = new MainWindow();
            MainWindow = _window;
            _window.Show();
            return;
        }
        _instance = new Mutex(true, InstanceName + ".Mutex", out bool first);
        if (!first)
        {
            // Already running: bring that window forward instead.
            try { EventWaitHandle.OpenExisting(InstanceName + ".Show").Set(); } catch (WaitHandleCannotBeOpenedException) { }
            Shutdown();
            return;
        }
        Log.Info($"CyberAxon Desk {Version} started{(e.Args.Length > 0 ? " (" + string.Join(' ', e.Args.Where(a => !a.StartsWith("--device=", StringComparison.OrdinalIgnoreCase))) + ")" : "")} on {Environment.OSVersion.VersionString}; data {(AppSettings.DataFolder.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase) ? "next to the exe" : "in LocalAppData")}");
        CatchUnexpectedErrors();
        UpdateCheck.CleanDownloads(); // an installer downloaded for the update that just happened
        AppSettings.MigrateStartup();
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + ".Show");
        new Thread(() => { while (_showSignal.WaitOne()) Dispatcher.BeginInvoke(ShowWindow); }) { IsBackground = true }.Start();
        // Setup sets this to close a running copy before updating it, as tray → Exit would.
        _quitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + ".Quit");
        new Thread(() => { if (_quitSignal.WaitOne()) Dispatcher.BeginInvoke(() => { Log.Info("Closed by Setup"); Quit(); }); }) { IsBackground = true }.Start();

        _window = new MainWindow();
        MainWindow = _window;
        CreateTray();
        _hotkey = new GlobalHotkey(ShowWindow);
        var shortcut = AppSettings.Load().OpenShortcut;
        if (!_hotkey.Set(shortcut)) Log.Warn($"Shortcut {shortcut} to open the app is taken by another program");
        if (!e.Args.Contains("--tray", StringComparer.OrdinalIgnoreCase)) ShowWindow();
    }

    static string Version => typeof(App).Assembly.GetName().Version?.ToString(3) ?? "?";

    /// <summary>
    /// Errors nobody caught are written to the log. One on the window's thread is shown as a message and the app keeps
    /// running (the keys stay usable); one on a background thread still ends the app, as .NET requires, but is logged
    /// first. Exceptions of tasks nobody awaited are only logged.
    /// </summary>
    void CatchUnexpectedErrors()
    {
        DispatcherUnhandledException += (_, a) =>
        {
            Log.Error("Unexpected error in the window", a.Exception);
            a.Handled = true;
            try { MessageBox.Show(L.F(L.UnexpectedError, a.Exception.Message), "CyberAxon Desk", MessageBoxButton.OK, MessageBoxImage.Warning); }
            catch (InvalidOperationException) { }
        };
        AppDomain.CurrentDomain.UnhandledException += (_, a) => Log.Error("Unexpected error, the app stops", a.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, a) => { Log.Error("Unobserved task error", a.Exception); a.SetObserved(); };
    }

    void CreateTray()
    {
        using var iconStream = GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"))!.Stream;
        _tray = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(iconStream),
            Text = "CyberAxon Desk",
            Visible = true,
            ContextMenuStrip = new Forms.ContextMenuStrip(),
        };
        _tray.ContextMenuStrip.Items.Add(L.TrayOpen, null, (_, _) => ShowWindow());
        _tray.ContextMenuStrip.Items.Add(new Forms.ToolStripSeparator());
        _tray.ContextMenuStrip.Items.Add(L.TrayShowSaver, null, (_, _) => _window?.ShowScreen(Device.ScreenMode.Screensaver));
        _tray.ContextMenuStrip.Items.Add(L.TrayShowKeys, null, (_, _) => _window?.ShowScreen(Device.ScreenMode.Keys));
        _tray.ContextMenuStrip.Items.Add(L.TrayShowGif, null, (_, _) => _window?.ShowScreen(Device.ScreenMode.Gif));
        _tray.ContextMenuStrip.Items.Add(new Forms.ToolStripSeparator());
        _tray.ContextMenuStrip.Items.Add(L.SettingsTitle, null, (_, _) => _window?.Settings_Click(null, null));
        _tray.ContextMenuStrip.Items.Add(L.TrayOpenLogs, null, (_, _) => OpenLogFolder());
        _tray.ContextMenuStrip.Items.Add(L.TrayExit, null, (_, _) => Quit());
        _tray.MouseClick += (_, a) => { if (a.Button == Forms.MouseButtons.Left) ShowWindow(); };
    }

    void ShowWindow()
    {
        if (_window == null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    /// <summary>Tells the user once per session that closing the window keeps the app running.</summary>
    public void HintTray()
    {
        if (_trayHintShown || _tray == null) return;
        _trayHintShown = true;
        _tray.ShowBalloonTip(4000, "CyberAxon Desk", L.TrayHint, Forms.ToolTipIcon.None);
    }

    bool _updateAnnounced;

    /// <summary>A newer release is on GitHub: a notification-area balloon; clicking it opens Settings, where it installs.</summary>
    public void AnnounceUpdate(UpdateInfo update)
    {
        if (_tray == null) return;
        if (!_updateAnnounced) _tray.BalloonTipClicked += (_, _) => _window?.Settings_Click(null, null);
        _updateAnnounced = true;
        _tray.ShowBalloonTip(8000, "CyberAxon Desk", L.F(L.UpdateBalloon, update.Version.ToString(3)), Forms.ToolTipIcon.Info);
    }

    /// <summary>Opens the log folder in Explorer, for attaching the log to a bug report.</summary>
    public static void OpenLogFolder()
    {
        try
        {
            Directory.CreateDirectory(Log.Folder);
            Process.Start(new ProcessStartInfo(Log.Folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { Log.Error("Could not open the log folder", e); }
    }

    public void Quit()
    {
        Log.Info("Exit requested");
        if (_window != null) { _window.ExitRequested = true; _window.Close(); }
        Shutdown();
    }

    /// <summary>Starts a new copy (after a language change) and ends this one.</summary>
    public void Restart()
    {
        var exe = Environment.ProcessPath;
        Quit();
        _instance?.ReleaseMutex();
        _instance?.Dispose();
        _instance = null;
        if (exe != null && File.Exists(exe)) Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false })?.Dispose();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
        _hotkey?.Dispose();
        base.OnExit(e);
    }
}
