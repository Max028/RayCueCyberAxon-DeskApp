using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CyberAxonDesk.Device;
using CyberAxonDesk.Media;

namespace CyberAxonDesk.Keys;

/// <summary>
/// Draws a key the same way for the device (64x64 JPEG) and for the app (any size): a dark tile with the action's glyph,
/// or the user's picture, and the title underneath when one is set.
/// </summary>
public static class KeyRenderer
{
    static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    static readonly Typeface TitleFace = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    static readonly Brush TileBrush = Frozen(new LinearGradientBrush(Color.FromRgb(0x16, 0x22, 0x1C), Color.FromRgb(0x07, 0x0B, 0x09), 90));
    static readonly Brush EdgeBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x70, 0x0C, 0xC2, 0x5C)));
    static readonly Brush GlyphBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xF2, 0xF4, 0xF5)));
    static readonly Brush AccentBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x58, 0xFF, 0x84)));

    /// <summary>The bytes sent to the device, or null for an empty key.</summary>
    public static byte[]? DeviceImage(KeyConfig? key, bool pressed = false) =>
        key == null ? null : ScreenImage.Jpeg(ScreenImage.ForDevice(Draw(key, D3Protocol.KeyImageSize, pressed, onDevice: true)), 92);

    /// <param name="onDevice">Fill the corners black, as the device screen is; the app draws on a transparent ground.</param>
    public static BitmapSource Draw(KeyConfig key, int size, bool pressed = false, bool onDevice = false)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            if (onDevice) dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, size, size));
            double inset = pressed ? size * 0.07 : 0;
            var tile = new Rect(inset, inset, size - 2 * inset, size - 2 * inset);
            double radius = tile.Width * 0.18;

            var picture = LoadPicture(key.Image);
            if (picture != null)
            {
                dc.PushClip(new RectangleGeometry(tile, radius, radius));
                double scale = Math.Max(tile.Width / picture.PixelWidth, tile.Height / picture.PixelHeight);
                double w = picture.PixelWidth * scale, h = picture.PixelHeight * scale;
                dc.DrawImage(picture, new Rect(tile.X + (tile.Width - w) / 2, tile.Y + (tile.Height - h) / 2, w, h));
                dc.Pop();
            }
            else
            {
                dc.DrawRoundedRectangle(TileBrush, new Pen(EdgeBrush, Math.Max(1, size / 64.0)), Inset(tile, 0.5), radius, radius);
                var glyph = ActionCatalog.Find(key.Kind)?.Glyph ?? "";
                bool hasTitle = key.Title.Length > 0;
                double glyphSize = tile.Width * (hasTitle ? 0.40 : 0.46);
                var text = Text(glyph, IconFont, glyphSize, pressed ? AccentBrush : GlyphBrush, size);
                double cy = tile.Y + tile.Height * (hasTitle ? 0.40 : 0.5);
                dc.DrawText(text, new Point(tile.X + (tile.Width - text.Width) / 2, cy - text.Height / 2));
            }

            if (key.Title.Length > 0)
            {
                var title = new FormattedText(key.Title, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, TitleFace,
                    tile.Width * 0.17, GlyphBrush, 1.0)
                { MaxTextWidth = tile.Width * 0.9, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
                double y = tile.Bottom - tile.Height * 0.08 - title.Height;
                if (picture != null)
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)), null, new Rect(tile.X, y - 2, tile.Width, tile.Bottom - y + 2));
                dc.DrawText(title, new Point(tile.X + tile.Width * 0.05, y));
            }
        }
        return ScreenImage.Render(dv, size, size);
    }

    static FormattedText Text(string s, FontFamily family, double em, Brush brush, int size) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), em, brush, 1.0);

    static Rect Inset(Rect r, double d) { r.Inflate(-d, -d); return r; }

    static readonly Dictionary<string, BitmapSource?> Pictures = new(StringComparer.OrdinalIgnoreCase);

    static BitmapSource? LoadPicture(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (Pictures.TryGetValue(name, out var cached)) return cached;
        BitmapSource? bmp = null;
        try { bmp = ScreenImage.Load(Path.Combine(AppSettings.DataFolder, "icons", name)); }
        catch (Exception e) when (e is IOException or NotSupportedException or UriFormatException or ArgumentException) { }
        Pictures[name] = bmp;
        return bmp;
    }

    static Brush Frozen(Brush b) { b.Freeze(); return b; }
}
