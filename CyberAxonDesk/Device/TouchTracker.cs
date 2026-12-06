namespace CyberAxonDesk.Device;

/// <summary>A tap on key 0-11; Long when the finger stayed down at least the tracker's <see cref="TouchTracker.LongPress"/>.</summary>
public readonly record struct KeyTap(int Key, bool Long);

/// <summary>
/// Turns the D3's touch reports into taps. A tap is "finger down" (01) then "finger up" (00) on the same key with no
/// "moving" (02) between. A swipe sends 01, several 02, no 00, then the screen it switched to; it must never run an
/// action (seen on the D3: swiping from a key ran that key until this rule). A long press is a tap with more time
/// between down and up: the D3 sends nothing while the finger rests. See docs/protocol.md.
/// </summary>
public sealed class TouchTracker
{
    public static readonly TimeSpan DefaultLongPress = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The long-press times offered in Settings. All are below the 15 s guard of hold-to-repeat and none needs to agree
    /// with its 400 ms start: a key repeats only when its hold action repeats, and then the tap that ends it is dropped.
    /// </summary>
    public static readonly int[] LongPressChoices = [300, 400, 500, 700, 1000];

    /// <summary>One of <see cref="LongPressChoices"/> (ms); anything else falls back to the default.</summary>
    public static TimeSpan Allowed(int ms) => LongPressChoices.Contains(ms) ? TimeSpan.FromMilliseconds(ms) : DefaultLongPress;

    public TimeSpan LongPress { get; set; } = DefaultLongPress;

    int _key = -1;
    bool _moved;
    DateTime _downAt;

    /// <summary>Feeds one key report (key 1-12, state 01/02/00) received at <paramref name="at"/>. Returns a tap, or null.</summary>
    public KeyTap? Feed(int key, int state, bool keysOnScreen, DateTime at)
    {
        int index = key - 1;
        switch (state)
        {
            case 1: _key = index; _moved = false; _downAt = at; return null;
            case 2: _moved = true; return null;
            case 0:
                bool tap = index == _key && !_moved && keysOnScreen;
                _key = -1;
                return tap ? new KeyTap(index, at - _downAt >= LongPress) : null;
            default: return null;
        }
    }

    /// <summary>The screen changed (a swipe ended): forget the finger.</summary>
    public void Reset() => _key = -1;
}
