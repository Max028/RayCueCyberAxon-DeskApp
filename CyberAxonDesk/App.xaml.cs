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
    EventWaitHandle? _showSignal;
    Forms.NotifyIcon? _tray;
    MainWindow? _window;
    bool _trayHintShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = new Mutex(true, InstanceName + ".Mutex", out bool first);
        if (!first)
        {
            // Already running: bring that window forward instead.
            try { EventWaitHandle.OpenExisting(InstanceName + ".Show").Set(); } catch (WaitHandleCannotBeOpenedException) { }
            Shutdown();
            return;
        }
        AppSettings.MigrateStartup();
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + ".Show");
        new Thread(() => { while (_showSignal.WaitOne()) Dispatcher.BeginInvoke(ShowWindow); }) { IsBackground = true }.Start();

        _window = new MainWindow();
        MainWindow = _window;
        CreateTray();
        if (!e.Args.Contains("--tray", StringComparer.OrdinalIgnoreCase)) ShowWindow();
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

    public void Quit()
    {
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
        base.OnExit(e);
    }
}
