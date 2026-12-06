using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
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
        _liveTimer.Tick += (_, _) => { LiveTick(); CheckIdle(); CheckNight(); };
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
        _stats?.Dispose();
        _stats = null;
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
        ReadLiveSources();
        for (int i = 0; i < D3Protocol.KeyCount; i++)
        {
            var key = CurrentPage.Keys[i];
            if (key == null || !LiveKeys.IsLive(key)) continue;
            if (FaceOf(key) == _lastFace[i]) continue;
            RenderKey(i);
            SendKeyToDevice(i);
        }
        foreach (var note in Live.TakeDue())
        {
            Log.Info("Reminder due");
            SystemSounds.Asterisk.Play();
            ShowToast(L.F(L.ReminderDue, note.Arg("text").Trim()));
        }
        foreach (var timer in Live.TakeFinished())
        {
            Log.Info("Timer finished");
            SystemSounds.Exclamation.Play();
            ShowToast(L.F(L.TimerDone, LiveKeys.TimerMinutes(timer)));
        }
    }

    SystemStats? _stats;
    readonly Dictionary<string, DateTime> _weatherAsked = new(StringComparer.OrdinalIgnoreCase);
    static readonly TimeSpan WeatherEvery = TimeSpan.FromMinutes(15), WeatherRetry = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Reads what the live keys of the page shown need, and only that: system use, the microphone's state, the weather.
    /// Reminders are checked on every page, so they ring wherever they are.
    /// </summary>
    void ReadLiveSources()
    {
        var keys = CurrentPage.Keys.OfType<KeyConfig>().ToList();
        if (keys.Any(k => k.Kind == "live.system")) Live.System = (_stats ??= new SystemStats()).Read();
        if (keys.Any(k => k.Kind == "audio.mic"))
        {
            try { Live.MicMuted = NativeInput.MicrophoneMuted(); }
            catch (COMException) { Live.MicMuted = null; }
        }
        foreach (var k in keys.Where(k => k.Kind == "live.weather" && k.Arg("city").Trim().Length > 0)) FetchWeather(k);
        if (keys.Any(k => k.Kind == "live.nowplaying")) ReadTrack();
        var now = DateTime.Now;
        foreach (var note in _profile.Pages.SelectMany(p => p.Keys).OfType<KeyConfig>().Where(k => k.Kind == "live.note")) Live.CheckNote(note, now);
    }

    bool _readingTrack;
    DateTime _trackRead;

    /// <summary>The track playing, every 2 s while a now-playing key is shown; the cover is kept while the track stays.</summary>
    async void ReadTrack()
    {
        if (_readingTrack || DateTime.UtcNow - _trackRead < TimeSpan.FromSeconds(2)) return;
        _readingTrack = true;
        try
        {
            var track = await NowPlaying.Current();
            if (track != null && Live.Track is { } last && last.Title == track.Title && last.Artist == track.Artist)
                track = track with { Cover = last.Cover ?? track.Cover }; // same picture object: the face stays equal, nothing re-sent
            if (track != Live.Track) { Live.Track = track; LiveTick(); }
        }
        finally { _readingTrack = false; _trackRead = DateTime.UtcNow; }
    }

    async void FetchWeather(KeyConfig key)
    {
        var id = LiveKeys.WeatherKey(key);
        bool known = Live.Weather.TryGetValue(id, out var last);
        if (_weatherAsked.TryGetValue(id, out var asked) && DateTime.UtcNow - asked < (known && last != null ? WeatherEvery : WeatherRetry)) return;
        _weatherAsked[id] = DateTime.UtcNow;
        try { Live.Weather[id] = await Weather.Current(key.Arg("city"), key.Arg("units") == "f"); }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or InvalidOperationException
                                       or System.Text.Json.JsonException or FormatException)
        {
            Log.Warn($"Weather not available ({e.GetType().Name})"); // not the message: it can hold the city typed on the key
            if (!known) Live.Weather[id] = null; // keep the last good reading on a passing failure
        }
        LiveTick();
    }

    async void SendKeyToDevice(int i)
    {
        if (_liveSending[i] || _device.State != LinkState.Connected || _device.Mode != ScreenMode.Keys) return;
        _liveSending[i] = true;
        try { await Try(_device.ShowKey(i, _keyJpegs[i])); }
        finally { _liveSending[i] = false; }
    }

    /// <summary>While a record or stream key is on the page, asks OBS every 3 s whether it records or streams.</summary>
    readonly Dictionary<string, int> _sceneItemIds = new(StringComparer.Ordinal);

    async Task PollObs()
    {
        if (_obsPolling || !CurrentPage.Keys.Any(k => k != null && LiveKeys.NeedsObs(k))) return;
        _obsPolling = true;
        try
        {
            var (address, port, password) = ObsConnection;
            var queries = CurrentPage.Keys.OfType<KeyConfig>().Select(k => LiveKeys.ObsStateQuery(k, _sceneItemIds)).OfType<(string Id, string Type, JsonObject? Data, string Field)>()
                                     .DistinctBy(q => q.Id).ToList();
            List<(string, JsonObject?)> requests = [("GetRecordStatus", null), ("GetStreamStatus", null), .. queries.Select(q => (q.Type, q.Data))];
            var answers = await ObsClient.Batch(address, port, password, requests);
            var (rec, stream) = (answers[0], answers[1]);
            for (int i = 0; i < queries.Count; i++)
            {
                var (id, _, _, field) = queries[i];
                var value = answers[i + 2]?[field];
                if (field == "sceneItemId") { if (value != null) _sceneItemIds[id] = (int)value; } // its state comes with the next poll
                else if (value != null) Live.ObsStates[id] = (bool)value;
                else { Live.ObsStates.Remove(id); _sceneItemIds.Remove(id); } // renamed or removed in OBS: ask again
            }
            Live.ObsRecording = (bool?)rec?["outputActive"] == true ? TimeSpan.FromMilliseconds((double?)rec?["outputDuration"] ?? 0) : null;
            Live.ObsRecordPaused = (bool?)rec?["outputPaused"] == true;
            Live.ObsStreaming = (bool?)stream?["outputActive"] == true ? TimeSpan.FromMilliseconds((double?)stream?["outputDuration"] ?? 0) : null;
        }
        catch (Exception e) when (e is ObsException or OperationCanceledException or System.Net.WebSockets.WebSocketException
                                       or System.Security.Cryptography.CryptographicException or InvalidOperationException or FormatException)
        {
            Live.ObsRecording = Live.ObsStreaming = null; // OBS closed: the keys show their normal icon
            Live.ObsStates.Clear();
            _sceneItemIds.Clear();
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
        if (_idleDark) return; // the touch that wakes the screen does nothing else (see OnDeviceKey)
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
        else if (e.Reason is SessionSwitchReason.SessionUnlock) { _locked = false; _idleDark = false; }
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

    // ---- the D3 screen after some minutes without using the PC ------------------------------------------

    /// <summary>
    /// Settings → after N minutes without mouse or keyboard the D3's screen goes dark (the same HAN as for a lock), and
    /// comes back on with the next input on the PC or the next touch on the D3. That touch only wakes it: it does not
    /// run the key under the finger. Idle time is Windows' own (GetLastInputInfo), so a video playing counts as idle.
    /// </summary>
    bool _idleDark;

    void CheckIdle()
    {
        if (_locked || _device.State != LinkState.Connected) return;
        var idle = IdleTime();
        if (!_idleDark && _settings.DarkAfterMinutes > 0 && idle >= TimeSpan.FromMinutes(_settings.DarkAfterMinutes) && !_device.ScreenOff)
        {
            _idleDark = true;
            Log.Info($"PC idle for {_settings.DarkAfterMinutes} min: D3 screen off");
            _ = Try(_device.SetScreen(false));
        }
        else if (_idleDark && idle < TimeSpan.FromSeconds(2)) WakeFromIdle();
    }

    /// <summary>Lights the screen again after the idle time-out; true when it was dark for that reason.</summary>
    bool WakeFromIdle()
    {
        if (!_idleDark) return false;
        _idleDark = false;
        if (_locked) return true;
        Log.Info("PC or D3 used again: D3 screen on");
        _ = Try(_device.SetScreen(true));
        return true;
    }

    static TimeSpan IdleTime()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        return GetLastInputInfo(ref info) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.dwTime)) : TimeSpan.Zero;
    }

    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

    async void ScreenForLock(bool off)
    {
        if (off == _device.ScreenOff) return;
        Log.Info(off ? "PC locked or asleep: D3 screen off" : "PC unlocked or awake: D3 screen on");
        await Try(_device.SetScreen(!off));
    }
}
