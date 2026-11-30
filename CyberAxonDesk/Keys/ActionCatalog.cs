namespace CyberAxonDesk.Keys;

public enum ParamType { Text, MultilineText, Program, Url, Shortcut, Sound, Page, Milliseconds, Choice, Password, AudioOutput, AudioInput }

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
    public const string Device = "device", Audio = "audio", Windows = "windows", Obs = "obs", Discord = "discord", Flow = "flow";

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
            new("screen.saver", Device, L.ActShowScreensaver, ""),
            new("screen.gif", Device, L.ActShowGif, ""),
        ]),
        new(Audio, L.CatAudio, "", [
            new("media.playpause", Audio, L.ActPlayPause, ""),
            new("media.next", Audio, L.ActNext, ""),
            new("media.prev", Audio, L.ActPrev, ""),
            new("media.stop", Audio, L.ActStop, ""),
            new("audio.up", Audio, L.ActVolumeUp, ""),
            new("audio.down", Audio, L.ActVolumeDown, ""),
            new("audio.mute", Audio, L.ActMute, ""),
            new("audio.mic", Audio, L.ActMic, ""),
            new("audio.play", Audio, L.ActPlaySound, "", new ParamDef("file", L.ParamSound, ParamType.Sound)),
            new("audio.output", Audio, L.ActAudioOutput, "", new ParamDef("device", L.ParamOutputDevice, ParamType.AudioOutput)),
            new("audio.outputnext", Audio, L.ActAudioOutputNext, ""),
            new("audio.input", Audio, L.ActAudioInput, "", new ParamDef("device", L.ParamInputDevice, ParamType.AudioInput)),
        ]),
        new(Windows, L.CatToolbox, "", [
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
        ]),
        new(Discord, "Discord", "", [
            new("discord.mute", Discord, L.ActDiscordMute, "", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Shift+F9", Hint: L.DiscordMuteHint)),
            new("discord.deafen", Discord, L.ActDiscordDeafen, "", new ParamDef("keys", L.ParamDiscordKeybind, ParamType.Shortcut, "Ctrl+Shift+F10", Hint: L.DiscordDeafenHint)),
        ]),
        new(Flow, L.CatFlow, "", [
            new("flow.multi", Flow, L.ActMulti, "") { IsContainer = true },
            new("flow.toggle", Flow, L.ActToggle, "") { IsContainer = true },
            new("flow.delay", Flow, L.ActDelay, "", new ParamDef("ms", L.ParamDelay, ParamType.Milliseconds)) { StepOnly = true },
        ]),
    ];

    static readonly Dictionary<string, ActionDef> ById = Categories.SelectMany(c => c.Actions).ToDictionary(a => a.Id);

    public static ActionDef? Find(string id) => ById.GetValueOrDefault(id);

    /// <summary>Text shown on the key when the user has not given one.</summary>
    public static string DefaultTitle(KeyConfig k) => Find(k.Kind)?.Name ?? "";
}
