using System.Globalization;

namespace CyberAxonDesk.Keys;

public enum FaceTone { Normal, Running, Alert }

/// <summary>What a live key shows instead of its icon: a main text, an optional small line, a colour.</summary>
public sealed record KeyFace(string Text, string? Sub = null, FaceTone Tone = FaceTone.Normal)
{
    /// <summary>An icon drawn instead of the text (the microphone's state).</summary>
    public string? Glyph { get; init; }
    /// <summary>Text on several lines (a note), instead of one line shrunk to fit.</summary>
    public bool Wrap { get; init; }
    /// <summary>A picture filling the key (the cover of the track playing), with the text over its lower edge.</summary>
    public System.Windows.Media.Imaging.BitmapSource? Picture { get; init; }
}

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
                                                       or "live.system" or "live.note" or "live.weather" or "live.nowplaying" or "audio.mic" or "obs.record" or "obs.stream";

    /// <summary>CPU, memory and temperature as last read by the window (null until then).</summary>
    public SystemReading? System { get; set; }
    /// <summary>What Windows says is playing, as last read; null = nothing.</summary>
    public Track? Track { get; set; }
    /// <summary>The default microphone's mute state as last read; null = unknown or no microphone.</summary>
    public bool? MicMuted { get; set; }
    /// <summary>Weather per city and unit ("rome|c"), as last fetched; a failed fetch is stored as null.</summary>
    public Dictionary<string, WeatherReading?> Weather { get; } = new(StringComparer.OrdinalIgnoreCase);
    public static string WeatherKey(KeyConfig k) => $"{k.Arg("city").Trim()}|{(k.Arg("units") == "f" ? "f" : "c")}";

    sealed class Note
    {
        public string Time = "";
        public DateTime Armed;
        public DateTime? Ringing, Done;
    }

    readonly Dictionary<KeyConfig, Note> _notes = new(ReferenceEqualityComparer.Instance);
    readonly List<KeyConfig> _due = [];

    /// <summary>Notes whose reminder came due since the last call (each once), for the window to announce.</summary>
    public List<KeyConfig> TakeDue()
    {
        var due = _due.ToList();
        _due.Clear();
        return due;
    }

    /// <summary>
    /// When a note's reminder comes next after <paramref name="after"/>: "18:30" every day, "2027-01-01 18:30" once.
    /// Null without a time, or for a date already passed.
    /// </summary>
    public static DateTime? NextReminder(string time, DateTime after)
    {
        time = time.Trim();
        if (TimeSpan.TryParseExact(time, ["h\\:mm", "hh\\:mm"], CultureInfo.InvariantCulture, out var daily) && daily < TimeSpan.FromDays(1))
        {
            var today = after.Date + daily;
            return today > after ? today : today.AddDays(1);
        }
        if (DateTime.TryParseExact(time, ["yyyy-MM-dd HH:mm", "yyyy-M-d H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var once))
            return once > after ? once : null;
        return null;
    }

    /// <summary>
    /// A note's state now: armed when first seen (or when its time changes), so a reminder whose time had already passed
    /// then does not ring at once; it rings at the first occurrence after that, and keeps ringing until tapped.
    /// </summary>
    /// <summary>Checks a note's reminder on any page, so it rings even while its page is not shown.</summary>
    public void CheckNote(KeyConfig k, DateTime now) => NoteOf(k, now);

    Note NoteOf(KeyConfig k, DateTime now)
    {
        if (!_notes.TryGetValue(k, out var n) || n.Time != k.Arg("time")) _notes[k] = n = new Note { Time = k.Arg("time"), Armed = now };
        if (n.Ringing == null && NextReminder(n.Time, n.Done ?? n.Armed) is { } at && at <= now)
        {
            n.Ringing = at;
            _due.Add(k);
        }
        return n;
    }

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
    /// <summary>
    /// Day and month names in the app's language, not Windows' (an English app on an Italian Windows showed "dom 6"), and
    /// always the Gregorian calendar (Arabic's default culture would count dates in another one).
    /// </summary>
    static readonly CultureInfo Culture = AppCulture();

    static CultureInfo AppCulture()
    {
        var c = (CultureInfo)CultureInfo.GetCultureInfo(L.Ietf).Clone();
        if (c.DateTimeFormat.Calendar is not GregorianCalendar && c.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault() is { } g)
            c.DateTimeFormat.Calendar = g;
        return c;
    }

    public static bool NeedsObs(KeyConfig k) => k.Kind is "obs.record" or "obs.stream" || ObsStateId(k) != null;

    /// <summary>On/off states of OBS keys as last polled (source shown, filter on, input muted…); missing = unknown.</summary>
    public Dictionary<string, bool> ObsStates { get; } = new(StringComparer.Ordinal);

    /// <summary>What an OBS toggle key's state is called in ObsStates; null for keys without one (or not set up yet).</summary>
    public static string? ObsStateId(KeyConfig k)
    {
        string A(string n) => k.Arg(n).Trim();
        return k.Kind switch
        {
            "obs.source" when A("scene").Length > 0 && A("source").Length > 0 => $"source|{A("scene")}|{A("source")}",
            "obs.filter" when A("source").Length > 0 && A("filter").Length > 0 => $"filter|{A("source")}|{A("filter")}",
            "obs.mute" when A("input").Length > 0 => $"mute|{A("input")}",
            "obs.studiomode" => "studio",
            "obs.vcam" => "vcam",
            "obs.replaytoggle" => "replay",
            _ => null,
        };
    }

    /// <summary>
    /// The OBS request that reads a toggle key's state, and the field of its answer that holds it. A source needs its
    /// scene item id first: until it is known (<paramref name="sceneItemIds"/>), the request asks for that instead.
    /// </summary>
    public static (string Id, string Type, System.Text.Json.Nodes.JsonObject? Data, string Field)? ObsStateQuery(KeyConfig k, IReadOnlyDictionary<string, int> sceneItemIds)
    {
        if (ObsStateId(k) is not { } id) return null;
        string A(string n) => k.Arg(n).Trim();
        return k.Kind switch
        {
            "obs.source" => sceneItemIds.TryGetValue(id, out int item)
                ? (id, "GetSceneItemEnabled", new() { ["sceneName"] = A("scene"), ["sceneItemId"] = item }, "sceneItemEnabled")
                : (id, "GetSceneItemId", new() { ["sceneName"] = A("scene"), ["sourceName"] = A("source") }, "sceneItemId"),
            "obs.filter" => (id, "GetSourceFilter", new() { ["sourceName"] = A("source"), ["filterName"] = A("filter") }, "filterEnabled"),
            "obs.mute" => (id, "GetInputMute", new() { ["inputName"] = A("input") }, "inputMuted"),
            "obs.studiomode" => (id, "GetStudioModeEnabled", null, "studioModeEnabled"),
            "obs.vcam" => (id, "GetVirtualCamStatus", null, "outputActive"),
            _ => (id, "GetReplayBufferStatus", null, "outputActive"),
        };
    }

    /// <summary>A tap on a stopwatch or timer: start, or pause. A finished timer starts again from the top.</summary>
    public void Tap(KeyConfig k, DateTime now)
    {
        if (k.Kind == "live.note")
        {
            // A ringing note stops at a tap; a daily one rings again the next day.
            if (_notes.TryGetValue(k, out var n) && n.Ringing is { } rang) { n.Done = rang; n.Ringing = null; }
            return;
        }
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
                    "seconds" => new KeyFace(now.ToString("HH:mm", Culture), now.ToString("ss", Culture)),
                    "date" => new KeyFace(now.ToString("dd", Culture), now.ToString("ddd MMM", Culture).ToUpper(Culture)),
                    _ => new KeyFace(now.ToString("HH:mm", Culture), now.ToString("ddd d", Culture)),
                };
            case "live.worldclock":
            {
                var zone = WorldZones.FirstOrDefault(z => z.Value == k.Arg("zone")) ?? WorldZones[4];
                DateTime there;
                try { there = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(zone.Value)); }
                catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { return new KeyFace("--:--", zone.Label.ToUpperInvariant()); }
                return new KeyFace(there.ToString("HH:mm", Culture), zone.Label.ToUpper(Culture));
            }
            case "live.countdown":
            {
                if (CountdownTarget(k) is not { } target) return new KeyFace("--", L.NoDate, FaceTone.Alert);
                var left = target - now;
                if (left <= TimeSpan.Zero) return new KeyFace("0", L.CountdownOver, FaceTone.Alert);
                // Days while more than one is left (whole calendar days), then hours and minutes, then the last hour to the second.
                int days = (target.Date - now.Date).Days;
                if (left >= TimeSpan.FromDays(1)) return new KeyFace(days.ToString(Culture), days == 1 ? L.OneDay : L.Days);
                return new KeyFace(Short(left), null, FaceTone.Running);
            }
            case "live.system":
            {
                var (value, label) = k.Arg("show") switch
                {
                    "ram" => (System?.Ram, "RAM"),
                    "temp" => (System?.Temperature, L.SystemTempShort),
                    _ => (System?.Cpu, "CPU"),
                };
                if (value is not { } v) return new KeyFace("--", label);
                string text = k.Arg("show") == "temp" ? $"{v:0}°" : $"{v:0}%";
                return new KeyFace(text, label, v >= 90 ? FaceTone.Alert : FaceTone.Normal);
            }
            case "live.note":
            {
                var n = NoteOf(k, now);
                var text = k.Arg("text").Trim();
                return new KeyFace(text.Length > 0 ? text : "…", null, n.Ringing != null ? FaceTone.Alert : FaceTone.Normal) { Wrap = true };
            }
            case "live.weather":
            {
                var city = k.Arg("city").Trim();
                if (city.Length == 0) return new KeyFace("--", L.NoCityShort, FaceTone.Alert);
                if (!Weather.TryGetValue(WeatherKey(k), out var w)) return new KeyFace("…", city.ToUpper(Culture));
                if (w == null) return new KeyFace("--", city.ToUpper(Culture));
                return new KeyFace($"{w.Temperature:0}°", Keys.Weather.Describe(w.Code).ToUpper(Culture));
            }
            case "live.nowplaying":
                // Playing: the cover (or the title in large) with the title; paused: the same, dimmed with a pause sign.
                if (Track is not { } t) return null;
                return new KeyFace(t.Title.Length > 0 ? t.Title : t.Artist, t.Title.Length > 0 && t.Artist.Length > 0 ? t.Artist : null,
                                   t.Playing ? FaceTone.Running : FaceTone.Normal) { Picture = t.Cover, Wrap = t.Cover == null };
            case "audio.mic":
                // Muted: a red key with the crossed-out microphone; otherwise the normal icon.
                return MicMuted == true ? new KeyFace("", L.MicMutedShort, FaceTone.Alert) { Glyph = "\uF781" } : null;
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
                return new KeyFace((page + 1).ToString(Culture), $"/ {pages}");
            case "obs.source": case "obs.filter": case "obs.mute": case "obs.studiomode": case "obs.vcam": case "obs.replaytoggle":
            {
                // On: the icon turns green; a muted source turns red, like the microphone. Off or unknown: the normal key.
                if (ObsStateId(k) is not { } id || !ObsStates.TryGetValue(id, out bool on) || !on) return null;
                var glyph = k.Glyph ?? ActionCatalog.Find(k.Kind)?.Glyph ?? "";
                return k.Kind == "obs.mute" ? new KeyFace("", L.MicMutedShort, FaceTone.Alert) { Glyph = glyph } : new KeyFace("", null, FaceTone.Running) { Glyph = glyph };
            }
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
