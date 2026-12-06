using System.Diagnostics;
using System.IO;
using System.Windows.Media;

namespace CyberAxonDesk.Keys;

/// <summary>Runs key actions. Device actions (pages, screen modes) are handed back to the app through Host.</summary>
public sealed class ActionRunner(ActionRunner.IHost host)
{
    public interface IHost
    {
        void GoToPage(int index, bool relative);
        void ShowScreen(Device.ScreenMode mode);
        void Report(string message);
        /// <summary>Where OBS's WebSocket server listens, with its password in clear (decrypted on demand).</summary>
        (string Address, int Port, string Password) ObsConnection { get; }
        /// <summary>Back to the page shown before the last page change (folders: "Go to page" in, "Back" out).</summary>
        void GoBack();
        /// <summary>A live key's state changed (stopwatch started, timer reset): redraw now, not at the next tick.</summary>
        void LiveChanged();
        /// <summary>Shows profile <paramref name="id"/> (its first page); null = the next profile in the list.</summary>
        void SwitchProfile(string? id);
        /// <summary>Changes the D3's brightness by <paramref name="delta"/> percentage points (saved, and shown in the window).</summary>
        void AdjustBrightness(int delta);
    }

    /// <summary>Clock, stopwatch, timer, page number and OBS state keys.</summary>
    public LiveKeys Live { get; } = new();

    /// <summary>Toggle keys remember which state runs next, per key, until the app restarts.</summary>
    readonly Dictionary<KeyConfig, int> _toggles = new(ReferenceEqualityComparer.Instance);
    readonly MediaPlayer _player = new();

    /// <summary>Runs the key's action, or on a long press its long-press action when it has one.</summary>
    public async Task Run(KeyConfig key, bool longPress = false)
    {
        if (longPress && key.Hold != null) key = key.Hold;
        else if (longPress && Live.OnLongPress(key)) { host.LiveChanged(); return; } // a held timer or stopwatch resets
        // Failures are logged with the action's id only: never its settings (they can hold text, a password or a path).
        try { await RunOne(key); }
        catch (Exception e) when (Log.Error($"Action {key.Kind} failed", e)) { throw; } // logs, never catches
        catch (OperationCanceledException) { host.Report(L.F(L.ErrAction, ActionCatalog.DefaultTitle(key), L.ObsUnreachable)); }
        catch (System.Security.Cryptography.CryptographicException) { host.Report(L.F(L.ErrAction, ActionCatalog.DefaultTitle(key), L.PasswordUnreadable)); }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException
                                      or FormatException or ObsException or System.Runtime.InteropServices.COMException)
        {
            host.Report(L.F(L.ErrAction, ActionCatalog.DefaultTitle(key), e.Message));
        }
    }

    async Task RunOne(KeyConfig k)
    {
        switch (k.Kind)
        {
            case "page.next": host.GoToPage(1, true); break;
            case "page.prev": host.GoToPage(-1, true); break;
            case "page.back": host.GoBack(); break;
            case "profile.switch":
                if (!k.Args.TryGetValue("profile", out var profile)) throw new InvalidOperationException(L.ErrNoProfile);
                host.SwitchProfile(profile);
                break;
            case "profile.next": host.SwitchProfile(null); break;
            case "live.page": host.GoToPage(1, true); break;
            case "live.clock": case "live.worldclock": case "live.countdown": case "live.system": case "live.weather": break; // they show something; a tap does nothing
            case "live.nowplaying": NativeInput.Chord(NativeInput.VK_MEDIA_PLAY_PAUSE); break; // a tap plays or pauses it
            case "live.note":
                Live.Tap(k, DateTime.Now); // stops a ringing reminder
                host.LiveChanged();
                break;
            case "live.stopwatch":
            case "live.timer":
                Live.Tap(k, DateTime.Now);
                host.LiveChanged();
                break;
            case "page.go": if (int.TryParse(k.Arg("page"), out int p)) host.GoToPage(p - 1, false); break;
            case "screen.saver": host.ShowScreen(Device.ScreenMode.Screensaver); break;
            case "screen.gif": host.ShowScreen(Device.ScreenMode.Gif); break;
            case "device.brightnessup": host.AdjustBrightness(+10); break;
            case "device.brightnessdown": host.AdjustBrightness(-10); break;

            case "media.playpause": NativeInput.Chord(NativeInput.VK_MEDIA_PLAY_PAUSE); break;
            case "media.next": NativeInput.Chord(NativeInput.VK_MEDIA_NEXT); break;
            case "media.prev": NativeInput.Chord(NativeInput.VK_MEDIA_PREV); break;
            case "media.stop": NativeInput.Chord(NativeInput.VK_MEDIA_STOP); break;
            case "audio.up": NativeInput.Chord(NativeInput.VK_VOLUME_UP); break;
            case "audio.down": NativeInput.Chord(NativeInput.VK_VOLUME_DOWN); break;
            case "audio.mute": NativeInput.Chord(NativeInput.VK_VOLUME_MUTE); break;
            case "audio.mic":
                var muted = NativeInput.ToggleMicrophone();
                host.Report(muted switch { true => L.MicMuted, false => L.MicOn, null => L.NoMicrophone });
                Live.MicMuted = muted;
                host.LiveChanged();
                break;
            case "audio.play":
                _player.Open(new Uri(Path.GetFullPath(k.Arg("file"))));
                _player.Play();
                break;
            case "audio.stopsounds": _player.Stop(); break;
            case "audio.appup":
            case "audio.appdown":
            {
                var name = ProgramName(k.Arg("path"));
                var level = AppVolume.Change(name, k.Kind == "audio.appup" ? 0.05f : -0.05f) ?? throw new InvalidOperationException(L.F(L.ErrAppSilent, name));
                host.Report(L.F(L.AppVolumeLevel, name, (int)Math.Round(level * 100)));
                break;
            }
            case "audio.appmute":
            {
                var name = ProgramName(k.Arg("path"));
                var appMuted = AppVolume.ToggleMute(name) ?? throw new InvalidOperationException(L.F(L.ErrAppSilent, name));
                host.Report(L.F(appMuted ? L.AppMuted : L.AppUnmuted, name));
                break;
            }
            case "audio.output":
            case "audio.input":
                if (k.Arg("device").Length == 0) throw new InvalidOperationException(L.ErrNoDeviceChosen);
                var wanted = (k.Kind == "audio.output" ? AudioDevices.Outputs() : AudioDevices.Inputs()).FirstOrDefault(d => d.Id == k.Arg("device"))
                    ?? throw new InvalidOperationException(L.F(L.ErrDeviceMissing, k.Arg("deviceName")));
                AudioDevices.SetDefault(wanted.Id);
                host.Report(wanted.Name);
                break;
            case "audio.outputnext":
                var outputs = AudioDevices.Outputs();
                if (outputs.Count == 0) throw new InvalidOperationException(L.ErrNoOutputs);
                int current = outputs.ToList().FindIndex(d => d.Id == AudioDevices.DefaultOutputId());
                var next = outputs[(current + 1) % outputs.Count];
                AudioDevices.SetDefault(next.Id);
                host.Report(next.Name);
                break;

            case "win.open": Shell(k.Arg("path")); break;
            case "win.close": CloseProgram(k.Arg("path")); break;
            case "win.web": Shell(NormaliseUrl(k.Arg("url"))); break;
            case "win.hotkey": NativeInput.Shortcut(k.Arg("keys")); break;
            case "win.hotkeyswitch":
                int turn = _toggles.GetValueOrDefault(k) % 2;
                _toggles[k] = turn + 1;
                NativeInput.Shortcut(k.Arg(turn == 0 ? "keys" : "keys2"));
                break;
            case "win.mouse": NativeInput.Mouse(k.Arg("event")); break;
            case "win.text": NativeInput.Type(k.Arg("text")); break;
            case "win.password":
                var password = Secret.Unprotect(k.Arg("secret"));
                if (password.Length == 0) throw new InvalidOperationException(L.ErrNoPassword);
                NativeInput.Type(password + (k.Arg("enter") == "yes" ? "\n" : ""));
                break;
            case "win.desktop": NativeInput.Chord(NativeInput.VK_LWIN, 0x44 /* D */); break;
            case "win.lock": NativeInput.LockWorkStation(); break;
            case "win.screenshot": NativeInput.Chord(NativeInput.VK_LWIN, NativeInput.VK_SHIFT, 0x53 /* S */); break;
            case "win.taskmgr": NativeInput.Chord(NativeInput.VK_CONTROL, NativeInput.VK_SHIFT, 0x1B /* Esc */); break;
            case "win.explorer": NativeInput.Chord(NativeInput.VK_LWIN, 0x45 /* E */); break;
            case "win.calc": Shell("calc.exe"); break;
            case "win.settings": Shell("ms-settings:"); break;

            case "obs.record": await Obs("ToggleRecord"); break;
            case "obs.recordpause": await Obs("ToggleRecordPause"); break;
            case "obs.stream": await Obs("ToggleStream"); break;
            case "obs.vcam": await Obs("ToggleVirtualCam"); break;
            case "obs.replay": await Obs("SaveReplayBuffer"); break;
            case "obs.scene": await Obs("SetCurrentProgramScene", new() { ["sceneName"] = Required(k.Arg("scene"), L.ErrNoScene) }); break;
            case "obs.mute": await Obs("ToggleInputMute", new() { ["inputName"] = Required(k.Arg("input"), L.ErrNoInput) }); break;
            case "obs.replaytoggle": await Obs("ToggleReplayBuffer"); break;
            case "obs.chapter": await Obs("CreateRecordChapter"); break; // OBS 30.2+, while recording in Hybrid MP4
            case "obs.screenshot": await Obs("TriggerHotkeyByName", new() { ["hotkeyName"] = "OBSBasic.Screenshot" }); break;
            case "obs.transition": await Obs("TriggerStudioModeTransition"); break;
            case "obs.settransition": await Obs("SetCurrentSceneTransition", new() { ["transitionName"] = Required(k.Arg("name"), L.ErrNoName) }); break;
            case "obs.studiomode":
            {
                bool on = (bool?)(await Obs("GetStudioModeEnabled"))?["studioModeEnabled"] ?? false;
                await Obs("SetStudioModeEnabled", new() { ["studioModeEnabled"] = !on });
                break;
            }
            case "obs.source":
            {
                var scene = Required(k.Arg("scene"), L.ErrNoScene);
                var source = Required(k.Arg("source"), L.ErrNoInput);
                int id = (int?)(await Obs("GetSceneItemId", new() { ["sceneName"] = scene, ["sourceName"] = source }))?["sceneItemId"] ?? throw new InvalidOperationException(L.ErrNoInput);
                bool shown = (bool?)(await Obs("GetSceneItemEnabled", new() { ["sceneName"] = scene, ["sceneItemId"] = id }))?["sceneItemEnabled"] ?? false;
                await Obs("SetSceneItemEnabled", new() { ["sceneName"] = scene, ["sceneItemId"] = id, ["sceneItemEnabled"] = !shown });
                break;
            }
            case "obs.filter":
            {
                var source = Required(k.Arg("source"), L.ErrNoInput);
                var filter = Required(k.Arg("filter"), L.ErrNoFilter);
                bool on = (bool?)(await Obs("GetSourceFilter", new() { ["sourceName"] = source, ["filterName"] = filter }))?["filterEnabled"] ?? false;
                await Obs("SetSourceFilterEnabled", new() { ["sourceName"] = source, ["filterName"] = filter, ["filterEnabled"] = !on });
                break;
            }
            case "obs.media":
            {
                var input = Required(k.Arg("input"), L.ErrNoInput);
                var action = k.Arg("action") switch
                {
                    "restart" => "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_RESTART",
                    "stop" => "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_STOP",
                    _ => (string?)(await Obs("GetMediaInputStatus", new() { ["inputName"] = input }))?["mediaState"] == "OBS_MEDIA_STATE_PLAYING"
                        ? "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_PAUSE" : "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_PLAY",
                };
                await Obs("TriggerMediaInputAction", new() { ["inputName"] = input, ["mediaAction"] = action });
                break;
            }
            case "obs.collection": await Obs("SetCurrentSceneCollection", new() { ["sceneCollectionName"] = Required(k.Arg("name"), L.ErrNoName) }); break;
            case "obs.profile": await Obs("SetCurrentProfile", new() { ["profileName"] = Required(k.Arg("name"), L.ErrNoName) }); break;

            // Discord lets only approved apps control it directly; its own global keybinds do the same job.
            case "discord.mute":
            case "discord.deafen":
            case "discord.voiceactivity":
            case "discord.streamer":
            case "discord.overlay":
            case "discord.overlaylock":
                NativeInput.Shortcut(Required(k.Arg("keys"), L.ErrNoShortcut));
                break;
            case "discord.ptt": case "discord.ptm": break; // act while the finger rests on the key (Hold), not on the tap
            case "discord.channel": Shell(DiscordLink(k.Arg("link"))); break;

            case "flow.multi":
                foreach (var step in k.Steps ?? []) await RunOne(step);
                break;
            case "flow.toggle":
            case "flow.carousel":
                if (k.Steps is { Count: > 0 } states)
                {
                    int i = _toggles.GetValueOrDefault(k) % states.Count;
                    _toggles[k] = i + 1;
                    await RunOne(states[i]);
                }
                break;
            case "flow.delay":
                if (int.TryParse(k.Arg("ms"), out int ms)) await Task.Delay(Math.Clamp(ms, 0, 60_000));
                break;
        }
    }

    Task<System.Text.Json.Nodes.JsonNode?> Obs(string request, System.Text.Json.Nodes.JsonObject? data = null)
    {
        var (address, port, password) = host.ObsConnection;
        return ObsClient.Request(address, port, password, request, data);
    }

    /// <summary>
    /// Push-to-talk: the key's shortcut goes down when the finger touches the key and up when it lifts or moves.
    /// Returns what to call on release, or null when the key does not act while held.
    /// </summary>
    public static Action? PressWhileHeld(KeyConfig key)
    {
        if (ActionCatalog.Find(key.Kind)?.WhileHeld != true) return null;
        var keys = key.Arg("keys");
        if (NativeInput.ShortcutKeys(keys).Count == 0) return null;
        NativeInput.Hold(keys, down: true);
        return () => NativeInput.Hold(keys, down: false);
    }

    /// <summary>
    /// A channel or conversation link copied in Discord ("Copy Link": https://discord.com/channels/SERVER/CHANNEL, or
    /// …/channels/@me/ID) as the app link that opens it in the Discord app. Only the numbers are kept: nothing else of
    /// the text reaches the shell.
    /// </summary>
    public static string DiscordLink(string link)
    {
        var m = System.Text.RegularExpressions.Regex.Match(link.Trim(), @"channels/(@me|\d{1,20})/(\d{1,20})(?:/(\d{1,20}))?");
        if (!m.Success) throw new FormatException(L.ErrDiscordLink);
        return "discord://-/channels/" + m.Groups[1].Value + "/" + m.Groups[2].Value + (m.Groups[3].Success ? "/" + m.Groups[3].Value : "");
    }

    /// <summary>The process name of a program chosen as a file or shortcut, or typed ("Spotify").</summary>
    static string ProgramName(string path)
    {
        path = Required(path, L.ErrNoProgram);
        if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) path = ShellLink.Target(path) ?? path;
        return AppVolume.ProcessName(path);
    }

    static string Required(string value, string error) => value.Trim().Length > 0 ? value.Trim() : throw new InvalidOperationException(error);

    /// <summary>Asks a program to close as its own close button would (no forced kill); empty = the window in front (Alt+F4).</summary>
    static void CloseProgram(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) { NativeInput.Chord(NativeInput.VK_MENU, 0x73 /* F4 */); return; }
        if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) path = ShellLink.Target(path) ?? path;
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
        try
        {
            if (processes.Length == 0) throw new InvalidOperationException(L.F(L.ErrNotRunning, Path.GetFileName(path)));
            foreach (var p in processes) p.CloseMainWindow();
        }
        finally { foreach (var p in processes) p.Dispose(); }
    }

    static void Shell(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) throw new InvalidOperationException(L.ErrNothingToOpen);
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
    }

    /// <summary>Only web addresses: a typed "example.com" becomes https, other schemes are refused.</summary>
    static string NormaliseUrl(string url)
    {
        url = url.Trim();
        if (!url.Contains("://")) url = "https://" + url;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) throw new FormatException(L.ErrBadUrl);
        return u.AbsoluteUri;
    }
}
