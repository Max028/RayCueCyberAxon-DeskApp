using System.IO;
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
        var v = new Version(1, 0, 0);
        Assert.True(WhatsNewWindow.ShouldShow("", v));       // settings from 0.6: updated
        Assert.True(WhatsNewWindow.ShouldShow("0.9.8", v));
        Assert.False(WhatsNewWindow.ShouldShow("1.0.0", v)); // already seen
        Assert.False(WhatsNewWindow.ShouldShow("1.0.0", new Version(1, 0, 1))); // nothing noted after 1.0.0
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

/// <summary>The 0.9.6 additions: key look, icon library, system, note, weather and microphone keys.</summary>
public class LookAndLiveTests
{
    static KeyConfig Key(string kind, params (string, string)[] args) => new() { Kind = kind, Args = args.ToDictionary(a => a.Item1, a => a.Item2) };

    [Fact]
    public void Every_library_icon_exists_in_Segoe_Fluent_Icons()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", "SegoeIcons.ttf");
        if (!File.Exists(path)) return;
        var font = new System.Windows.Media.GlyphTypeface(new Uri(path));
        Assert.All(IconLibrary.All, g => Assert.True(font.CharacterToGlyphMap.ContainsKey(g[0]), $"U+{(int)g[0]:X4} missing"));
        Assert.Equal(IconLibrary.All.Count(), IconLibrary.All.Distinct().Count());
    }

    [Fact]
    public void Colours_are_read_only_as_hash_and_six_hex_digits()
    {
        Assert.Equal(System.Windows.Media.Color.FromRgb(0x15, 0x65, 0xC0), KeyRenderer.ParseColor("#1565C0"));
        Assert.Null(KeyRenderer.ParseColor("1565C0"));
        Assert.Null(KeyRenderer.ParseColor("#12345"));
        Assert.Null(KeyRenderer.ParseColor("#GGGGGG"));
        Assert.Null(KeyRenderer.ParseColor(null));
    }

    [Fact]
    public void A_key_with_a_look_is_drawn_and_copied_with_it()
    {
        var key = new KeyConfig { Kind = "media.next", Background = "#ECEFF1", TextColor = "#C62828", TextSize = "large", Glyph = "\uE774", Title = "Go" };
        Assert.NotNull(KeyRenderer.DeviceImage(key));
        var copy = key.Clone();
        Assert.Equal(("#ECEFF1", "#C62828", "large", "\uE774"), (copy.Background, copy.TextColor, copy.TextSize, copy.Glyph));
    }

    [Fact]
    public void Reminders_come_daily_or_once_and_never_in_the_past()
    {
        var at = new DateTime(2026, 12, 5, 10, 0, 0);
        Assert.Equal(new DateTime(2026, 12, 5, 18, 30, 0), LiveKeys.NextReminder("18:30", at));
        Assert.Equal(new DateTime(2026, 12, 6, 9, 0, 0), LiveKeys.NextReminder("9:00", at));
        Assert.Equal(new DateTime(2027, 1, 1, 8, 0, 0), LiveKeys.NextReminder("2027-01-01 08:00", at));
        Assert.Null(LiveKeys.NextReminder("2026-01-01 08:00", at));
        Assert.Null(LiveKeys.NextReminder("", at));
        Assert.Null(LiveKeys.NextReminder("25:00", at));
    }

    [Fact]
    public void A_note_rings_at_its_time_once_and_stops_at_a_tap()
    {
        var live = new LiveKeys();
        var note = Key("live.note", ("text", "Call"), ("time", "18:30"));
        var t0 = new DateTime(2026, 12, 5, 19, 0, 0); // set up after today's 18:30: no ring now
        Assert.Equal(FaceTone.Normal, live.Face(note, t0, 0, 1)!.Tone);
        Assert.Empty(live.TakeDue());
        var tomorrow = new DateTime(2026, 12, 6, 18, 31, 0);
        Assert.Equal(FaceTone.Alert, live.Face(note, tomorrow, 0, 1)!.Tone);
        Assert.Single(live.TakeDue());
        Assert.Equal(FaceTone.Alert, live.Face(note, tomorrow.AddMinutes(5), 0, 1)!.Tone); // keeps ringing
        Assert.Empty(live.TakeDue());                                                      // announced once
        live.Tap(note, tomorrow.AddMinutes(6));
        Assert.Equal(FaceTone.Normal, live.Face(note, tomorrow.AddMinutes(7), 0, 1)!.Tone);
        Assert.Equal(FaceTone.Alert, live.Face(note, tomorrow.AddDays(1), 0, 1)!.Tone);    // and again the next day
    }

    [Fact]
    public void System_weather_and_microphone_faces()
    {
        var live = new LiveKeys { System = new SystemReading(37.4, 91, null), MicMuted = true };
        Assert.Equal(new KeyFace("37%", "CPU"), live.Face(Key("live.system", ("show", "cpu")), DateTime.Now, 0, 1));
        Assert.Equal(FaceTone.Alert, live.Face(Key("live.system", ("show", "ram")), DateTime.Now, 0, 1)!.Tone);
        Assert.Equal("--", live.Face(Key("live.system", ("show", "temp")), DateTime.Now, 0, 1)!.Text);
        Assert.Equal("\uF781", live.Face(Key("audio.mic"), DateTime.Now, 0, 1)!.Glyph);
        live.MicMuted = false;
        Assert.Null(live.Face(Key("audio.mic"), DateTime.Now, 0, 1)); // normal icon while on
        var weather = Key("live.weather", ("city", "Roma"), ("units", "c"));
        Assert.Equal("…", live.Face(weather, DateTime.Now, 0, 1)!.Text);
        live.Weather[LiveKeys.WeatherKey(weather)] = new WeatherReading(11.2, 0);
        Assert.Equal(new KeyFace("11°", L.WeatherClear.ToUpper()), live.Face(weather, DateTime.Now, 0, 1));
        Assert.Equal(L.WeatherStorm, Weather.Describe(95));
    }

    /// <summary>Reads the real counters: memory use always, CPU from the second sample (no device, no network).</summary>
    [Fact]
    public void System_stats_read_this_pc()
    {
        using var stats = new SystemStats();
        Thread.Sleep(1100);
        var r = stats.Read();
        Assert.InRange(r.Ram!.Value, 1, 100);
        Assert.InRange(r.Cpu!.Value, 0, 100);
    }
}

/// <summary>The 0.9.7 additions: idle screen-off setting, OBS on/off states, now playing.</summary>
public class ObsAndMediaTests(Xunit.Abstractions.ITestOutputHelper output)
{
    static KeyConfig Key(string kind, params (string, string)[] args) => new() { Kind = kind, Args = args.ToDictionary(a => a.Item1, a => a.Item2) };

    [Fact]
    public void Obs_toggle_keys_ask_for_their_state_and_show_it()
    {
        var ids = new Dictionary<string, int>();
        var source = Key("obs.source", ("scene", "Main"), ("source", "Cam"));
        Assert.Equal("GetSceneItemId", LiveKeys.ObsStateQuery(source, ids)!.Value.Type); // the id first
        ids["source|Main|Cam"] = 7;
        var q = LiveKeys.ObsStateQuery(source, ids)!.Value;
        Assert.Equal(("GetSceneItemEnabled", "sceneItemEnabled", 7), (q.Type, q.Field, (int)q.Data!["sceneItemId"]!));
        Assert.Null(LiveKeys.ObsStateQuery(Key("obs.source", ("scene", "Main")), ids)); // not set up: nothing to ask
        Assert.True(LiveKeys.NeedsObs(Key("obs.studiomode")));

        var live = new LiveKeys();
        Assert.Null(live.Face(source, DateTime.Now, 0, 1));           // unknown: the normal key
        live.ObsStates["source|Main|Cam"] = true;
        Assert.Equal(FaceTone.Running, live.Face(source, DateTime.Now, 0, 1)!.Tone);
        live.ObsStates["mute|Mic"] = true;
        Assert.Equal(FaceTone.Alert, live.Face(Key("obs.mute", ("input", "Mic")), DateTime.Now, 0, 1)!.Tone);
    }

    [Fact]
    public void Now_playing_shows_the_track_and_dims_when_paused()
    {
        var live = new LiveKeys();
        var key = Key("live.nowplaying");
        Assert.Null(live.Face(key, DateTime.Now, 0, 1));
        live.Track = new Track("Song", "Band", true, null);
        Assert.Equal(new KeyFace("Song", "Band", FaceTone.Running) { Wrap = true }, live.Face(key, DateTime.Now, 0, 1));
        live.Track = live.Track with { Playing = false };
        Assert.Equal(FaceTone.Normal, live.Face(key, DateTime.Now, 0, 1)!.Tone);
    }

    /// <summary>Calls Windows' real media session (WinRT by hand): it must answer, a track or null, without throwing.</summary>
    [Fact]
    public async Task Now_playing_reads_windows_without_failing()
    {
        var track = await NowPlaying.Current();
        output.WriteLine(track == null ? "nothing playing" : $"{track.Title} — {track.Artist} ({(track.Playing ? "playing" : "paused")}, cover {(track.Cover != null ? "yes" : "no")})");
    }

    [Fact]
    public void Idle_screen_off_keeps_only_offered_values()
    {
        Assert.Contains(0, AppSettings.DarkAfterChoices);
        Assert.All(AppSettings.DarkAfterChoices, m => Assert.InRange(m, 0, 60));
    }
}

/// <summary>The 0.9.8 additions: Discord links, long-press time, night brightness, profiles, themes.</summary>
public class SettingsAndProfilesTests
{
    [Theory]
    [InlineData("https://discord.com/channels/123/456", "discord://-/channels/123/456")]
    [InlineData("https://discord.com/channels/@me/789", "discord://-/channels/@me/789")]
    [InlineData("https://canary.discord.com/channels/1/2/3", "discord://-/channels/1/2/3")]
    public void Discord_channel_links_become_app_links(string link, string expected) => Assert.Equal(expected, ActionRunner.DiscordLink(link));

    [Theory]
    [InlineData("https://evil.example/channels/1/2;calc")]
    [InlineData("not a link")]
    public void Anything_else_is_refused_or_reduced_to_numbers(string link)
    {
        try { Assert.Matches(@"^discord://-/channels/(@me|\d+)/\d+(/\d+)?$", ActionRunner.DiscordLink(link)); }
        catch (FormatException) { }
    }

    [Fact]
    public void Long_press_accepts_only_the_offered_times()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(700), Device.TouchTracker.Allowed(700));
        Assert.Equal(Device.TouchTracker.DefaultLongPress, Device.TouchTracker.Allowed(5));
        Assert.Equal(Device.TouchTracker.DefaultLongPress, Device.TouchTracker.Allowed(100_000));
        var t = new Device.TouchTracker { LongPress = TimeSpan.FromMilliseconds(1000) };
        var at = new DateTime(2026, 12, 5, 12, 0, 0);
        t.Feed(3, 1, true, at);
        Assert.False(t.Feed(3, 0, true, at.AddMilliseconds(700))!.Value.Long); // 0.7 s is short when 1 s is chosen
    }

    [Fact]
    public void Night_hours_wrap_around_midnight()
    {
        TimeSpan T(int h, int m = 0) => new(h, m, 0);
        Assert.True(AppSettings.InWindow(T(23), T(22), T(7)));
        Assert.True(AppSettings.InWindow(T(3), T(22), T(7)));
        Assert.False(AppSettings.InWindow(T(7), T(22), T(7)));
        Assert.False(AppSettings.InWindow(T(12), T(22), T(7)));
        Assert.True(AppSettings.InWindow(T(14), T(13), T(15)));
        Assert.False(AppSettings.InWindow(T(14), T(15), T(15)));
        Assert.Null(AppSettings.ParseTime("25:00"));
        Assert.Equal(T(7, 5), AppSettings.ParseTime(" 7:05 "));
        var s = new AppSettings { NightDimming = false };
        Assert.False(s.IsNight(new DateTime(2026, 12, 5, 23, 0, 0))); // off: never night
    }

    [Fact]
    public void Profiles_are_created_copied_found_and_deleted()
    {
        var main = Profile.Load("");
        var copy = Profile.Create("Test copy", main);
        try
        {
            Assert.True(Profile.IsValidId(copy.Id) && copy.Id.Length == 12);
            Assert.Equal(main.Pages.Count, copy.Pages.Count);
            Assert.All(copy.Pages, p => Assert.Null(p.App));
            Assert.Contains(Profile.All(), p => p.Id == copy.Id && p.Name == "Test copy");
            Assert.Equal("Test copy", Profile.Load(copy.Id).Name);
        }
        finally { copy.Delete(); }
        Assert.DoesNotContain(Profile.All(), p => p.Id == copy.Id);
        Assert.Equal("", Profile.Load(copy.Id).Id); // gone: the main profile instead
        Assert.False(Profile.IsValidId("..\evil"));
    }

    [Fact]
    public void Themes_fall_back_to_a_known_one()
    {
        Assert.Equal("dark", Themes.Effective("purple"));
        Assert.Equal("light", Themes.Effective("light"));
        Assert.Equal(Themes.GlassSupported ? "glassdark" : "dark", Themes.Effective("glassdark"));
    }
}

public class WhatsNewTests
{
    [Fact]
    public void Notes_cover_every_version_since_the_last_one_seen()
    {
        var current = new Version(1, 0, 0);
        int all = L.NotedVersions.Sum(v => L.NotesFor(Version.Parse(v)).Count);
        Assert.Equal(all, L.NotesSince("0.9.5", current).Count);       // from the last published version: everything
        Assert.Equal(all, L.NotesSince("", current).Count);            // settings from before notes existed
        Assert.Equal(L.NotesFor(current), L.NotesSince("0.9.8", current)); // one step: only the newest
        Assert.Empty(L.NotesSince("1.0.0", current));
        Assert.Equal(L.NotesFor(current)[0], L.NotesSince("0.9.5", current)[0]); // newest first
    }
}
