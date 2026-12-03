using CyberAxonDesk.Keys;

namespace CyberAxonDesk.Tests;

public class LiveKeysTests
{
    static readonly DateTime T0 = new(2026, 12, 2, 21, 5, 9);
    static KeyConfig Key(string kind, params (string, string)[] args) => new() { Kind = kind, Args = args.ToDictionary(a => a.Item1, a => a.Item2) };

    [Fact]
    public void Clock_shows_hours_and_minutes_and_changes_once_a_minute()
    {
        var live = new LiveKeys();
        var clock = Key("live.clock", ("format", "time"));
        Assert.Equal("21:05", live.Face(clock, T0, 0, 1)!.Text);
        Assert.Equal(live.Face(clock, T0, 0, 1), live.Face(clock, T0.AddSeconds(30), 0, 1)); // same face: nothing re-sent
        Assert.NotEqual(live.Face(clock, T0, 0, 1), live.Face(clock, T0.AddMinutes(1), 0, 1));
    }

    [Fact]
    public void Stopwatch_runs_pauses_and_resets_with_a_long_press()
    {
        var live = new LiveKeys();
        var sw = Key("live.stopwatch");
        Assert.Equal("00:00", live.Face(sw, T0, 0, 1)!.Text);
        live.Tap(sw, T0);
        Assert.Equal(new KeyFace("01:05", null, FaceTone.Running), live.Face(sw, T0.AddSeconds(65), 0, 1));
        live.Tap(sw, T0.AddSeconds(65)); // pause
        Assert.Equal(new KeyFace("01:05", null, FaceTone.Normal), live.Face(sw, T0.AddSeconds(500), 0, 1));
        Assert.True(live.OnLongPress(sw));
        Assert.Equal("00:00", live.Face(sw, T0.AddSeconds(600), 0, 1)!.Text);
    }

    [Fact]
    public void Timer_counts_down_rings_once_and_restarts_on_the_next_tap()
    {
        var live = new LiveKeys();
        var timer = Key("live.timer", ("minutes", "2"));
        live.Tap(timer, T0);
        Assert.Equal("01:30", live.Face(timer, T0.AddSeconds(30), 0, 1)!.Text);
        Assert.Empty(live.TakeFinished());

        Assert.Equal(new KeyFace("00:00", null, FaceTone.Alert), live.Face(timer, T0.AddMinutes(2), 0, 1));
        Assert.Single(live.TakeFinished());
        live.Face(timer, T0.AddMinutes(3), 0, 1);
        Assert.Empty(live.TakeFinished()); // rang once only

        live.Tap(timer, T0.AddMinutes(4));
        Assert.Equal("02:00", live.Face(timer, T0.AddMinutes(4), 0, 1)!.Text);
    }

    [Fact]
    public void Timer_minutes_are_kept_in_range()
    {
        Assert.Equal(5, LiveKeys.TimerMinutes(Key("live.timer")));
        Assert.Equal(1, LiveKeys.TimerMinutes(Key("live.timer", ("minutes", "0"))));
        Assert.Equal(999, LiveKeys.TimerMinutes(Key("live.timer", ("minutes", "5000"))));
    }

    [Fact]
    public void Obs_keys_show_their_icon_until_obs_reports_an_active_output()
    {
        var live = new LiveKeys();
        var rec = Key("obs.record");
        Assert.Null(live.Face(rec, T0, 0, 1));
        live.ObsRecording = TimeSpan.FromSeconds(75);
        Assert.Equal(new KeyFace("REC", "01:15", FaceTone.Alert), live.Face(rec, T0, 0, 1));
        live.ObsRecordPaused = true;
        Assert.Equal("II", live.Face(rec, T0, 0, 1)!.Text);
    }

    [Fact]
    public void Page_key_shows_the_page_out_of_the_total()
    {
        Assert.Equal(new KeyFace("3", "/ 4"), new LiveKeys().Face(Key("live.page"), T0, 2, 4));
    }
}
