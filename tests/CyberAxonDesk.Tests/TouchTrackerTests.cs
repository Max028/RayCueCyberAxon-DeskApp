using CyberAxonDesk.Device;

namespace CyberAxonDesk.Tests;

/// <summary>Only a real tap runs an action: a swipe that starts on a key must never run it (a bug seen on the D3).</summary>
public class TouchTrackerTests
{
    const int Down = 1, Moving = 2, Up = 0;
    static readonly DateTime T0 = new(2026, 12, 2, 12, 0, 0);
    static DateTime After(int ms) => T0.AddMilliseconds(ms);

    [Fact]
    public void Down_then_up_on_the_same_key_is_a_short_tap_on_that_key()
    {
        var t = new TouchTracker();
        Assert.Null(t.Feed(5, Down, true, T0));
        Assert.Equal(new KeyTap(4, Long: false), t.Feed(5, Up, true, After(120))); // keys 1-12 become 0-11
    }

    [Fact]
    public void Held_for_half_a_second_or_more_is_a_long_press()
    {
        var t = new TouchTracker();
        t.Feed(2, Down, true, T0);
        Assert.Equal(new KeyTap(1, Long: true), t.Feed(2, Up, true, After(500)));
        t.Feed(2, Down, true, After(1000));
        Assert.Equal(new KeyTap(1, Long: false), t.Feed(2, Up, true, After(1499)));
    }

    [Fact]
    public void A_swipe_is_never_a_tap()
    {
        var t = new TouchTracker();
        t.Feed(3, Down, true, T0);
        t.Feed(3, Moving, true, After(50));
        t.Feed(3, Moving, true, After(90));
        t.Reset(); // the D3 then reports the screen it switched to
        Assert.Null(t.Feed(3, Up, true, After(900)));
    }

    [Fact]
    public void Moving_before_lifting_cancels_the_tap_even_a_long_one()
    {
        var t = new TouchTracker();
        t.Feed(8, Down, true, T0);
        t.Feed(8, Moving, true, After(300));
        Assert.Null(t.Feed(8, Up, true, After(800)));
    }

    [Fact]
    public void Lifting_on_another_key_is_not_a_tap()
    {
        var t = new TouchTracker();
        t.Feed(1, Down, true, T0);
        Assert.Null(t.Feed(2, Up, true, After(100)));
    }

    [Fact]
    public void No_taps_while_the_screensaver_or_gif_is_on()
    {
        var t = new TouchTracker();
        t.Feed(6, Down, false, T0);
        Assert.Null(t.Feed(6, Up, keysOnScreen: false, After(100)));
    }

    [Fact]
    public void Each_tap_needs_its_own_finger_down()
    {
        var t = new TouchTracker();
        t.Feed(4, Down, true, T0);
        Assert.NotNull(t.Feed(4, Up, true, After(100)));
        Assert.Null(t.Feed(4, Up, true, After(200)));
    }
}
