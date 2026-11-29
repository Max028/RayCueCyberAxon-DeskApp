using System.IO;
using CyberAxonDesk.Device;

namespace CyberAxonDesk.Media;

/// <summary>Builds the video the D3 plays in GIF mode from any animated GIF (or still picture).</summary>
public static class GifVideo
{
    /// <summary>
    /// Largest video sent. The device took 370 KB without trouble; its real limit is unknown, so stay well inside a
    /// size that a few seconds of animation needs and lower the JPEG quality before refusing.
    /// </summary>
    public const int MaxBytes = 3 * 1024 * 1024;
    public const int MaxFrames = 600;

    public sealed record Result(byte[] Mov, int Frames, int DurationMs);

    public static Result Build(string path)
    {
        var frames = Path.GetExtension(path).Equals(".gif", StringComparison.OrdinalIgnoreCase)
            ? GifFrames.Decode(path)
            : [new GifFrames.Frame(ScreenImage.Load(path), 1000)];
        if (frames.Count > MaxFrames) throw new InvalidDataException(L.F(L.ErrTooManyFrames, frames.Count, MaxFrames));

        var turned = frames.Select(f => ScreenImage.ForDevice(ScreenImage.Fill(f.Image))).ToList();
        var durations = frames.Select(f => f.DelayMs).ToList();
        foreach (int quality in new[] { 85, 70, 55 })
        {
            var jpegs = turned.Select(t => ScreenImage.Jpeg(t, quality)).ToList();
            var mov = MjpegMov.Write(jpegs, durations, D3Protocol.ScreenHeight, D3Protocol.ScreenWidth);
            if (mov.Length <= MaxBytes) return new Result(mov, frames.Count, durations.Sum());
        }
        throw new InvalidDataException(L.ErrGifTooLarge);
    }
}
