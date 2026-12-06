using System.IO;
using System.Threading.Channels;

namespace CyberAxonDesk.Device;

public enum LinkState { Searching, Connected }

/// <summary>
/// Keeps the D3 connected: finds it, sets it up the way the user wants (orientation, screen mode, key icons), keeps it
/// alive, reconnects after it leaves the bus (a GIF upload restarts it) and runs the uploads. One operation at a time.
/// Events are raised on background threads.
/// </summary>
public sealed class D3Device : IDisposable
{
    static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1.5);
    static readonly TimeSpan KeepAliveInterval = TimeSpan.FromSeconds(10);
    static readonly TimeSpan SettleAfterMode = TimeSpan.FromMilliseconds(500);
    // After the 12 icons and STP the D3 is still drawing: a MOD sent straight after was ignored (app restarted with the
    // screensaver as start screen, the D3 stayed on the keys while the app showed the screensaver).
    static readonly TimeSpan SettleAfterKeys = TimeSpan.FromSeconds(1);
    static readonly TimeSpan ScreensaverHeaderPause = TimeSpan.FromSeconds(3);
    static readonly TimeSpan ScreensaverStoreTime = TimeSpan.FromSeconds(8);

    readonly SemaphoreSlim _op = new(1, 1);
    readonly object _io = new();
    readonly Timer _timer;
    Channel<D3Protocol.Reply> _replies = Channel.CreateUnbounded<D3Protocol.Reply>();
    D3Transport? _transport;
    DateTime _lastSend;
    bool _disposed;

    /// <summary>Icon of each key (index 0-11) for the page on show, or null for an empty key.</summary>
    public Func<int, byte[]?> KeyImage { get; set; } = _ => null;
    public bool PortsLeft { get; set; } = true;
    /// <summary>Screen brightness in percent, sent whenever the device (re)connects.</summary>
    public int Brightness { get; set; } = 100;
    /// <summary>The mode the screen is put in at the first connection after the app starts.</summary>
    public ScreenMode StartMode { get; set; }
    /// <summary>The mode the screen is in now.</summary>
    public ScreenMode Mode { get; private set; }
    /// <summary>The screen was turned off by the app (HAN): kept off if the device reconnects meanwhile.</summary>
    public bool ScreenOff { get; private set; }

    public LinkState State { get; private set; } = LinkState.Searching;
    /// <summary>USB ID of the connected device when it is an opted-in model other than the D3, else null.</summary>
    public (ushort Vid, ushort Pid)? ExperimentalId { get; private set; }
    public string? LastError { get; private set; }

    public event Action? StateChanged;
    /// <summary>A tap on key 0-11: finger down and up on the same key without moving (long or short). Swipes never count.</summary>
    public event Action<KeyTap>? KeyTapped;
    /// <summary>A finger came down on key 0-11 (keys on screen). The D3 sends nothing more until it lifts or moves.</summary>
    public event Action<int>? KeyPressStarted;
    /// <summary>The finger lifted, moved (a swipe) or the screen changed: any press in progress is over.</summary>
    public event Action? KeyPressEnded;
    /// <summary>The screen changed mode without the app asking: a swipe on the device, or the start screen on (re)connect.</summary>
    public event Action<ScreenMode>? ModeChangedOnDevice;

    readonly TouchTracker _touch = new();

    /// <summary>How long a finger must rest on a key for a long press (Settings).</summary>
    public TimeSpan LongPress { get => _touch.LongPress; set => _touch.LongPress = value; }
    bool _startScreenShown;

    public D3Device(ScreenMode startMode)
    {
        StartMode = Mode = startMode;
        _timer = new Timer(_ => Tick(), null, Timeout.InfiniteTimeSpan, PollInterval);
    }

    /// <summary>
    /// Starts looking for the device. Call it once KeyImage can answer: connecting first sent "clear all keys" with no
    /// icons, and the D3 then drops the empty key screen from its swipe rotation.
    /// </summary>
    public void Start() => _timer.Change(TimeSpan.Zero, PollInterval);

    // ---- connection ------------------------------------------------------------------------------

    void Tick()
    {
        if (_disposed || !_op.Wait(0)) return;
        try
        {
            if (_transport == null) TryConnect();
            else if (DateTime.UtcNow - _lastSend > KeepAliveInterval) Send(D3Protocol.Connect());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Drop(e.Message); }
        finally { _op.Release(); }
    }

    void TryConnect()
    {
        D3Transport? t;
        try { t = D3Transport.TryOpen(); }
        catch (IOException e) { SetError(e.Message); return; }
        if (t == null) { SetError(null); return; }

        _replies = Channel.CreateUnbounded<D3Protocol.Reply>();
        t.Received += OnReceived;
        t.Lost += () => Drop(null);
        _transport = t;
        ExperimentalId = t.IsExperimental ? t.Id : null;
        var before = Mode;
        // The start screen applies once, when the app starts. Later reconnections (PC asleep and awake, the dock's
        // button, the restart after a GIF upload) bring back the last screen the user was on.
        if (!_startScreenShown) Mode = StartMode;
        _startScreenShown = true;
        SetUp();
        Log.Info($"D3 connected ({t.Id.Vid:X4}:{t.Id.Pid:X4}{(t.IsExperimental ? ", experimental model" : "")}); screen {Mode}");
        LastError = null;
        State = LinkState.Connected;
        StateChanged?.Invoke();
        if (Mode != before) ModeChangedOnDevice?.Invoke(Mode);
    }

    /// <summary>The same opening the official app uses, then the user's orientation, the key icons and the screen mode.</summary>
    void SetUp()
    {
        Send(D3Protocol.Wake());
        Send(D3Protocol.Handshake());
        Send(D3Protocol.Orientation(PortsLeft));
        Send(D3Protocol.Brightness(Brightness));
        Send(D3Protocol.Mode(ScreenMode.Keys));
        SendAllKeys();
        if (Mode != ScreenMode.Keys)
        {
            Thread.Sleep(SettleAfterKeys); // a background thread holding _op (connect or wake): nothing else is sent meanwhile
            Send(D3Protocol.Mode(Mode));
        }
        if (ScreenOff) Send(D3Protocol.ScreenOff()); // reconnected while the PC is locked: stay dark
    }

    /// <summary>
    /// Draws every key. With <paramref name="clearAll"/> it starts with CLE FF, the only command that clears the key
    /// screen's background: the screensaver and the keys share one drawing surface, and without it the keys reached
    /// from the screensaver showed the frozen picture behind the icons (seen 2026-12-03). CLE FF then icons, sent on a
    /// swipe to the keys, gave a black background and no jump back (verified 2026-12-03, 11 arrivals). Without
    /// clearAll, the per-key clears of the screen-off wake on the GIF are kept, as tested there.
    /// </summary>
    void SendAllKeys(bool clearAll = true)
    {
        if (clearAll) Send(D3Protocol.Clear(0xFF));
        for (int i = 0; i < D3Protocol.KeyCount; i++)
        {
            var jpeg = KeyImage(i);
            if (jpeg != null) SendKeyImage(i, jpeg);
            else if (!clearAll) Send(D3Protocol.Clear((byte)(i + 1)));
        }
        Send(D3Protocol.Apply());
    }

    void SendKeyImage(int index, byte[] jpeg)
    {
        Send(D3Protocol.KeyImage(jpeg.Length, (byte)(index + 1)));
        foreach (var chunk in D3Protocol.Chunks(jpeg)) Send(chunk);
    }

    void Drop(string? error)
    {
        var t = _transport;
        _transport = null;
        t?.Dispose();
        if (State != LinkState.Searching || error != null)
        {
            if (State == LinkState.Connected) Log.Info("D3 disconnected" + (error != null ? ": " + error : ""));
            State = LinkState.Searching;
            LastError = error;
            StateChanged?.Invoke();
        }
    }

    void SetError(string? error)
    {
        if (LastError == error) return;
        if (error != null) Log.Warn("D3 not available: " + error);
        LastError = error;
        StateChanged?.Invoke();
    }

    void Send(byte[] payload)
    {
        var t = _transport ?? throw new IOException(L.ErrDisconnected);
        lock (_io) t.Send(payload);
        _lastSend = DateTime.UtcNow;
    }

    void OnReceived(byte[] payload)
    {
        if (D3Protocol.Parse(payload) is not { } reply) return;
        if (reply.IsModeChange)
        {
            _touch.Reset();
            KeyPressEnded?.Invoke();
            Mode = (ScreenMode)reply.A;
            Log.Info($"Screen switched on the D3: {Mode}");
            ModeChangedOnDevice?.Invoke(Mode);
            return;
        }
        if (reply.IsKeyEvent)
        {
            if (reply.B == 1 && Mode == ScreenMode.Keys) KeyPressStarted?.Invoke(reply.A - 1);
            else if (reply.B is 0 or 2) KeyPressEnded?.Invoke(); // raised before the tap, so a repeat stops first
            if (_touch.Feed(reply.A, reply.B, Mode == ScreenMode.Keys, DateTime.UtcNow) is { } tap) KeyTapped?.Invoke(tap);
            return;
        }
        _replies.Writer.TryWrite(reply);
    }

    // ---- operations --------------------------------------------------------------------------------

    /// <summary>Runs one operation on the connected device, after any other has finished.</summary>
    async Task Run(Action<CancellationToken> work, CancellationToken ct = default)
    {
        await _op.WaitAsync(ct);
        try
        {
            if (_transport == null) throw new IOException(L.ErrDisconnected);
            await Task.Run(() => work(ct), ct);
        }
        catch (Exception e) when (Log.Error("D3 operation failed", e)) { throw; } // logs, never catches
        catch (IOException) when (_transport != null && !D3Transport.IsPresent()) { Drop(null); throw; }
        finally { _op.Release(); }
    }

    public Task SetMode(ScreenMode mode)
    {
        Mode = mode;
        return _transport == null ? Task.CompletedTask : Run(_ =>
        {
            Send(D3Protocol.Mode(mode));
            // The key screen comes up blank until its icons are drawn again (seen on the D3: keys reappeared only when touched).
            if (mode == ScreenMode.Keys) SendAllKeys();
        });
    }

    /// <summary>
    /// Screen off (HAN), or back on: the key icons are drawn again while the screen is still off, then DIS. The time
    /// off empties the key screen (the D3 then drops it from its swipe rotation), and drawing them after DIS through
    /// MOD '2' flashed the keys over the GIF or screensaver. Icons sent while off, with no MOD, are kept, and DIS comes
    /// back straight on the screen it was on (both verified 2026-12-02, see docs/protocol.md). Remembered across reconnections.
    /// </summary>
    public Task SetScreen(bool on)
    {
        ScreenOff = !on;
        return _transport == null ? Task.CompletedTask : Run(ct =>
        {
            if (!on) { Send(D3Protocol.ScreenOff()); return; }
            if (Mode == ScreenMode.Screensaver)
            {
                // On the screensaver, icons sent with no MOD land on the picture, and icons (or CLE FF) sent while off
                // through the key screen are not kept. MOD '2', STP, MOD '1' while still off, with no pauses, leaves
                // the picture clean and keeps the key screen in the swipe rotation (tests of 2026-12-03); its icons
                // come back when the user swipes to it (OnDeviceMode refreshes them).
                Send(D3Protocol.Mode(ScreenMode.Keys));
                Send(D3Protocol.Apply());
                Send(D3Protocol.Mode(ScreenMode.Screensaver));
            }
            else SendAllKeys(clearAll: false); // GIF or keys: kept as drawn, no flash (verified on the GIF, 2026-12-02)
            Send(D3Protocol.Wake());
            Send(D3Protocol.Brightness(Brightness));
        });
    }

    public Task SetBrightness(int percent)
    {
        Brightness = percent;
        // While the screen is off (HAN) only remember it: what LIG does to a dark screen was never tried, and the wake
        // sends the brightness anyway.
        return _transport == null || ScreenOff ? Task.CompletedTask : Run(_ => Send(D3Protocol.Brightness(percent)));
    }

    public Task SetOrientation(bool portsLeft)
    {
        PortsLeft = portsLeft;
        return _transport == null ? Task.CompletedTask : Run(_ => Send(D3Protocol.Orientation(portsLeft)));
    }

    /// <summary>Sends the icons of the page on show (after a page change or an edit).</summary>
    public Task RefreshKeys() => _transport == null ? Task.CompletedTask : Run(_ => SendAllKeys());

    /// <summary>Shows a different icon on one key until the next refresh (the pressed look).</summary>
    public Task ShowKey(int index, byte[]? jpeg) => _transport == null ? Task.CompletedTask : Run(_ =>
    {
        if (jpeg == null) Send(D3Protocol.Clear((byte)(index + 1)));
        else SendKeyImage(index, jpeg);
        Send(D3Protocol.Apply());
    });

    /// <summary>Stores a screensaver (JPEG already rotated for the device) in slot 1-3 and shows the screensavers.</summary>
    public Task UploadScreensaver(int slot, byte[] jpeg, IProgress<double>? progress) => Run(ct =>
    {
        Log.Info($"Screensaver upload: slot {slot}, {jpeg.Length / 1024.0:0.0} KB");
        Mode = ScreenMode.Screensaver;
        Send(D3Protocol.Mode(ScreenMode.Screensaver));
        ct.WaitHandle.WaitOne(SettleAfterMode);
        Drain();
        Send(D3Protocol.Screensaver(jpeg.Length, (byte)slot));
        // The device does not answer the header but needs time before the data (it prepares the slot): data sent
        // straight away was lost and left it frozen. Every working upload, the official app's too, waited ~3 s here.
        ct.WaitHandle.WaitOne(ScreensaverHeaderPause);
        ct.ThrowIfCancellationRequested();
        SendChunks(jpeg, progress, ct);
        var sentAt = DateTime.UtcNow;
        bool ok = WaitFor(r => r.IsAck, TimeSpan.FromSeconds(10), ct) != null;
        // The ACK comes when the data is in, not when it is stored: applying straight after it left the slots corrupt
        // (black screensaver screen, frozen swipes). Every upload that stayed good applied ~8 s after the last packet.
        var rest = ScreensaverStoreTime - (DateTime.UtcNow - sentAt);
        if (ok && rest > TimeSpan.Zero) ct.WaitHandle.WaitOne(rest);
        // Apply even after a failure: it releases a device left waiting for data.
        Send(D3Protocol.Apply());
        if (!ok) throw new IOException(L.ErrNoAck);
        Log.Info($"Screensaver stored in slot {slot}");
    });

    /// <summary>
    /// Replaces the GIF with an MJPEG .mov. The device answers the length with "TF" and a window (8): the data goes in
    /// groups of that many packets, each followed by a wait of up to 2 s for the device's write report ("CB"), the
    /// pacing of both uploads that worked on the D3. (The official app sends ~160 packets, then stalls 10 s and times out.)
    /// The device restarts on the new GIF afterwards and reconnects.
    /// </summary>
    public Task UploadGif(byte[] mov, IProgress<double>? progress) => Run(ct =>
    {
        Log.Info($"GIF upload: {mov.Length / 1024.0:0.0} KB video");
        Mode = ScreenMode.Gif;
        Send(D3Protocol.Mode(ScreenMode.Gif));
        ct.WaitHandle.WaitOne(SettleAfterMode);
        Drain();
        Send(D3Protocol.VideoStart());
        if (WaitFor(r => r.IsAck, TimeSpan.FromSeconds(3), ct) == null) { Send(D3Protocol.Apply()); throw new IOException(L.ErrNoAck); }
        Send(D3Protocol.VideoLength(mov.Length));
        if (WaitFor(r => r.IsReady, TimeSpan.FromSeconds(3), ct) is not { } ready) { Send(D3Protocol.Apply()); throw new IOException(L.ErrNoAck); }
        int window = ready.Raw[13] is > 0 and <= 64 ? ready.Raw[13] : 8;

        var chunks = D3Protocol.Chunks(mov).ToList();
        bool done = false;
        for (int i = 0; i < chunks.Count && !done; i += window)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var c in chunks.Skip(i).Take(window)) Send(c);
            progress?.Report((double)Math.Min(i + window, chunks.Count) / chunks.Count);
            done = WaitFor(_ => true, TimeSpan.FromSeconds(2), ct) is { IsAck: true };
        }
        if (!done) done = WaitFor(r => r.IsAck, TimeSpan.FromSeconds(60), ct) != null;
        Send(D3Protocol.Apply());
        if (!done) throw new IOException(L.ErrNoAck);
        Log.Info($"GIF sent in windows of {window} packets; the D3 restarts on it"); 
    });

    void SendChunks(byte[] data, IProgress<double>? progress, CancellationToken ct)
    {
        int total = (data.Length + D3Protocol.PayloadBytes - 1) / D3Protocol.PayloadBytes, sent = 0;
        foreach (var chunk in D3Protocol.Chunks(data))
        {
            ct.ThrowIfCancellationRequested();
            Send(chunk);
            if (++sent % 8 == 0 || sent == total) progress?.Report((double)sent / total);
        }
    }

    void Drain() { while (_replies.Reader.TryRead(out _)) { } }

    /// <summary>Waits for a matching reply (null on timeout); other replies are skipped.</summary>
    D3Protocol.Reply? WaitFor(Func<D3Protocol.Reply, bool> match, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            while (true)
            {
                var r = _replies.Reader.ReadAsync(cts.Token).AsTask().GetAwaiter().GetResult();
                if (match(r)) return r;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
        // Nothing is sent on exit: the official app turns the screen off when it closes, this one leaves it as it is.
        _transport?.Dispose();
        _transport = null;
    }
}
