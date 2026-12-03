using System.Text;
using CyberAxonDesk.Device;

namespace CyberAxonDesk.Tests;

/// <summary>The byte layouts verified on the D3 (docs/protocol.md). A change here would break the device, not just a test.</summary>
public class D3ProtocolTests
{
    static string Ascii(byte[] p, int start, int count) => Encoding.ASCII.GetString(p, start, count);

    [Fact]
    public void Commands_are_1024_bytes_starting_CRT_and_their_name()
    {
        var p = D3Protocol.Connect();
        Assert.Equal(1024, p.Length);
        Assert.Equal("CRT\0\0CONNECT", Ascii(p, 0, 12));
        Assert.All(p[12..], b => Assert.Equal(0, b));
    }

    [Theory]
    [InlineData(ScreenMode.Screensaver, '1')]
    [InlineData(ScreenMode.Keys, '2')]
    [InlineData(ScreenMode.Gif, '3')]
    public void Mode_puts_the_ascii_digit_at_byte_10(ScreenMode mode, char digit)
    {
        var p = D3Protocol.Mode(mode);
        Assert.Equal("MOD", Ascii(p, 5, 3));
        Assert.Equal((byte)digit, p[10]);
    }

    [Theory]
    [InlineData(50, 50)]
    [InlineData(-5, 0)]
    [InlineData(250, 100)]
    public void Brightness_is_clamped_to_0_100_at_byte_10(int asked, int sent)
    {
        var p = D3Protocol.Brightness(asked);
        Assert.Equal("LIG", Ascii(p, 5, 3));
        Assert.Equal(sent, p[10]);
    }

    [Fact]
    public void Orientation_screen_left_is_01_at_byte_11()
    {
        Assert.Equal(1, D3Protocol.Orientation(portsLeft: true)[11]);
        Assert.Equal(0, D3Protocol.Orientation(portsLeft: false)[11]);
    }

    /// <summary>Verified on the D3: HAN turns the screen off, DIS back on (LIG 0 only dims).</summary>
    [Fact]
    public void Screen_off_is_HAN_and_wake_is_DIS()
    {
        Assert.Equal("CRT\0\0HAN", Ascii(D3Protocol.ScreenOff(), 0, 8));
        Assert.Equal("CRT\0\0DIS", Ascii(D3Protocol.Wake(), 0, 8));
        Assert.All(D3Protocol.ScreenOff()[8..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void Clear_all_keys_is_FF()
    {
        var p = D3Protocol.Clear(0xFF);
        Assert.Equal("CLE", Ascii(p, 5, 3));
        Assert.Equal(0xFF, p[11]);
    }

    [Fact]
    public void Upload_headers_carry_a_big_endian_length_then_the_key_or_slot()
    {
        var key = D3Protocol.KeyImage(0x0102_0304, 7);
        Assert.Equal("BAT", Ascii(key, 5, 3));
        Assert.Equal(new byte[] { 1, 2, 3, 4, 7 }, key[8..13]);

        var saver = D3Protocol.Screensaver(71351, 3);
        Assert.Equal("LOG", Ascii(saver, 5, 3));
        Assert.Equal(new byte[] { 0x00, 0x01, 0x16, 0xB7, 3 }, saver[8..13]);
    }

    [Fact]
    public void Gif_start_and_length_packets()
    {
        var start = D3Protocol.VideoStart();
        Assert.Equal(new byte[] { 0x4D, 0x5F, 0x56, 0xAA }, start[..4]);

        var length = D3Protocol.VideoLength(370_000);
        Assert.Equal("M_V\0", Ascii(length, 0, 4));
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0, 0x05, 0xA5, 0x50 }, length[4..12]); // 370 000 = 0x05A550
    }

    [Fact]
    public void Chunks_split_in_1024_bytes_and_pad_the_last_with_zeros()
    {
        var data = Enumerable.Range(0, 2500).Select(i => (byte)(i % 251 + 1)).ToArray();
        var chunks = D3Protocol.Chunks(data).ToList();
        Assert.Equal(3, chunks.Count);
        Assert.All(chunks, c => Assert.Equal(1024, c.Length));
        Assert.Equal(data[2048..], chunks[2][..452]);
        Assert.All(chunks[2][452..], b => Assert.Equal(0, b));
    }

    static byte[] Report(string kind, byte a, byte b)
    {
        var p = new byte[512];
        Encoding.ASCII.GetBytes("ACK\0\0" + kind).CopyTo(p, 0);
        p[9] = a; p[10] = b;
        return p;
    }

    [Fact]
    public void Replies_are_told_apart()
    {
        Assert.True(D3Protocol.Parse(Report("OK", 5, 1))!.Value.IsKeyEvent);
        Assert.True(D3Protocol.Parse(Report("OK", (byte)'1', 0))!.Value.IsModeChange);
        Assert.True(D3Protocol.Parse(Report("OK", 0, 0))!.Value.IsAck);
        Assert.True(D3Protocol.Parse(Report("TF", 0, 0))!.Value.IsReady);
        Assert.True(D3Protocol.Parse(Report("CB", 0, 0))!.Value.IsProgress);
        Assert.Null(D3Protocol.Parse(new byte[512]));
        Assert.Null(D3Protocol.Parse(Report("OK", 1, 1)[..8]));
    }
}
