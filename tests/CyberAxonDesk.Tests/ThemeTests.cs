using System.IO;
using System.Xml.Linq;

namespace CyberAxonDesk.Tests;

/// <summary>
/// Popups (menus, tooltips) inherit the font of the control they open from. The title-bar buttons use the icon font,
/// so the language menu showed only boxes until the theme gave menus and tooltips their own font.
/// Read from Theme.xaml as XML: loading it as WPF resources needs a running Application.
/// </summary>
public class ThemeTests
{
    static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    static string? FontSetter(string targetType)
    {
        var theme = XDocument.Load(Path.Combine(TestPaths.RepoRoot(), "CyberAxonDesk", "Theme.xaml"));
        var style = theme.Descendants(Wpf + "Style").Single(s => (string?)s.Attribute("TargetType") == targetType && s.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key") == null);
        return style.Elements(Wpf + "Setter").Where(s => (string?)s.Attribute("Property") == "FontFamily").Select(s => (string?)s.Attribute("Value")).SingleOrDefault();
    }

    [Theory]
    [InlineData("ContextMenu")]
    [InlineData("ToolTip")]
    public void Menus_and_tooltips_set_the_text_font_not_the_icon_font(string control)
    {
        Assert.Equal("{StaticResource Body}", FontSetter(control));
    }
}

static class TestPaths
{
    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repository root (CLAUDE.md) not found");
    }
}
