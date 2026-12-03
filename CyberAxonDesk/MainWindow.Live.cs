using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CyberAxonDesk.Device;
using CyberAxonDesk.Keys;
using Microsoft.Win32;

namespace CyberAxonDesk;

/// <summary>
/// Things that change on their own: live keys (clock, timers, page number, OBS state), the page history for "Back",
/// the page that follows the program in front, and the D3 screen going dark while the PC is locked.
/// </summary>
public partial class MainWindow
{
    readonly KeyFace?[] _lastFace = new KeyFace?[D3Protocol.KeyCount];
    readonly bool[] _liveSending = new bool[D3Protocol.KeyCount];
    readonly DispatcherTimer _liveTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer _obsTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly DispatcherTimer _foregroundTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Stack<int> _pageHistory = new();
    bool _obsPolling;

    LiveKeys Live => _runner.Live;

    void StartLiveFeatures()
    {
        _liveTimer.Tick += (_, _) => LiveTick();
        _liveTimer.Start();
        _obsTimer.Tick += async (_, _) => await PollObs();
        _obsTimer.Start();
        _foregroundTimer.Tick += (_, _) => FollowForegroundProgram();
        _foregroundTimer.Start();
        _repeatTimer.Tick += (_, _) => RepeatTick();
        _holdGuard.Tick += (_, _) => { if (DateTime.UtcNow - _heldSince > HoldLimit) ReleaseHeld(); };
        _device.KeyPressStarted += i => Dispatcher.BeginInvoke(() => OnPressStarted(i));
        _device.KeyPressEnded += () => Dispatcher.BeginInvoke(() => { StopRepeating(); ReleaseHeld(); });
        _device.StateChanged += () => Dispatcher.BeginInvoke(() => { if (_device.State != LinkState.Connected) { StopRepeating(); ReleaseHeld(); } });
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    void StopLiveFeatures()
    {
        ReleaseHeld();
        _repeatTimer.Stop();
        _liveTimer.Stop();
        _obsTimer.Stop();
        _foregroundTimer.Stop();
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }

    KeyFace? FaceOf(KeyConfig? key) =>
        key != null && LiveKeys.IsLive(key) ? Live.Face(key, DateTime.Now, _page, _profile.Pages.Count) : null;

    // ---- live keys -----------------------------------------------------------------------------------

    public void LiveChanged() => LiveTick();

    /// <summary>Redraws the live keys whose face changed and sends only those to the D3.</summary>
    void LiveTick()
    {
        for (int i = 0; i < D3Protocol.KeyCount; i++)
        {
            var key = CurrentPage.Keys[i];
            if (key == null || !LiveKeys.IsLive(key)) continue;
            if (FaceOf(key) == _lastFace[i]) continue;
            RenderKey(i);
            SendKeyToDevice(i);
        }
        foreach (var timer in Live.TakeFinished())
        {
            Log.Info("Timer finished");
            SystemSounds.Exclamation.Play();
            ShowToast(L.F(L.TimerDone, LiveKeys.TimerMinutes(timer)));
        }
    }

    async void SendKeyToDevice(int i)
    {
        if (_liveSending[i] || _device.State != LinkState.Connected || _device.Mode != ScreenMode.Keys) return;
        _liveSending[i] = true;
        try { await Try(_device.ShowKey(i, _keyJpegs[i])); }
        finally { _liveSending[i] = false; }
    }

    /// <summary>While a record or stream key is on the page, asks OBS every 3 s whether it records or streams.</summary>
    async Task PollObs()
    {
        if (_obsPolling || !CurrentPage.Keys.Any(k => k != null && LiveKeys.NeedsObs(k))) return;
        _obsPolling = true;
        try
        {
            var (address, port, password) = ObsConnection;
            var rec = await ObsClient.Request(address, port, password, "GetRecordStatus");
            var stream = await ObsClient.Request(address, port, password, "GetStreamStatus");
            Live.ObsRecording = (bool?)rec?["outputActive"] == true ? TimeSpan.FromMilliseconds((double?)rec?["outputDuration"] ?? 0) : null;
            Live.ObsRecordPaused = (bool?)rec?["outputPaused"] == true;
            Live.ObsStreaming = (bool?)stream?["outputActive"] == true ? TimeSpan.FromMilliseconds((double?)stream?["outputDuration"] ?? 0) : null;
        }
        catch (Exception e) when (e is ObsException or OperationCanceledException or System.Net.WebSockets.WebSocketException
                                       or System.Security.Cryptography.CryptographicException or InvalidOperationException or FormatException)
        {
            Live.ObsRecording = Live.ObsStreaming = null; // OBS closed: the keys show their normal icon
        }
        finally { _obsPolling = false; }
        LiveTick();
    }

    // ---- hold to repeat (volume keys) --------------------------------------------------------------------

    static readonly TimeSpan RepeatDelay = TimeSpan.FromMilliseconds(400), RepeatEvery = TimeSpan.FromMilliseconds(110);
    static readonly TimeSpan RepeatLimit = TimeSpan.FromSeconds(15); // if the "finger up" were ever lost
    readonly DispatcherTimer _repeatTimer = new();
    int? _repeatKey;
    bool _repeated;
    DateTime _repeatSince;

    /// <summary>
    /// A finger rests on a key whose hold action repeats (its long-press action, else its own action: volume up/down):
    /// after RepeatDelay it runs every RepeatEvery until the finger lifts or moves. The D3 reports the touch at once
    /// (01) and nothing more until release (00), so the app times it (measured 2026-12-02: 01 at touch, 00 at release).
    /// A long-press action that does not repeat still runs once, on release.
    /// </summary>
    void OnPressStarted(int index)
    {
        StopRepeating();
        ReleaseHeld();
        if (CurrentPage.Keys[index] is { } held && ActionRunner.PressWhileHeld(held) is { } release)
        {
            _releaseHeld = release; // push-to-talk: down now, up when the finger lifts or moves
            _heldSince = DateTime.UtcNow;
            _holdGuard.Start();
            return;
        }
        _repeated = false;
        _repeatKey = null;
        var key = CurrentPage.Keys[index];
        if (key == null || ActionCatalog.RepeatWhileHeld(key) == null) return;
        _repeatKey = index;
        _repeatSince = DateTime.UtcNow;
        _repeatTimer.Interval = RepeatDelay;
        _repeatTimer.Start();
    }

    void RepeatTick()
    {
        if (_repeatKey is not int i || CurrentPage.Keys[i] is not { } key || DateTime.UtcNow - _repeatSince > RepeatLimit) { StopRepeating(); return; }
        _repeatTimer.Interval = RepeatEvery;
        _repeated = true;
        _deviceCells[i].Background = (Brush)FindResource("Neon");
        _ = _runner.Run(ActionCatalog.RepeatWhileHeld(key) ?? key);
    }

    void StopRepeating()
    {
        _repeatTimer.Stop();
        if (_repeatKey is int i) _deviceCells[i].Background = _selected == i ? (Brush)FindResource("NeonSoft") : Brushes.Transparent;
    }

    Action? _releaseHeld;
    DateTime _heldSince;
    readonly DispatcherTimer _holdGuard = new() { Interval = TimeSpan.FromSeconds(1) };

    /// <summary>A talk can be long: only after this is the finger-up taken as lost.</summary>
    static readonly TimeSpan HoldLimit = TimeSpan.FromMinutes(10);
    /// <summary>Lets go of a push-to-talk shortcut, if one is held.</summary>
    void ReleaseHeld()
    {
        _holdGuard.Stop();
        var release = _releaseHeld;
        _releaseHeld = null;
        release?.Invoke();
    }

    /// <summary>The tap that ends a repeat must not run the action once more.</summary>
    bool EndOfRepeat(int index)
    {
        bool was = _repeated && _repeatKey == index;
        _repeated = false;
        _repeatKey = null;
        return was;
    }

    // ---- pages: history for Back, and the page that follows the program in front ----------------------

    /// <summary>Called before every page change made by an action, so "Back" can return.</summary>
    void RememberPage(int from)
    {
        if (_pageHistory.TryPeek(out int top) && top == from) return;
        _pageHistory.Push(from);
        while (_pageHistory.Count > 20) _pageHistory.TryPop(out _); // a short memory is enough
    }

    public void GoBack()
    {
        while (_pageHistory.TryPop(out int p))
            if (p != _page && p < _profile.Pages.Count) { _page = p; _autoFrom = null; RenderPage(); return; }
    }

    int? _autoFrom;           // the page shown before a program's page took over, to return to
    string? _foregroundExe;

    /// <summary>
    /// A page linked to a program (KeyPage.App) comes up while that program is in front, and the page that was showing
    /// comes back when it is not. Changing page by hand meanwhile keeps the new page.
    /// </summary>
    void FollowForegroundProgram()
    {
        if (!_profile.Pages.Any(p => p.App != null)) return;
        var exe = ForegroundExe();
        if (exe == null || exe == _foregroundExe) return;
        _foregroundExe = exe;
        if (exe.Equals(Process.GetCurrentProcess().ProcessName + ".exe", StringComparison.OrdinalIgnoreCase)) return; // our window: keep the page
        int match = _profile.Pages.FindIndex(p => string.Equals(p.App, exe, StringComparison.OrdinalIgnoreCase));
        if (match >= 0 && match != _page)
        {
            _autoFrom ??= _page;
            _page = match;
            RenderPage();
        }
        else if (match < 0 && _autoFrom is int back && _profile.Pages[_page].App != null)
        {
            _autoFrom = null;
            _page = Math.Min(back, _profile.Pages.Count - 1);
            RenderPage();
        }
    }

    static string? ForegroundExe()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero || GetWindowThreadProcessId(hwnd, out uint pid) == 0) return null;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName + ".exe";
        }
        catch (ArgumentException) { return null; }
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    // ---- the D3 screen while the PC is locked or asleep ----------------------------------------------

    /// <summary>
    /// Locked or going to sleep: the D3's screen turns off (HAN); unlocked or woken without a lock: back on (DIS).
    /// LIG 0 was tried first: it only dims (seen on the D3, 2026-12-02). See docs/protocol.md.
    /// </summary>
    bool _locked;

    void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock) _locked = true;
        else if (e.Reason is SessionSwitchReason.SessionUnlock) _locked = false;
        else return;
        if (_settings.DarkWhenLocked) Dispatcher.BeginInvoke(() => ScreenForLock(_locked));
    }

    void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (!_settings.DarkWhenLocked) return;
        if (e.Mode == PowerModes.Suspend) Dispatcher.BeginInvoke(() => ScreenForLock(true));
        // Woken without a lock screen: light it again (with one, the unlock does it).
        else if (e.Mode == PowerModes.Resume && !_locked) Dispatcher.BeginInvoke(() => ScreenForLock(false));
    }

    async void ScreenForLock(bool off)
    {
        if (off == _device.ScreenOff) return;
        Log.Info(off ? "PC locked or asleep: D3 screen off" : "PC unlocked or awake: D3 screen on");
        await Try(_device.SetScreen(!off));
    }
}
