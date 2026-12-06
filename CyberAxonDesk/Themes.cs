using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace CyberAxonDesk;

/// <summary>
/// The app's looks: the dark one of Theme.xaml, a soft light one (grey-green, never pure white), and "glass" versions of
/// both, where Windows 11 blurs what is behind the window (its acrylic backdrop) through semi-transparent panels, like
/// the D3's clear case. The palette is set before the first window opens (the styles read it once), so a change applies
/// after a restart. The parts that stand for the D3 itself (its screen, the key pictures) stay dark in every theme.
/// </summary>
public static class Themes
{
    public static readonly string[] Names = ["dark", "light", "glassdark", "glasslight"];

    /// <summary>The theme in use since the app started (what Apply chose).</summary>
    public static string Current { get; private set; } = "dark";

    public static bool IsGlass(string theme) => theme.StartsWith("glass", StringComparison.Ordinal);
    public static bool IsLight(string theme) => theme.EndsWith("light", StringComparison.Ordinal);

    /// <summary>Windows 11 22H2 (build 22621) and later draw the acrylic backdrop; older ones get the solid theme.</summary>
    public static bool GlassSupported => Environment.OSVersion.Version.Build >= 22621;

    /// <summary>The theme actually used: a glass theme falls back to its solid one where Windows cannot draw it.</summary>
    public static string Effective(string theme) =>
        !Names.Contains(theme) ? "dark" : IsGlass(theme) && !GlassSupported ? (IsLight(theme) ? "light" : "dark") : theme;

    // Light: grey-green paper, dark green-black text, a deeper green that reads on a light ground.
    static readonly Dictionary<string, string> Light = new()
    {
        ["Bg"] = "#D9E0DC", ["Panel"] = "#E4EAE6", ["Raised"] = "#ECF1EE", ["Hover"] = "#DCE4DF", ["Line"] = "#C3CDC7",
        ["LineStrong"] = "#A9B6AF", ["Text"] = "#16201B", ["Muted"] = "#4A5850", ["Faint"] = "#76847C", ["Accent"] = "#0A9446",
        ["AccentHover"] = "#0BAA51", ["AccentSoft"] = "#1F0A9446", ["Neon"] = "#0B8F44", ["NeonSoft"] = "#260B8F44", ["Mint"] = "#0B6B36",
        ["Green"] = "#0A9446", ["GreenDim"] = "#6FB78D", ["GreenSoft"] = "#1A0A9446", ["Track"] = "#C2CCC6", ["Warn"] = "#A85F00",
        ["WarnSoft"] = "#26A85F00", ["Danger"] = "#C2383D", ["CaptionHover"] = "#CFD8D3",
        ["Field"] = "#D9E0DC", ["Inset"] = "#ECF1EE",
        ["Screen"] = "#7D8A83", ["SlotMark"] = "#DDE4E0", // the D3's screen: dark like the keys on it, but slate instead of a black hole in a light window
    };

    // Glass: see-through grounds and panels, edged with a thin light line like a pane of glass; text stays opaque, text
    // boxes nearly so. Raised and Hover stay solid: menus and tooltips are windows of their own, with nothing blurred
    // behind them.
    static readonly Dictionary<string, string> GlassDark = new()
    {
        ["Bg"] = "#40030505", ["Panel"] = "#59080B0D", ["Line"] = "#26FFFFFF", ["LineStrong"] = "#40FFFFFF",
        ["Field"] = "#B3030505", ["Inset"] = "#660A0E10", ["Screen"] = "#80000000",
        ["Muted"] = "#B8C4BD", ["Faint"] = "#85928B", // a step lighter: hints sit on a see-through ground
    };

    static readonly Dictionary<string, string> GlassLight = new()
    {
        ["Bg"] = "#40D9E0DC", ["Panel"] = "#66E4EAE6", ["Line"] = "#4DFFFFFF", ["LineStrong"] = "#8CFFFFFF",
        ["Field"] = "#CCECF1EE", ["Inset"] = "#80F2F5F3", ["Screen"] = "#2E101412", ["SlotMark"] = "#56635B",
        ["Muted"] = "#36423C", ["Faint"] = "#56635B", // a step darker, for the same reason
    };

    /// <summary>
    /// Loads the app's resources for <paramref name="theme"/>: Palette.xaml with this theme's colours, then Theme.xaml,
    /// whose styles take their colours as it loads (so the palette must be final first: changing it afterwards reached
    /// only part of the window, seen while building the light theme). Call once, before any window.
    /// </summary>
    public static void Load(Application app, string theme)
    {
        var palette = new ResourceDictionary { Source = new Uri("pack://application:,,,/Palette.xaml") };
        Apply(palette, theme);
        app.Resources.MergedDictionaries.Add(palette);
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Theme.xaml") });
    }

    /// <summary>Replaces the dark colours in <paramref name="resources"/> (the palette dictionary) with the theme's.</summary>
    static void Apply(ResourceDictionary resources, string theme)
    {
        theme = Current = Effective(theme);
        if (IsLight(theme)) Set(resources, Light);
        if (theme == "glassdark") Set(resources, GlassDark);
        if (theme == "glasslight") Set(resources, GlassLight);

        if (IsLight(theme))
        {
            Stops(resources, "PanelFill", theme == "glasslight" ? "#8CF5F8F6" : "#EEF2EF", theme == "glasslight" ? "#59E2E8E4" : "#E2E8E4");
            Stops(resources, "BrandFill", "#0B8F44", "#0B5E31");
            Stops(resources, "Backdrop", "#260A9446", "#0A0A9446", "#000A9446");
            if (resources["NeonGlow"] is System.Windows.Media.Effects.DropShadowEffect glow)
            {
                var g = glow.Clone();
                g.Color = C("#0B8F44");
                g.Opacity = 0.35;
                resources["NeonGlow"] = g;
            }
        }
        else if (theme == "glassdark")
        {
            Stops(resources, "PanelFill", "#59182024", "#33060809"); // a little lighter at the top, like light on glass
        }
    }

    /// <summary>A copy of Palette.xaml's gradient under the same key, with new colours (top level wins over the merged one).</summary>
    static void Stops(ResourceDictionary resources, string key, params string[] colours)
    {
        if (resources[key] is not GradientBrush original || original.GradientStops.Count != colours.Length) return;
        var b = original.Clone();
        for (int i = 0; i < colours.Length; i++) b.GradientStops[i].Color = C(colours[i]);
        resources[key] = b;
    }

    /// <summary>For a glass theme: asks Windows to blur what is behind the window. Call from the window's constructor.</summary>
    public static void AttachGlass(Window window)
    {
        var theme = Current;
        if (!IsGlass(theme)) return;
        if (WindowChrome.GetWindowChrome(window) is { } chrome)
        {
            chrome.GlassFrameThickness = new Thickness(-1);
            chrome.UseAeroCaptionButtons = false; // the app draws its own minimise, maximise and close
        }
        window.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (HwndSource.FromHwnd(hwnd) is { } source) source.CompositionTarget.BackgroundColor = Colors.Transparent;
            int dark = IsLight(theme) ? 0 : 1, acrylic = 3; // DWMSBT_TRANSIENTWINDOW: the blurred "acrylic" backdrop
            DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref dark, sizeof(int));
            DwmSetWindowAttribute(hwnd, 38 /* DWMWA_SYSTEMBACKDROP_TYPE */, ref acrylic, sizeof(int));
            // With the frame extended over the whole window, Windows also draws its own minimise, maximise and close over
            // the app's (seen 2026-12-06, faint glyphs on top of the app's buttons). Without a system menu it draws none;
            // the minimise and maximise styles stay, so the taskbar and Win+arrows still work.
            const int GWL_STYLE = -16;
            const long WS_SYSMENU = 0x00080000;
            SetWindowLongPtr(hwnd, GWL_STYLE, (IntPtr)((long)GetWindowLongPtr(hwnd, GWL_STYLE) & ~WS_SYSMENU));
        };
    }

    static void Set(ResourceDictionary resources, Dictionary<string, string> palette)
    {
        foreach (var (key, hex) in palette) resources[key] = new SolidColorBrush(C(hex));
    }

    static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
}
