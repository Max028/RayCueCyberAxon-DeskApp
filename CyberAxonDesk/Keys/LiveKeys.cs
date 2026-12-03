using System.Globalization;

namespace CyberAxonDesk.Keys;

public enum FaceTone { Normal, Running, Alert }

/// <summary>What a live key shows instead of its icon: a main text, an optional small line, a colour.</summary>
public sealed record KeyFace(string Text, string? Sub = null, FaceTone Tone = FaceTone.Normal);

/// <summary>
/// Keys whose picture changes on its own: clock, stopwatch, timer, page number, and OBS recording/streaming while active.
/// The window asks <see cref="Face"/> about once a second and sends a key to the D3 only when its face changed, so a
/// clock costs one key upload a minute (or a second, with seconds shown). Stopwatch and timer state lives here, per key,
/// until the app closes. Pure logic: no device, no UI.
/// </summary>
public sealed class LiveKeys
{
    sealed class Clock
    {
        public TimeSpan Banked;
        public DateTime? Since;
        public bool Rang;
        public TimeSpan Elapsed(DateTime now) => Banked + (Since is { } s ? now - s : TimeSpan.Zero);
    }

    readonly Dictionary<KeyConfig, Clock> _clocks = new(ReferenceEqualityComparer.Instance);
    readonly List<KeyConfig> _finished = [];

    /// <summary>Timers that reached zero since the last call (each reported once), for the window to announce.</summary>
    public List<KeyConfig> TakeFinished()
    {
        var done = _finished.ToList();
        _finished.Clear();
        return done;
    }

    /// <summary>OBS outputs as last polled: null = unknown (OBS closed), else the running time.</summary>
    public TimeSpan? ObsRecording { get; set; }
    public TimeSpan? ObsStreaming { get; set; }
    public bool ObsRecordPaused { get; set; }

    public static bool IsLive(KeyConfig k) => k.Kind is "live.clock" or "live.worldclock" or "live.countdown" or "live.stopwatch" or "live.timer" or "live.page"
                                                       or "obs.record" or "obs.stream";

    /// <summary>World time cities: Windows time zone ids (they follow daylight saving on their own) and a city to show.</summary>
    public static readonly IReadOnlyList<ChoiceOption> WorldZones =
    [
        new("Hawaiian Standard Time", "Honolulu"), new("Pacific Standard Time", "Los Angeles"), new("Mountain Standard Time", "Denver"),
        new("Central Standard Time", "Chicago"), new("Eastern Standard Time", "New York"), new("E. South America Standard Time", L.CitySaoPaulo),
        new("UTC", "UTC"), new("GMT Standard Time", L.CityLondon), new("W. Europe Standard Time", L.CityRome), new("Russian Standard Time", L.CityMoscow),
        new("Arabian Standard Time", "Dubai"), new("India Standard Time", L.CityDelhi), new("China Standard Time", L.CityBeijing),
        new("Tokyo Standard Time", "Tokyo"), new("AUS Eastern Standard Time", "Sydney"), new("New Zealand Standard Time", "Auckland"),
    ];

    /// <summary>The date a countdown key counts to: "2027-01-01" (midnight) or "2027-01-01 18:30"; null when unreadable.</summary>
    public static DateTime? CountdownTarget(KeyConfig k) =>
        DateTime.TryParseExact(k.Arg("date").Trim(), ["yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-M-d", "yyyy-M-d H:mm"],
                               CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    public static bool NeedsObs(KeyConfig k) => k.Kind is "obs.record" or "obs.stream";

    /// <summary>A tap on a stopwatch or timer: start, or pause. A finished timer starts again from the top.</summary>
    public void Tap(KeyConfig k, DateTime now)
    {
        var c = ClockOf(k);
        if (k.Kind == "live.timer" && c.Rang) { c.Banked = TimeSpan.Zero; c.Rang = false; c.Since = now; return; }
        if (c.Since is { } s) { c.Banked += now - s; c.Since = null; }
        else c.Since = now;
    }

    /// <summary>A long press on a stopwatch or timer resets it (true); other keys are not handled here (false).</summary>
    public bool OnLongPress(KeyConfig k)
    {
        if (k.Kind is not ("live.stopwatch" or "live.timer")) return false;
        _clocks.Remove(k);
        return true;
    }

    Clock ClockOf(KeyConfig k) => _clocks.TryGetValue(k, out var c) ? c : _clocks[k] = new Clock();

    /// <summary>Timer length in minutes (1-999), from the key's setting.</summary>
    public static int TimerMinutes(KeyConfig k) => int.TryParse(k.Arg("minutes"), out int m) ? Math.Clamp(m, 1, 999) : 5;

    /// <summary>The face of a live key now, or null to draw the normal icon (not live, or OBS output off/unknown).</summary>
    public KeyFace? Face(KeyConfig k, DateTime now, int page, int pages)
    {
        switch (k.Kind)
        {
            case "live.clock":
                return k.Arg("format") switch
                {
                    "seconds" => new KeyFace(now.ToString("HH:mm", CultureInfo.CurrentCulture), now.ToString("ss", CultureInfo.CurrentCulture)),
                    "date" => new KeyFace(now.ToString("dd", CultureInfo.CurrentCulture), now.ToString("ddd MMM", CultureInfo.CurrentCulture).ToUpper(CultureInfo.CurrentCulture)),
                    _ => new KeyFace(now.ToString("HH:mm", CultureInfo.CurrentCulture), now.ToString("ddd d", CultureInfo.CurrentCulture)),
                };
            case "live.worldclock":
            {
                var zone = WorldZones.FirstOrDefault(z => z.Value == k.Arg("zone")) ?? WorldZones[4];
                DateTime there;
                try { there = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(zone.Value)); }
                catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { return new KeyFace("--:--", zone.Label.ToUpperInvariant()); }
                return new KeyFace(there.ToString("HH:mm", CultureInfo.CurrentCulture), zone.Label.ToUpper(CultureInfo.CurrentCulture));
            }
            case "live.countdown":
            {
                if (CountdownTarget(k) is not { } target) return new KeyFace("--", L.NoDate, FaceTone.Alert);
                var left = target - now;
                if (left <= TimeSpan.Zero) return new KeyFace("0", L.CountdownOver, FaceTone.Alert);
                // Days while more than one is left (whole calendar days), then hours and minutes, then the last hour to the second.
                int days = (target.Date - now.Date).Days;
                if (left >= TimeSpan.FromDays(1)) return new KeyFace(days.ToString(CultureInfo.CurrentCulture), days == 1 ? L.OneDay : L.Days);
                return new KeyFace(Short(left), null, FaceTone.Running);
            }
            case "live.stopwatch":
            {
                var c = ClockOf(k);
                return new KeyFace(Short(c.Elapsed(now)), null, c.Since != null ? FaceTone.Running : FaceTone.Normal);
            }
            case "live.timer":
            {
                var c = ClockOf(k);
                var left = TimeSpan.FromMinutes(TimerMinutes(k)) - c.Elapsed(now);
                if (left <= TimeSpan.Zero)
                {
                    if (!c.Rang && c.Since != null) { c.Rang = true; _finished.Add(k); }
                    if (c.Since is { } s) { c.Banked += now - s; c.Since = null; }
                    return new KeyFace("00:00", null, FaceTone.Alert);
                }
                return new KeyFace(Short(left), null, c.Since != null ? FaceTone.Running : FaceTone.Normal);
            }
            case "live.page":
                return new KeyFace((page + 1).ToString(CultureInfo.CurrentCulture), $"/ {pages}");
            case "obs.record":
                return ObsRecording is { } rec ? new KeyFace(ObsRecordPaused ? "II" : "REC", Short(rec), FaceTone.Alert) : null;
            case "obs.stream":
                return ObsStreaming is { } live ? new KeyFace("LIVE", Short(live), FaceTone.Alert) : null;
            default:
                return null;
        }
    }

    /// <summary>mm:ss under an hour, then h:mm.</summary>
    static string Short(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
}
