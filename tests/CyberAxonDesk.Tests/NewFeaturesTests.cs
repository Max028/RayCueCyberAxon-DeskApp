using CyberAxonDesk.Keys;

namespace CyberAxonDesk.Tests;

/// <summary>The 0.9.5 additions: world time, countdown, page copies, the open-app shortcut, What's new, new actions.</summary>
public class NewFeaturesTests
{
    static KeyConfig Key(string kind, params (string, string)[] args) => new() { Kind = kind, Args = args.ToDictionary(a => a.Item1, a => a.Item2) };

    [Fact]
    public void Every_world_time_city_is_a_time_zone_Windows_knows()
    {
        foreach (var zone in LiveKeys.WorldZones) Assert.NotNull(TimeZoneInfo.FindSystemTimeZoneById(zone.Value));
        Assert.Contains(LiveKeys.WorldZones, z => z.Value == ActionCatalog.Find("live.worldclock")!.Params[0].Default);
    }

    [Fact]
    public void World_time_shows_the_time_there_and_the_city()
    {
        var now = new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Local);
        var face = new LiveKeys().Face(Key("live.worldclock", ("zone", "Tokyo Standard Time")), now, 0, 1)!;
        var tokyo = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time"));
        Assert.Equal(tokyo.ToString("HH:mm"), face.Text);
        Assert.Equal("TOKYO", face.Sub);
    }

    [Fact]
    public void Countdown_shows_days_then_time_then_done()
    {
        var live = new LiveKeys();
        var key = Key("live.countdown", ("date", "2027-01-01"));
        Assert.Equal(new KeyFace("29", L.Days), live.Face(key, new DateTime(2026, 12, 3, 9, 0, 0), 0, 1));
        Assert.Equal(new KeyFace("2", L.Days), live.Face(key, new DateTime(2026, 12, 30, 23, 0, 0), 0, 1));
        Assert.Equal(new KeyFace("2:30", null, FaceTone.Running), live.Face(key, new DateTime(2026, 12, 31, 21, 30, 0), 0, 1));
        Assert.Equal(FaceTone.Alert, live.Face(key, new DateTime(2027, 1, 1, 0, 0, 1), 0, 1)!.Tone);
        Assert.Equal(new DateTime(2027, 1, 1, 18, 30, 0), LiveKeys.CountdownTarget(Key("live.countdown", ("date", " 2027-01-01 18:30 "))));
        Assert.Null(LiveKeys.CountdownTarget(Key("live.countdown", ("date", "domani"))));
        Assert.Equal(FaceTone.Alert, live.Face(Key("live.countdown"), DateTime.Now, 0, 1)!.Tone); // no date yet: says so
    }

    [Fact]
    public void A_duplicated_page_has_its_own_keys_and_no_program_link()
    {
        var page = new KeyPage { App = "obs64.exe" };
        page.Keys[2] = Key("win.web", ("url", "example.com"));
        var profile = new Profile { Pages = [page, new KeyPage()] };
        Assert.Equal(1, profile.DuplicatePage(0));
        var copy = profile.Pages[1];
        Assert.Equal(3, profile.Pages.Count);
        Assert.Null(copy.App);
        Assert.NotSame(page.Keys[2], copy.Keys[2]);
        copy.Keys[2]!.Args["url"] = "other.com";
        Assert.Equal("example.com", page.Keys[2]!.Arg("url"));
    }

    [Fact]
    public void Pages_move_one_place_and_stop_at_the_ends()
    {
        KeyPage a = new(), b = new(), c = new();
        var profile = new Profile { Pages = [a, b, c] };
        Assert.Equal(0, profile.MovePage(0, -1));
        Assert.Equal(1, profile.MovePage(0, +1));
        Assert.Equal([b, a, c], profile.Pages);
        Assert.Equal(2, profile.MovePage(2, +1));
    }

    [Theory]
    [InlineData("Ctrl+Alt+D", true)]
    [InlineData("Win+Shift+F5", true)]
    [InlineData("Alt+F12", true)]
    [InlineData("D", false)]            // no modifier: would swallow a letter everywhere
    [InlineData("Shift+D", false)]      // that is how capitals are typed
    [InlineData("Ctrl+Alt", false)]     // modifiers only
    [InlineData("Ctrl+A+B", false)]     // two keys
    [InlineData("Ctrl+Nonsense", false)]
    public void Open_app_shortcut_needs_a_modifier_and_one_key(string text, bool valid) =>
        Assert.Equal(valid, GlobalHotkey.TryParse(text, out _, out _));

    [Fact]
    public void Whats_new_shows_once_after_an_update_only()
    {
        var v = new Version(0, 9, 5);
        Assert.True(WhatsNewWindow.ShouldShow("", v));       // settings from 0.6: updated
        Assert.True(WhatsNewWindow.ShouldShow("0.6.0", v));
        Assert.False(WhatsNewWindow.ShouldShow("0.9.5", v)); // already seen
        Assert.False(WhatsNewWindow.ShouldShow("0.6.0", new Version(9, 9, 9))); // no notes for that version
    }

    [Fact]
    public void New_actions_repeat_or_act_while_held_as_intended()
    {
        Assert.NotNull(ActionCatalog.RepeatWhileHeld(Key("device.brightnessup")));
        Assert.NotNull(ActionCatalog.RepeatWhileHeld(Key("audio.appdown")));
        Assert.Null(ActionCatalog.RepeatWhileHeld(Key("audio.appmute")));
        Assert.True(ActionCatalog.Find("discord.ptt")!.WhileHeld);
        Assert.True(ActionCatalog.Find("flow.carousel")!.IsContainer);
        Assert.Equal([NativeInput.VK_CONTROL, NativeInput.VK_SHIFT, (ushort)0x7A], NativeInput.ShortcutKeys("Ctrl+Shift+F11"));
        Assert.Null(ActionRunner.PressWhileHeld(Key("discord.mute", ("keys", "Ctrl+M")))); // not a hold action: nothing pressed
        Assert.Equal("Spotify", AppVolume.ProcessName(@"C:\Users\x\AppData\Roaming\Spotify\Spotify.exe"));
    }

    /// <summary>Walks the real audio sessions (COM declarations right) without changing any: no program has this name.</summary>
    [Fact]
    public void Program_volume_finds_no_session_for_a_program_that_is_not_playing()
    {
        Assert.Null(AppVolume.ToggleMute("NoSuchProgram-CyberAxonTest"));
        Assert.Null(AppVolume.Change("NoSuchProgram-CyberAxonTest", 0.05f));
    }

    [Fact]
    public void Every_action_has_a_glyph_and_a_name()
    {
        foreach (var a in ActionCatalog.Categories.SelectMany(c => c.Actions))
        {
            Assert.False(string.IsNullOrEmpty(a.Name), a.Id);
            Assert.False(string.IsNullOrEmpty(a.Glyph), a.Id);
        }
    }
}
