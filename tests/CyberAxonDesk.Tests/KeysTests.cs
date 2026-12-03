using System.IO;
using System.Windows.Media;
using CyberAxonDesk.Keys;

namespace CyberAxonDesk.Tests;

public class ObsClientTests
{
    /// <summary>The worked example of obs-websocket's protocol document (Creating an authentication string).</summary>
    [Fact]
    public void Password_answer_matches_the_protocol_example()
    {
        var answer = ObsClient.Answer("supersecretpassword", "lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI=", "+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=");
        Assert.Equal("1Ct943GAT+6YQUUX47Ia/ncufilbe6+oD6lY+5kaCu4=", answer);
    }
}

public class SecretTests
{
    [Fact]
    public void A_password_comes_back_unchanged_and_is_never_stored_in_clear()
    {
        const string password = "prova-123 àè €";
        var stored = Secret.Protect(password);
        Assert.StartsWith("dpapi:", stored);
        Assert.DoesNotContain("prova", stored);
        Assert.Equal(password, Secret.Unprotect(stored));
    }

    [Fact]
    public void Empty_and_unknown_values_read_as_empty()
    {
        Assert.Equal("", Secret.Protect(""));
        Assert.Equal("", Secret.Unprotect(""));
        Assert.Equal("", Secret.Unprotect("plain text from an old profile"));
    }
}

public class ActionCatalogTests
{
    static IEnumerable<ActionDef> All => ActionCatalog.Categories.SelectMany(c => c.Actions);

    [Fact]
    public void Action_ids_are_unique_and_belong_to_their_group()
    {
        Assert.Equal(All.Count(), All.Select(a => a.Id).Distinct().Count());
        foreach (var c in ActionCatalog.Categories) Assert.All(c.Actions, a => Assert.Equal(c.Id, a.Category));
    }

    /// <summary>A code point the font lacks shows as an empty box (it happened to the "Windows and tools" group).</summary>
    [Fact]
    public void Every_icon_exists_in_Segoe_Fluent_Icons()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", "SegoeIcons.ttf");
        if (!File.Exists(path)) return; // Windows 10 without the font: the app falls back to Segoe MDL2 Assets
        var font = new GlyphTypeface(new Uri(path));
        var glyphs = ActionCatalog.Categories.Select(c => (c.Id, c.Glyph)).Concat(All.Select(a => (a.Id, a.Glyph)));
        Assert.All(glyphs, g => Assert.True(g.Glyph.Length == 1 && font.CharacterToGlyphMap.ContainsKey(g.Glyph[0]), $"{g.Id}: U+{(int)g.Glyph[0]:X4} missing"));
    }

    [Fact]
    public void Choice_defaults_are_among_their_options()
    {
        var choices = All.SelectMany(a => a.Params).Where(p => p.Type == ParamType.Choice);
        Assert.All(choices, p =>
        {
            Assert.NotEmpty(p.Options!);
            if (p.Default != null) Assert.Contains(p.Options!, o => o.Value == p.Default);
        });
    }

    /// <summary>Held, only volume and brightness steps repeat: a held "lock", "close program" or "type password" must never run twice.</summary>
    [Fact]
    public void Only_volume_and_brightness_steps_repeat_while_held()
    {
        Assert.Equal(["audio.appdown", "audio.appup", "audio.down", "audio.up", "device.brightnessdown", "device.brightnessup"],
                     All.Where(a => a.Repeats).Select(a => a.Id).Order());
    }

    /// <summary>The case found on the D3: volume up with "volume up" also as its long-press action must repeat.</summary>
    [Fact]
    public void Holding_repeats_the_long_press_action_when_it_repeats_else_the_key_action()
    {
        KeyConfig K(string kind, KeyConfig? hold = null) => new() { Kind = kind, Hold = hold };
        Assert.Equal("audio.up", ActionCatalog.RepeatWhileHeld(K("audio.up"))?.Kind);
        Assert.Equal("audio.up", ActionCatalog.RepeatWhileHeld(K("audio.up", K("audio.up")))?.Kind);
        Assert.Equal("audio.down", ActionCatalog.RepeatWhileHeld(K("media.next", K("audio.down")))?.Kind);
        Assert.Null(ActionCatalog.RepeatWhileHeld(K("audio.up", K("win.lock")))); // its own long press wins, once
        Assert.Null(ActionCatalog.RepeatWhileHeld(K("win.lock")));
    }

    [Fact]
    public void A_new_key_gets_the_defaults_and_containers_get_steps()
    {
        var mouse = ActionCatalog.Find("win.mouse")!.NewKey();
        Assert.Equal("left", mouse.Arg("event"));
        Assert.NotNull(ActionCatalog.Find("flow.multi")!.NewKey().Steps);
        Assert.Null(ActionCatalog.Find("media.next")!.NewKey().Steps);
    }

    /// <summary>Every listed action must be handled by ActionRunner's switch (checked against its source text).</summary>
    [Fact]
    public void Every_action_is_run_by_ActionRunner()
    {
        var source = File.ReadAllText(Path.Combine(TestPaths.RepoRoot(), "CyberAxonDesk", "Keys", "ActionRunner.cs"));
        Assert.All(All, a => Assert.Contains($"case \"{a.Id}\":", source));
    }
}
