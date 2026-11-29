namespace CyberAxonDesk.Keys;

public enum ParamType { Text, MultilineText, Program, Url, Shortcut, Sound, Page, Milliseconds }

public sealed record ParamDef(string Name, string Label, ParamType Type);

/// <summary>An action a key can run. Glyph is a Segoe Fluent Icons code point, drawn on the key and in the app.</summary>
public sealed record ActionDef(string Id, string Category, string Name, string Glyph, params ParamDef[] Params)
{
    /// <summary>Only usable as a step of a multi-action.</summary>
    public bool StepOnly { get; init; }
    /// <summary>Holds other actions (multi-action, toggle).</summary>
    public bool IsContainer { get; init; }
}

public sealed record ActionCategory(string Id, string Name, string Glyph, IReadOnlyList<ActionDef> Actions);

/// <summary>The four groups of the official app, with names that say what they hold.</summary>
public static class ActionCatalog
{
    public const string Device = "device", Audio = "audio", Windows = "windows", Flow = "flow";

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
        ]),
        new(Windows, "Windows", "", [
            new("win.open", Windows, L.ActOpen, "", new ParamDef("path", L.ParamProgram, ParamType.Program)),
            new("win.web", Windows, L.ActWebsite, "", new ParamDef("url", L.ParamUrl, ParamType.Url)),
            new("win.hotkey", Windows, L.ActHotkey, "", new ParamDef("keys", L.ParamShortcut, ParamType.Shortcut)),
            new("win.text", Windows, L.ActText, "", new ParamDef("text", L.ParamText, ParamType.MultilineText)),
            new("win.desktop", Windows, L.ActDesktop, ""),
            new("win.lock", Windows, L.ActLock, ""),
            new("win.screenshot", Windows, L.ActScreenshot, ""),
            new("win.taskmgr", Windows, L.ActTaskManager, ""),
            new("win.explorer", Windows, L.ActExplorer, ""),
            new("win.calc", Windows, L.ActCalculator, ""),
            new("win.settings", Windows, L.ActSettings, ""),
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
