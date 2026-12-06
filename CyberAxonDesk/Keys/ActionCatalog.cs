namespace CyberAxonDesk.Keys;

public enum ParamType { Text, MultilineText, Program, Url, Shortcut, Sound, Page, Milliseconds, Choice, Password, AudioOutput, AudioInput, Minutes, Profile }

public sealed record ChoiceOption(string Value, string Label);

/// <summary>One setting of an action. Default fills it when the action is placed; Options lists a Choice's values.</summary>
public sealed record ParamDef(string Name, string Label, ParamType Type, string? Default = null, IReadOnlyList<ChoiceOption>? Options = null, string? Hint = null);

/// <summary>An action a key can run. Glyph is a Segoe Fluent Icons code point, drawn on the key and in the app.</summary>
public sealed record ActionDef(string Id, string Category, string Name, string Glyph, params ParamDef[] Params)
{
    /// <summary>Only usable as a step of a multi-action.</summary>
    public bool StepOnly { get; init; }
    /// <summary>Holds other actions (multi-action, toggle).</summary>
    public bool IsContainer { get; init; }
    /// <summary>Held down, the action repeats (like a keyboard key): as the key's action, or as its long-press action.</summary>
    public bool Repeats { get; init; }
    /// <summary>Acts for as long as the finger rests on the key (push-to-talk): pressed at touch, released at lift.</summary>
    public bool WhileHeld { get; init; }

    /// <summary>A new key or step for this action, with its default settings filled in.</summary>
    public KeyConfig NewKey() => new()
    {
        Kind = Id,
        Steps = IsContainer ? [] : null,
        Args = Params.Where(p => p.Default != null).ToDictionary(p => p.Name, p => p.Default!),
    };
}

public sealed record ActionCategory(string Id, string Name, string Glyph, IReadOnlyList<ActionDef> Actions);

/// <summary>The official app's groups (its "toolbox" included), plus OBS Studio and Discord.</summary>
public static class ActionCatalog
{
    public const string Device = "device", Live = "live", Audio = "audio", Windows = "windows", Obs = "obs", Discord = "discord", Flow = "flow";

    static readonly ChoiceOption[] MouseEvents =
    [
        new("left", L.MouseLeft), new("double", L.MouseDouble), new("right", L.MouseRight), new("middle", L.MouseMiddle),
        new("wheelup", L.MouseWheelUp), new("wheeldown", L.MouseWheelDown),
    ];

    public static readonly IReadOnlyList<ActionCategory> Categories =
    [
        new(Device, "CyberAxon D3", "", [
            new("page.next", Device, L.ActPageNext, ""),
            new("page.prev", Device, L.ActPagePrev, ""),
            new("page.go", Device, L.ActPageGo, "", new ParamDef("page", L.ParamPage, ParamType.Page)),
            new("page.back", Device, L.ActPageBack, ""),
            new("profile.switch", Device, L.ActProfileSwitch, "\uE77B", new ParamDef("profile", L.ProfileLabel, ParamType.Profile)),
            new("profile.next", Device, L.ActProfileNext, "\uE716"),
            new("device.brightnessup", Device, L.ActBrightnessUp, "\uE706") { Repeats = true },
            new("device.brightnessdown", Device, L.ActBrightnessDown, "\uE793") { Repeats = true },
            new("screen.saver", Device, L.ActShowScreensaver, ""),
            new("screen.gif", Device, L.ActShowGif, ""),
        ]),
        new(Live, L.CatLive, "", [
            new("live.clock", Live, L.ActClock, "",
                new ParamDef("format", L.ParamClockFormat, ParamType.Choice, "time", [new("time", L.ClockTime), new("seconds", L.ClockSeconds), new("date", L.ClockDate)])),
            new("live.stopwatch", Live, L.ActStopwatch, ""),
            new("live.timer", Live, L.ActTimer, "", new ParamDef("minutes", L.ParamMinutes, ParamType.Minutes, "5")),
            new("live.page", Live, L.ActPageNumber, ""),
            new("live.worldclock", Live, L.ActWorldClock, "\uE909", new ParamDef("zone", L.ParamZone, ParamType.Choice, "Eastern Standard Time", LiveKeys.WorldZones)),
            new("live.countdown", Live, L.ActCountdown, "\uE787", new ParamDef("date", L.ParamCountdownDate, ParamType.Text, Hint: L.CountdownHint)),
            new("live.system", Live, L.ActSystem, "\uE9D9",
                new ParamDef("show", L.ParamSystemShow, ParamType.Choice, "cpu", [new("cpu", L.SystemCpu), new("ram", L.SystemRam), new("temp", L.SystemTemp)], L.SystemHint)),
            new("live.note", Live, L.ActNote, "\uE70F", new ParamDef("text", L.ParamNoteText, ParamType.MultilineText),
                new ParamDef("time", L.ParamNoteTime, ParamType.Text, Hint: L.NoteTimeHint)),
            new("live.weather", Live, L.ActWeather, "\uE753", new ParamDef("city", L.ParamCity, ParamType.Text, Hint: L.WeatherHint),
                new ParamDef("units", L.ParamUnits, ParamType.Choice, "c", [new("c", "°C"), new("f", "°F")])),
            new("live.nowplaying", Live, L.ActNowPlaying, "\uE8D6"),
        ]),
        new(Audio, L.CatAudio, "", [
            new("media.playpause", Audio, L.ActPlayPause, ""),
            new("media.next", Audio, L.ActNext, ""),
            new("media.prev", Audio, L.ActPrev, ""),
            new("media.stop", Audio, L.ActStop, ""),
            new("audio.up", Audio, L.ActVolumeUp, "") { Repeats = true },
            new("audio.down", Audio, L.ActVolumeDown, "") { Repeats = true },
            new("audio.mute", Audio, L.ActMute, ""),
            new("audio.mic", Audio, L.ActMic, ""),
            new("audio.play", Audio, L.ActPlaySound, "", new ParamDef("file", L.ParamSound, ParamType.Sound)),
            new("audio.stopsounds", Audio, L.ActStopSounds, "\uE71A"),
            new("audio.appup", Audio, L.ActAppVolumeUp, "\uE7F3", new ParamDef("path", L.ParamAppProgram, ParamType.Program, Hint: L.AppVolumeHint)) { Repeats = true },
            new("audio.appdown", Audio, L.ActAppVolumeDown, "\uE7F3", new ParamDef("path", L.ParamAppProgram, ParamType.Program, Hint: L.AppVolumeHint)) { Repeats = true },
            new("audio.appmute", Audio, L.ActAppMute, "\uE74F", new ParamDef("path", L.ParamAppProgram, ParamType.Program, Hint: L.AppVolumeHint)),
            new("audio.output", Audio, L.ActAudioOutput, "", new ParamDef("device", L.ParamOutputDevice, ParamType.AudioOutput)),
            new("audio.outputnext", Audio, L.ActAudioOutputNext, ""),
            new("audio.input", Audio, L.ActAudioInput, "", new ParamDef("device", L.ParamInputDevice, ParamType.AudioInput)),
        ]),
        new(Windows, L.CatToolbox, "", [
            new("win.open", Windows, L.ActOpen, "", new ParamDef("path", L.ParamProgram, ParamType.Program)),
            new("win.close", Windows, L.ActClose, "", new ParamDef("path", L.ParamProgramToClose, ParamType.Program, Hint: L.CloseHint)),
            new("win.web", Windows, L.ActWebsite, "", new ParamDef("url", L.ParamUrl, ParamType.Url)),
            new("win.hotkey", Windows, L.ActHotkey, "", new ParamDef("keys", L.ParamShortcut, ParamType.Shortcut)),
            new("win.hotkeyswitch", Windows, L.ActHotkeySwitch, "",
                new ParamDef("keys", L.ParamShortcutFirst, ParamType.Shortcut), new ParamDef("keys2", L.ParamShortcutSecond, ParamType.Shortcut)),
            new("win.mouse", Windows, L.ActMouse, "", new ParamDef("event", L.ParamMouseEvent, ParamType.Choice, "left", MouseEvents)),
            new("win.text", Windows, L.ActText, "", new ParamDef("text", L.ParamText, ParamType.MultilineText)),
            new("win.password", Windows, L.ActPassword, "",
                new ParamDef("secret", L.ParamPassword, ParamType.Password, Hint: L.PasswordHint),
                new ParamDef("enter", L.ParamPressEnter, ParamType.Choice, "no", [new("no", L.No), new("yes", L.Yes)])),
            new("win.desktop", Windows, L.ActDesktop, ""),
            new("win.lock", Windows, L.ActLock, ""),
            new("win.screenshot", Windows, L.ActScreenshot, ""),
            new("win.taskmgr", Windows, L.ActTaskManager, ""),
            new("win.explorer", Windows, L.ActExplorer, ""),
            new("win.calc", Windows, L.ActCalculator, ""),
            new("win.settings", Windows, L.ActSettings, ""),
        ]),
        new(Obs, "OBS Studio", "", [
            new("obs.record", Obs, L.ActObsRecord, ""),
            new("obs.recordpause", Obs, L.ActObsRecordPause, ""),
            new("obs.stream", Obs, L.ActObsStream, ""),
            new("obs.vcam", Obs, L.ActObsVirtualCam, ""),
            new("obs.replay", Obs, L.ActObsReplay, ""),
            new("obs.scene", Obs, L.ActObsScene, "", new ParamDef("scene", L.ParamObsScene, ParamType.Text)),
            new("obs.mute", Obs, L.ActObsMute, "", new ParamDef("input", L.ParamObsInput, ParamType.Text, Hint: L.ObsInputHint)),
            new("obs.source", Obs, L.ActObsSource, "", new ParamDef("scene", L.ParamObsScene, ParamType.Text), new ParamDef("source", L.ParamObsSource, ParamType.Text)),
            new("obs.filter", Obs, L.ActObsFilter, "", new ParamDef("source", L.ParamObsSource, ParamType.Text), new ParamDef("filter", L.ParamObsFilter, ParamType.Text)),
            new("obs.media", Obs, L.ActObsMedia, "", new ParamDef("input", L.ParamObsMediaSource, ParamType.Text),
                new ParamDef("action", L.ParamObsMediaAction, ParamType.Choice, "playpause", [new("playpause", L.MediaPlayPause), new("restart", L.MediaRestart), new("stop", L.MediaStop)])),
            new("obs.studiomode", Obs, L.ActObsStudioMode, ""),
            new("obs.transition", Obs, L.ActObsTransition, ""),
            new("obs.settransition", Obs, L.ActObsSetTransition, "\uE7C4", new ParamDef("name", L.ParamObsTransition, ParamType.Text, Hint: L.ObsTransitionHint)),
            new("obs.screenshot", Obs, L.ActObsScreenshot, ""),
            new("obs.replaytoggle", Obs, L.ActObsReplayToggle, ""),
            new("obs.chapter", Obs, L.ActObsChapter, ""),
            new("obs.collection", Obs, L.ActObsCollection, "", new ParamDef("name", L.ParamObsCollection, ParamType.Text)),
            new("obs.profile", Obs, L.ActObsProfile, "", new ParamDef("name", L.ParamObsProfile, ParamType.Text)),
        ]),
        new(Discord, "Discord", "", [
            new("discord.mute", Discord, L.ActDiscordMute, "", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Shift+F9", Hint: L.DiscordMuteHint)),
            new("discord.deafen", Discord, L.ActDiscordDeafen, "", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Shift+F10", Hint: L.DiscordDeafenHint)),
            new("discord.ptt", Discord, L.ActDiscordPtt, "\uE1D6", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Shift+F11", Hint: L.DiscordPttHint)) { WhileHeld = true },
            new("discord.ptm", Discord, L.ActDiscordPtm, "\uF781", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Shift+F12", Hint: L.DiscordPtmHint)) { WhileHeld = true },
            new("discord.voiceactivity", Discord, L.ActDiscordVoiceActivity, "\uE720", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Alt+F9", Hint: L.DiscordVoiceActivityHint)),
            new("discord.streamer", Discord, L.ActDiscordStreamer, "\uE7B3", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Alt+F10", Hint: L.DiscordStreamerHint)),
            new("discord.overlay", Discord, L.ActDiscordOverlay, "\uE8A1", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Alt+F11", Hint: L.DiscordOverlayHint)),
            new("discord.overlaylock", Discord, L.ActDiscordOverlayLock, "\uE72E", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Alt+F12", Hint: L.DiscordOverlayLockHint)),
            new("discord.channel", Discord, L.ActDiscordChannel, "\uE8BD", new ParamDef("link", L.ParamDiscordLink, ParamType.Url, Hint: L.DiscordChannelHint)),
        ]),
        new(Flow, L.CatFlow, "", [
            new("flow.multi", Flow, L.ActMulti, "") { IsContainer = true },
            new("flow.toggle", Flow, L.ActToggle, "") { IsContainer = true },
            new("flow.carousel", Flow, L.ActCarousel, "\uE8EE") { IsContainer = true },
            new("flow.delay", Flow, L.ActDelay, "", new ParamDef("ms", L.ParamDelay, ParamType.Milliseconds)) { StepOnly = true },
        ]),
    ];

    static readonly Dictionary<string, ActionDef> ById = Categories.SelectMany(c => c.Actions).ToDictionary(a => a.Id);

    public static ActionDef? Find(string id) => ById.GetValueOrDefault(id);

    /// <summary>
    /// What runs again and again while the key is held: its long-press action if it has one, else its own action,
    /// when that action repeats (volume up/down). Null: holding does not repeat (a long-press action runs once on release).
    /// </summary>
    public static KeyConfig? RepeatWhileHeld(KeyConfig key)
    {
        var held = key.Hold ?? key;
        return Find(held.Kind)?.Repeats == true ? held : null;
    }

    /// <summary>Text shown on the key when the user has not given one.</summary>
    public static string DefaultTitle(KeyConfig k) => Find(k.Kind)?.Name ?? "";
}
