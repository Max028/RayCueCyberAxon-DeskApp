using System.IO;
using System.Text;

namespace CyberAxonDesk.Media;

/// <summary>
/// Writes a QuickTime .mov holding Motion-JPEG frames ('jpeg' codec), the container the D3 plays in GIF mode.
/// Layout as ffmpeg writes it, which the device accepted: ftyp 'qt  ', wide, mdat (the JPEGs), moov at the end.
/// Each frame keeps its own duration (stts), so GIF timing survives.
/// </summary>
public static class MjpegMov
{
    const int Timescale = 1000; // milliseconds

    public static byte[] Write(IReadOnlyList<byte[]> jpegs, IReadOnlyList<int> durationsMs, int width, int height)
    {
        if (jpegs.Count == 0 || jpegs.Count != durationsMs.Count) throw new ArgumentException("One duration per frame.");
        using var ms = new MemoryStream();
        var w = new BinaryWriter(ms);

        Atom(w, "ftyp", b => { b.Ascii("qt  "); b.U32(0x200); b.Ascii("qt  "); });
        Atom(w, "wide", _ => { });

        long mdatStart = ms.Position;
        w.Write(new byte[8]);
        var offsets = new List<uint>();
        foreach (var j in jpegs) { offsets.Add((uint)ms.Position); w.Write(j); }
        long mdatEnd = ms.Position;
        ms.Position = mdatStart;
        BeU32(w, (uint)(mdatEnd - mdatStart)); w.Write(Encoding.ASCII.GetBytes("mdat"));
        ms.Position = mdatEnd;

        uint total = (uint)durationsMs.Sum();
        Atom(w, "moov", moov =>
        {
            moov.Atom("mvhd", b =>
            {
                b.U32(0); b.U32(0); b.U32(0); b.U32(Timescale); b.U32(total);
                b.U32(0x00010000); b.U16(0x0100); b.Zero(10); b.Matrix();
                b.Zero(24); b.U32(2);
            });
            moov.Atom("trak", trak =>
            {
                trak.Atom("tkhd", b =>
                {
                    b.U32(0x0000000F); b.U32(0); b.U32(0); b.U32(1); b.U32(0); b.U32(total);
                    b.Zero(8); b.U16(0); b.U16(0); b.U16(0); b.U16(0); b.Matrix();
                    b.U32((uint)width << 16); b.U32((uint)height << 16);
                });
                trak.Atom("mdia", mdia =>
                {
                    mdia.Atom("mdhd", b => { b.U32(0); b.U32(0); b.U32(0); b.U32(Timescale); b.U32(total); b.U16(0x7FFF); b.U16(0); });
                    mdia.Atom("hdlr", b => { b.U32(0); b.Ascii("mhlr"); b.Ascii("vide"); b.Zero(12); b.Pascal("VideoHandler"); });
                    mdia.Atom("minf", minf =>
                    {
                        minf.Atom("vmhd", b => { b.U32(1); b.U16(0); b.Zero(6); });
                        minf.Atom("hdlr", b => { b.U32(0); b.Ascii("dhlr"); b.Ascii("alis"); b.Zero(12); b.Pascal("DataHandler"); });
                        minf.Atom("dinf", dinf => dinf.Atom("dref", b => { b.U32(0); b.U32(1); b.U32(12); b.Ascii("alis"); b.U32(1); }));
                        minf.Atom("stbl", stbl =>
                        {
                            stbl.Atom("stsd", b =>
                            {
                                b.U32(0); b.U32(1);
                                // Video sample description
                                b.U32(86); b.Ascii("jpeg"); b.Zero(6); b.U16(1);
                                b.U16(0); b.U16(0); b.Ascii("FFMP"); b.U32(0); b.U32(0x200);
                                b.U16((ushort)width); b.U16((ushort)height);
                                b.U32(0x00480000); b.U32(0x00480000); b.U32(0); b.U16(1);
                                b.Zero(32); b.U16(24); b.U16(0xFFFF);
                            });
                            stbl.Atom("stts", b =>
                            {
                                var runs = new List<(uint count, uint delta)>();
                                foreach (var d in durationsMs)
                                {
                                    if (runs.Count > 0 && runs[^1].delta == d) runs[^1] = (runs[^1].count + 1, (uint)d);
                                    else runs.Add((1, (uint)d));
                                }
                                b.U32(0); b.U32((uint)runs.Count);
                                foreach (var (c, d) in runs) { b.U32(c); b.U32(d); }
                            });
                            stbl.Atom("stsc", b => { b.U32(0); b.U32(1); b.U32(1); b.U32(1); b.U32(1); });
                            stbl.Atom("stsz", b => { b.U32(0); b.U32(0); b.U32((uint)jpegs.Count); foreach (var j in jpegs) b.U32((uint)j.Length); });
                            stbl.Atom("stco", b => { b.U32(0); b.U32((uint)offsets.Count); foreach (var o in offsets) b.U32(o); });
                        });
                    });
                });
            });
        });
        return ms.ToArray();
    }

    // ---- atom helpers ------------------------------------------------------------------------------

    sealed class AtomBody(BinaryWriter w)
    {
        public void U32(uint v) => BeU32(w, v);
        public void U16(ushort v) { w.Write((byte)(v >> 8)); w.Write((byte)v); }
        public void Ascii(string s) => w.Write(Encoding.ASCII.GetBytes(s));
        public void Zero(int n) => w.Write(new byte[n]);
        public void Pascal(string s) { w.Write((byte)s.Length); Ascii(s); }
        /// <summary>Identity transformation matrix.</summary>
        public void Matrix() { U32(0x00010000); U32(0); U32(0); U32(0); U32(0x00010000); U32(0); U32(0); U32(0); U32(0x40000000); }
        public void Atom(string type, Action<AtomBody> body) => MjpegMov.Atom(w, type, body);
    }

    static void Atom(BinaryWriter w, string type, Action<AtomBody> body)
    {
        long start = w.BaseStream.Position;
        w.Write(new byte[4]);
        w.Write(Encoding.ASCII.GetBytes(type));
        body(new AtomBody(w));
        long end = w.BaseStream.Position;
        w.BaseStream.Position = start;
        BeU32(w, (uint)(end - start));
        w.BaseStream.Position = end;
    }

    static void BeU32(BinaryWriter w, uint v) { w.Write((byte)(v >> 24)); w.Write((byte)(v >> 16)); w.Write((byte)(v >> 8)); w.Write((byte)v); }
}
