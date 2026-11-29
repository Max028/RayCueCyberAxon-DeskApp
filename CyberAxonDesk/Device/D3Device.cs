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
    /// <summary>The mode the screen is put in whenever the device (re)connects or powers back on.</summary>
    public ScreenMode StartMode { get; set; }
    /// <summary>The mode the screen is in now.</summary>
    public ScreenMode Mode { get; private set; }

    public LinkState State { get; private set; } = LinkState.Searching;
    /// <summary>USB ID of the connected device when it is an opted-in model other than the D3, else null.</summary>
    public (ushort Vid, ushort Pid)? ExperimentalId { get; private set; }
    public string? LastError { get; private set; }

    public event Action? StateChanged;
    /// <summary>A tap on key 0-11: finger down and up on the same key without moving. Swipes never count.</summary>
    public event Action<int>? KeyTapped;
    /// <summary>The screen changed mode without the app asking: a swipe on the device, or the start screen on (re)connect.</summary>
    public event Action<ScreenMode>? ModeChangedOnDevice;

    int _touchKey = -1;
    bool _touchMoved;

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
        Mode = StartMode; // not the last mode used: the user picked what the D3 shows when it comes back
        SetUp();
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
        if (Mode == ScreenMode.Keys) return;
        Thread.Sleep(SettleAfterKeys); // timer thread, holding _op: nothing else is sent meanwhile
        Send(D3Protocol.Mode(Mode));
    }

    void SendAllKeys()
    {
        Send(D3Protocol.Clear(0xFF));
        for (int i = 0; i < D3Protocol.KeyCount; i++)
        {
            var jpeg = KeyImage(i);
            if (jpeg != null) SendKeyImage(i, jpeg);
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
            State = LinkState.Searching;
            LastError = error;
            StateChanged?.Invoke();
        }
    }

    void SetError(string? error)
    {
        if (LastError == error) return;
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
            _touchKey = -1;
            Mode = (ScreenMode)reply.A;
            ModeChangedOnDevice?.Invoke(Mode);
            return;
        }
        if (reply.IsKeyEvent)
        {
            int key = reply.A - 1;
            switch (reply.B)
            {
                case 1: _touchKey = key; _touchMoved = false; break;
                case 2: _touchMoved = true; break;
                case 0:
                    bool tap = key == _touchKey && !_touchMoved && Mode == ScreenMode.Keys;
                    _touchKey = -1;
                    if (tap) KeyTapped?.Invoke(key);
                    break;
            }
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

    public Task SetBrightness(int percent)
    {
        Brightness = percent;
        return _transport == null ? Task.CompletedTask : Run(_ => Send(D3Protocol.Brightness(percent)));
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
    });

    /// <summary>
    /// Replaces the GIF with an MJPEG .mov. The device answers the length with "TF" and a window (8): the data goes in
    /// groups of that many packets, each followed by a wait of up to 2 s for the device's write report ("CB"), the
    /// pacing of both uploads that worked on the D3. (The official app sends ~160 packets, then stalls 10 s and times out.)
    /// The device restarts on the new GIF afterwards and reconnects.
    /// </summary>
    public Task UploadGif(byte[] mov, IProgress<double>? progress) => Run(ct =>
    {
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
