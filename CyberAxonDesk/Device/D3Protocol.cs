using System.Text;

namespace CyberAxonDesk.Device;

/// <summary>What the D3's touchscreen shows. The byte values are the ASCII digits the official app sends with MOD.</summary>
public enum ScreenMode : byte { Screensaver = (byte)'1', Keys = (byte)'2', Gif = (byte)'3' }

/// <summary>
/// The D3 wire format, reconstructed from USB captures of the official app and verified on the device (see docs/protocol.md).
/// Host to device: 1024-byte payloads, commands start with "CRT\0\0" and a three-letter name.
/// Device to host: 512-byte payloads starting with "ACK\0\0".
/// </summary>
public static class D3Protocol
{
    public const ushort VendorId = 0x0600, ProductId = 0x3002;
    public const int PayloadBytes = 1024;
    public const int InputBytes = 512;
    public const int KeyCount = 12;
    /// <summary>Key icons: baseline JPEG, square.</summary>
    public const int KeyImageSize = 64;
    /// <summary>The screen as the user sees it (landscape). Images travel rotated to portrait.</summary>
    public const int ScreenWidth = 320, ScreenHeight = 240;
    public const int ScreensaverSlots = 3;

    static readonly byte[] Prefix = "CRT\0\0"u8.ToArray();

    public static byte[] Command(string name, params byte[] args)
    {
        var p = new byte[PayloadBytes];
        Prefix.CopyTo(p, 0);
        Encoding.ASCII.GetBytes(name).CopyTo(p, 5);
        args.CopyTo(p, 5 + name.Length);
        return p;
    }

    /// <summary>Keep-alive; the official app sends it every 10 seconds.</summary>
    public static byte[] Connect() => Command("CONNECT");
    /// <summary>Wakes the screen. Sent with QUC whenever the official app opens the device.</summary>
    public static byte[] Wake() => Command("DIS");
    /// <summary>Turns the screen off; the controller stays on USB and DIS turns it back on (verified on the D3). LIG 0 only dims.</summary>
    public static byte[] ScreenOff() => Command("HAN");
    /// <summary>Opening handshake of the official app; the meaning of the bytes is unknown, they are sent unchanged.</summary>
    public static byte[] Handshake() => Command("QUC", 0x4D, 0x44, 0x11, 0x11, 0x00, 0x11, 0x00, 0x11);
    public static byte[] Mode(ScreenMode mode) => Command("MOD", 0, 0, (byte)mode);
    /// <summary>Physical orientation stored in the device: true when the screen is on the left (the usual way), false when the D3 is turned round.</summary>
    public static byte[] Orientation(bool portsLeft) => Command("SET", 0, 0, 0, (byte)(portsLeft ? 1 : 0));
    /// <summary>Screen backlight, 0-100 % (verified on the D3). The LED bar does not follow any command: only its button.</summary>
    public static byte[] Brightness(int percent) => Command("LIG", 0, 0, (byte)Math.Clamp(percent, 0, 100));
    /// <summary>Clears one key (1-12) or all of them (0xFF).</summary>
    public static byte[] Clear(byte key) => Command("CLE", 0, 0, 0, key);
    /// <summary>Applies pending changes. After a GIF upload the device restarts on it.</summary>
    public static byte[] Apply() => Command("STP");
    /// <summary>Header of a key icon: the JPEG follows in raw 1024-byte packets.</summary>
    public static byte[] KeyImage(int length, byte key) => Command("BAT", Be32(length).Append(key).ToArray());
    /// <summary>Header of a screensaver (slot 1-3), stored in the device: the JPEG follows in raw packets.</summary>
    public static byte[] Screensaver(int length, byte slot) => Command("LOG", Be32(length).Append(slot).ToArray());

    /// <summary>First packet of a GIF-mode video upload.</summary>
    public static byte[] VideoStart()
    {
        var p = new byte[PayloadBytes];
        "M_V"u8.CopyTo(p);
        p[3] = 0xAA;
        return p;
    }

    /// <summary>Second packet: the length of the MJPEG .mov that follows, 8 bytes big-endian.</summary>
    public static byte[] VideoLength(long length)
    {
        var p = new byte[PayloadBytes];
        "M_V"u8.CopyTo(p);
        for (int i = 0; i < 8; i++) p[4 + i] = (byte)(length >> (56 - 8 * i));
        return p;
    }

    /// <summary>Splits a file into payloads; the last one is padded with zeros.</summary>
    public static IEnumerable<byte[]> Chunks(byte[] data)
    {
        for (int i = 0; i < data.Length; i += PayloadBytes)
        {
            var p = new byte[PayloadBytes];
            Array.Copy(data, i, p, 0, Math.Min(PayloadBytes, data.Length - i));
            yield return p;
        }
    }

    static byte[] Be32(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];

    // ---- replies -------------------------------------------------------------------------------------

    /// <summary>A parsed device report: "ACK\0\0" + a two-letter kind + two zero bytes + data.</summary>
    public readonly record struct Reply(string Kind, byte A, byte B, byte[] Raw)
    {
        /// <summary>
        /// "OK" with a key number and a state: 1 = finger down, 2 = finger moving (a swipe), 0 = finger up.
        /// A swipe sends no 0: it ends with a screen change instead.
        /// </summary>
        public bool IsKeyEvent => Kind == "OK" && A is >= 1 and <= KeyCount;
        /// <summary>"OK" with '1'-'3': the user swiped the screen to another mode (verified: '1' after a swipe from the keys).</summary>
        public bool IsModeChange => Kind == "OK" && A is (byte)'1' or (byte)'2' or (byte)'3';
        /// <summary>"OK" with no key: the device accepted a transfer.</summary>
        public bool IsAck => Kind == "OK" && A == 0;
        /// <summary>Sent while the device writes a GIF to its memory.</summary>
        public bool IsProgress => Kind == "CB";
        /// <summary>Answer to the GIF length packet.</summary>
        public bool IsReady => Kind == "TF";
    }

    public static Reply? Parse(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 11 || !payload.StartsWith("ACK\0\0"u8)) return null;
        var kind = Encoding.ASCII.GetString(payload.Slice(5, 2));
        return new Reply(kind, payload[9], payload[10], payload[..16].ToArray());
    }
}
