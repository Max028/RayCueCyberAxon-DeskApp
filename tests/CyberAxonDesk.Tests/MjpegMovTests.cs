using System.Buffers.Binary;
using System.Text;
using CyberAxonDesk.Media;

namespace CyberAxonDesk.Tests;

/// <summary>The GIF video the D3 plays: QuickTime atoms in ffmpeg's order, the JPEGs where stco says, one duration each.</summary>
public class MjpegMovTests
{
    static readonly byte[][] Frames = [[0xFF, 0xD8, 1, 2, 3, 0xFF, 0xD9], [0xFF, 0xD8, 4, 5, 0xFF, 0xD9], [0xFF, 0xD8, 6, 0xFF, 0xD9]];

    static List<(string Type, int Start, int Size)> Atoms(byte[] data, int start, int end)
    {
        var list = new List<(string, int, int)>();
        for (int at = start; at < end;)
        {
            int size = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at));
            Assert.True(size >= 8 && at + size <= end, $"bad atom size at {at}");
            list.Add((Encoding.ASCII.GetString(data, at + 4, 4), at, size));
            at += size;
        }
        return list;
    }

    static (string Type, int Start, int Size) Find(byte[] data, (string Type, int Start, int Size) parent, params string[] path)
    {
        var current = parent;
        foreach (var name in path) current = Atoms(data, current.Start + 8, current.Start + current.Size).Single(a => a.Type == name);
        return current;
    }

    [Fact]
    public void Top_level_atoms_are_ftyp_wide_mdat_moov_and_fill_the_file()
    {
        var mov = MjpegMov.Write(Frames, [100, 100, 250], 240, 320);
        var top = Atoms(mov, 0, mov.Length);
        Assert.Equal(["ftyp", "wide", "mdat", "moov"], top.Select(a => a.Type));
        Assert.Equal("qt  ", Encoding.ASCII.GetString(mov, 8, 4));
    }

    [Fact]
    public void Each_frame_is_stored_where_stco_points_with_its_size_and_duration()
    {
        var mov = MjpegMov.Write(Frames, [100, 100, 250], 240, 320);
        var moov = Atoms(mov, 0, mov.Length).Single(a => a.Type == "moov");
        var stbl = Find(mov, moov, "trak", "mdia", "minf", "stbl");

        var stco = Find(mov, stbl, "stco");
        var stsz = Find(mov, stbl, "stsz");
        for (int i = 0; i < Frames.Length; i++)
        {
            int offset = (int)BinaryPrimitives.ReadUInt32BigEndian(mov.AsSpan(stco.Start + 16 + 4 * i));
            int size = (int)BinaryPrimitives.ReadUInt32BigEndian(mov.AsSpan(stsz.Start + 20 + 4 * i));
            Assert.Equal(Frames[i], mov[offset..(offset + size)]);
        }

        // Durations as runs: two frames of 100 ms, then one of 250 ms (a GIF's own timing, not 60 s per frame).
        var stts = Find(mov, stbl, "stts");
        var s = mov.AsSpan(stts.Start + 12);
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(s));
        Assert.Equal((2u, 100u), (BinaryPrimitives.ReadUInt32BigEndian(s[4..]), BinaryPrimitives.ReadUInt32BigEndian(s[8..])));
        Assert.Equal((1u, 250u), (BinaryPrimitives.ReadUInt32BigEndian(s[12..]), BinaryPrimitives.ReadUInt32BigEndian(s[16..])));
    }

    [Fact]
    public void One_duration_per_frame_is_required()
    {
        Assert.Throws<ArgumentException>(() => MjpegMov.Write(Frames, [100], 240, 320));
        Assert.Throws<ArgumentException>(() => MjpegMov.Write([], [], 240, 320));
    }
}
