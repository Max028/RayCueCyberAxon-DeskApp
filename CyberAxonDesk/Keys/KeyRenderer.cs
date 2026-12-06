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

    static readonly Brush AlertTile = Frozen(new LinearGradientBrush(Color.FromRgb(0x5A, 0x12, 0x12), Color.FromRgb(0x24, 0x06, 0x06), 90));
    static readonly Brush AlertEdge = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0x4D, 0x4D)));
    static readonly Brush MutedBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x9A, 0xA8, 0xA0)));
    static readonly Typeface FaceType = new(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    /// <summary>The bytes sent to the device, or null for an empty key.</summary>
    public static byte[]? DeviceImage(KeyConfig? key, bool pressed = false, KeyFace? face = null) =>
        key == null ? null : ScreenImage.Jpeg(ScreenImage.ForDevice(Draw(key, D3Protocol.KeyImageSize, pressed, onDevice: true, face)), 92);

    /// <param name="onDevice">Fill the corners black, as the device screen is; the app draws on a transparent ground.</param>
    /// <param name="face">A live key's text (clock, timer, OBS state): drawn instead of the icon, unless the key has a picture.</param>
    public static BitmapSource Draw(KeyConfig key, int size, bool pressed = false, bool onDevice = false, KeyFace? face = null)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            if (onDevice) dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, size, size));
            double inset = pressed ? size * 0.07 : 0;
            var tile = new Rect(inset, inset, size - 2 * inset, size - 2 * inset);
            double radius = tile.Width * 0.18;

            var (tileBrush, edgeBrush, ink) = Look(key);
            var picture = LoadPicture(key.Image);
            if (picture != null)
            {
                dc.PushClip(new RectangleGeometry(tile, radius, radius));
                double scale = Math.Max(tile.Width / picture.PixelWidth, tile.Height / picture.PixelHeight);
                double w = picture.PixelWidth * scale, h = picture.PixelHeight * scale;
                dc.DrawImage(picture, new Rect(tile.X + (tile.Width - w) / 2, tile.Y + (tile.Height - h) / 2, w, h));
                dc.Pop();
            }
            else if (face?.Picture is { } cover)
            {
                dc.PushClip(new RectangleGeometry(tile, radius, radius));
                double scale = Math.Max(tile.Width / cover.PixelWidth, tile.Height / cover.PixelHeight);
                double w = cover.PixelWidth * scale, h = cover.PixelHeight * scale;
                dc.DrawImage(cover, new Rect(tile.X + (tile.Width - w) / 2, tile.Y + (tile.Height - h) / 2, w, h));
                if (face.Tone != FaceTone.Running) // paused
                {
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)), null, tile);
                    var pause = Text("\uE769", IconFont, tile.Width * 0.34, GlyphBrush);
                    dc.DrawText(pause, new Point(tile.X + (tile.Width - pause.Width) / 2, tile.Y + tile.Height * 0.40 - pause.Height / 2));
                }
                if (key.Title.Length == 0) // the key's own label, drawn below, takes the place of the track's title
                {
                    var name = FitText(face.Text, tile.Width * 0.9, tile.Width * 0.15, GlyphBrush);
                    double y = tile.Bottom - tile.Height * 0.06 - name.Height;
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)), null, new Rect(tile.X, y - 2, tile.Width, tile.Bottom - y + 2));
                    dc.DrawText(name, new Point(tile.X + (tile.Width - name.Width) / 2, y));
                }
                dc.Pop();
            }
            else if (face != null)
            {
                bool alert = face.Tone == FaceTone.Alert;
                dc.DrawRoundedRectangle(alert ? AlertTile : tileBrush, new Pen(alert ? AlertEdge : edgeBrush, Math.Max(1, size / 64.0)), Inset(tile, 0.5), radius, radius);
                var mainBrush = alert ? GlyphBrush : face.Tone == FaceTone.Running ? AccentBrush : ink;
                bool sub = face.Sub != null;
                double cy = tile.Y + tile.Height * (key.Title.Length > 0 ? 0.36 : sub ? 0.42 : 0.5);
                FormattedText main;
                if (face.Glyph != null) main = Text(face.Glyph, IconFont, tile.Width * (sub || key.Title.Length > 0 ? 0.40 : 0.46), mainBrush);
                else if (face.Wrap) main = Wrapped(face.Text, tile.Width * 0.86, tile.Height * (key.Title.Length > 0 ? 0.62 : 0.84), mainBrush);
                else main = FitText(face.Text, tile.Width * 0.86, tile.Width * (face.Text.Length <= 3 ? 0.42 : 0.30), mainBrush);
                if (face.Wrap && !sub) cy = tile.Y + tile.Height * (key.Title.Length > 0 ? 0.40 : 0.5);
                dc.DrawText(main, new Point(tile.X + (face.Wrap ? tile.Width * 0.07 : (tile.Width - main.Width) / 2), cy - main.Height / 2));
                if (sub)
                {
                    var small = FitText(face.Sub!, tile.Width * 0.86, tile.Width * 0.17, alert ? GlyphBrush : MutedBrush);
                    dc.DrawText(small, new Point(tile.X + (tile.Width - small.Width) / 2, cy + main.Height / 2 - small.Height * 0.15));
                }
            }
            else
            {
                dc.DrawRoundedRectangle(tileBrush, new Pen(edgeBrush, Math.Max(1, size / 64.0)), Inset(tile, 0.5), radius, radius);
                var glyph = key.Glyph ?? ActionCatalog.Find(key.Kind)?.Glyph ?? "";
                bool hasTitle = key.Title.Length > 0;
                double glyphSize = tile.Width * (hasTitle ? (key.TextSize == "large" ? 0.34 : 0.40) : 0.46);
                var text = Text(glyph, IconFont, glyphSize, pressed ? AccentBrush : ink);
                double cy = tile.Y + tile.Height * (hasTitle ? 0.40 : 0.5);
                dc.DrawText(text, new Point(tile.X + (tile.Width - text.Width) / 2, cy - text.Height / 2));
            }

            if (key.Title.Length > 0)
            {
                var title = new FormattedText(key.Title, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, TitleFace,
                    tile.Width * TitleSize(key.TextSize), picture != null ? GlyphBrush : ink, 1.0)
                { MaxTextWidth = tile.Width * 0.9, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
                double y = tile.Bottom - tile.Height * 0.08 - title.Height;
                if (picture != null)
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)), null, new Rect(tile.X, y - 2, tile.Width, tile.Bottom - y + 2));
                dc.DrawText(title, new Point(tile.X + tile.Width * 0.05, y));
            }
        }
        return ScreenImage.Render(dv, size, size);
    }

    /// <summary>Label size as a share of the tile: "small", normal, "large".</summary>
    public static double TitleSize(string? size) => size switch { "small" => 0.13, "large" => 0.22, _ => 0.17 };

    /// <summary>
    /// The tile, its edge and the ink (icon and text) for a key's chosen look. A coloured tile fades to a darker shade
    /// like the default one; without a chosen ink, a light tile gets dark ink so the icon stays readable.
    /// </summary>
    static (Brush Tile, Brush Edge, Brush Ink) Look(KeyConfig key)
    {
        Brush tile = TileBrush, edge = EdgeBrush, ink = GlyphBrush;
        if (ParseColor(key.Background) is { } bg)
        {
            tile = Frozen(new LinearGradientBrush(bg, Shade(bg, 0.55), 90));
            edge = Frozen(new SolidColorBrush(Color.FromArgb(0x90, Lift(bg.R), Lift(bg.G), Lift(bg.B))));
            if (Luminance(bg) > 0.6) ink = DarkInk;
        }
        if (ParseColor(key.TextColor) is { } fg) ink = Frozen(new SolidColorBrush(fg));
        return (tile, edge, ink);
    }

    static readonly Brush DarkInk = Frozen(new SolidColorBrush(Color.FromRgb(0x10, 0x14, 0x12)));

    /// <summary>"#RRGGBB", or null for anything else (the default look).</summary>
    public static Color? ParseColor(string? hex)
    {
        if (hex is not { Length: 7 } || hex[0] != '#' || !uint.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v)) return null;
        return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public static double Luminance(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
    static Color Shade(Color c, double f) => Color.FromRgb((byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f));
    static byte Lift(byte v) => (byte)Math.Min(255, v + (255 - v) / 2);

    /// <summary>A note: as large as fits in up to four lines, centred.</summary>
    static FormattedText Wrapped(string s, double width, double height, Brush brush)
    {
        double em = width * 0.24;
        while (true)
        {
            var t = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, FaceType, em, brush, 1.0)
            { MaxTextWidth = width, MaxLineCount = 4, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
            if ((t.Height <= height && t.MinWidth <= width) || em < 6) return t;
            em *= 0.9;
        }
    }

    static FormattedText Text(string s, FontFamily family, double em, Brush brush) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), em, brush, 1.0);

    /// <summary>Text at <paramref name="em"/>, shrunk until it fits <paramref name="width"/> (long clock or date strings).</summary>
    static FormattedText FitText(string s, double width, double em, Brush brush)
    {
        while (true)
        {
            var t = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, FaceType, em, brush, 1.0);
            if (t.Width <= width || em < 6) return t;
            em *= 0.9;
        }
    }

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
