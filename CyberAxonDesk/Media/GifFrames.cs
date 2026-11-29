using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CyberAxonDesk.Media;

/// <summary>
/// Decodes an animated GIF into full frames. Optimised GIFs store most frames as small patches over the previous one,
/// so each patch is drawn at its offset over the canvas left by the previous frame's disposal method.
/// </summary>
public static class GifFrames
{
    public sealed record Frame(BitmapSource Image, int DelayMs);

    public static List<Frame> Decode(string path)
    {
        using var fs = File.OpenRead(path);
        var decoder = new GifBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count == 0) throw new InvalidDataException(L.ErrNotAnimation);

        int width = ReadInt(decoder.Metadata, "/logscrdesc/Width") ?? decoder.Frames[0].PixelWidth;
        int height = ReadInt(decoder.Metadata, "/logscrdesc/Height") ?? decoder.Frames[0].PixelHeight;
        var full = new Rect(0, 0, width, height);

        BitmapSource? canvas = null;      // what is on screen after the last frame
        BitmapSource? beforeLast = null;  // what was on screen before the last frame (disposal 3)
        int lastDisposal = 0;
        Rect lastRect = Rect.Empty;
        var frames = new List<Frame>();

        foreach (var f in decoder.Frames)
        {
            var meta = f.Metadata as BitmapMetadata;
            var rect = new Rect(ReadInt(meta, "/imgdesc/Left") ?? 0, ReadInt(meta, "/imgdesc/Top") ?? 0, f.PixelWidth, f.PixelHeight);
            int delay = (ReadInt(meta, "/grctlext/Delay") ?? 10) * 10;
            // Browsers play 0-10 ms delays at 100 ms; do the same so the animation keeps its intended pace.
            if (delay <= 10) delay = 100;

            // Apply the previous frame's disposal: 2 = clear its area, 3 = restore what was there before it.
            var start = lastDisposal == 3 ? beforeLast : canvas;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                if (start != null)
                {
                    if (lastDisposal == 2) dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(full), new RectangleGeometry(lastRect)));
                    dc.DrawImage(start, full);
                    if (lastDisposal == 2) dc.Pop();
                }
                dc.DrawImage(f, rect);
            }
            beforeLast = start;
            canvas = ScreenImage.Render(dv, width, height);
            frames.Add(new Frame(canvas, delay));
            lastDisposal = ReadInt(meta, "/grctlext/Disposal") ?? 0;
            lastRect = rect;
        }
        return frames;
    }

    static int? ReadInt(BitmapMetadata? m, string query)
    {
        try
        {
            return m?.GetQuery(query) switch { ushort u => u, byte b => b, _ => null };
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException) { return null; }
    }
}
