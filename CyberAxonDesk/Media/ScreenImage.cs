using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CyberAxonDesk.Device;

namespace CyberAxonDesk.Media;

/// <summary>Turns any picture into what the D3 screen expects: 320x240 landscape, cropped to fill, rotated for travel.</summary>
public static class ScreenImage
{
    /// <summary>Loads a picture (first frame for animations) fully into memory, so the file is not kept open.</summary>
    public static BitmapSource Load(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        // IgnoreImageCache: WPF otherwise hands back the old picture for a path it has loaded before (the previews).
        bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreImageCache;
        bmp.UriSource = new Uri(Path.GetFullPath(path));
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    /// <summary>A small, quickly decoded copy for galleries (first frame of a GIF); null when unreadable.</summary>
    public static BitmapSource? LoadThumbnail(string path, int width)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.IgnoreImageCache;
            bmp.DecodePixelWidth = width;
            bmp.UriSource = new Uri(Path.GetFullPath(path));
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or UriFormatException or ArgumentException or FileFormatException) { return null; }
    }

    /// <summary>Scales and centre-crops to the screen size, as the user will see it.</summary>
    public static BitmapSource Fill(BitmapSource src, int width = D3Protocol.ScreenWidth, int height = D3Protocol.ScreenHeight)
    {
        double scale = Math.Max((double)width / src.PixelWidth, (double)height / src.PixelHeight);
        double w = src.PixelWidth * scale, h = src.PixelHeight * scale;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, width, height));
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
            dc.DrawImage(src, new Rect((width - w) / 2, (height - h) / 2, w, h));
        }
        return Render(dv, width, height);
    }

    /// <summary>
    /// The panel is portrait: every picture (screensavers, GIF frames, key icons) travels turned 90 degrees
    /// anticlockwise (verified on the D3). The "ports on the right" orientation is a flip the device does itself (SET).
    /// </summary>
    public static BitmapSource ForDevice(BitmapSource upright)
    {
        var t = new TransformedBitmap(upright, new RotateTransform(270));
        t.Freeze();
        return t;
    }

    public static byte[] Jpeg(BitmapSource src, int quality = 90)
    {
        // Baseline JPEG from 24-bit pixels, the kind the device decodes.
        var rgb = new FormatConvertedBitmap(src, PixelFormats.Bgr24, null, 0);
        var enc = new JpegBitmapEncoder { QualityLevel = quality };
        enc.Frames.Add(BitmapFrame.Create(rgb));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    public static BitmapSource Render(Visual v, int width, int height)
    {
        var rt = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rt.Render(v);
        rt.Freeze();
        return rt;
    }

    public static void SavePng(BitmapSource src, string path)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(src));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}
