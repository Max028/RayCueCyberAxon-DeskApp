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
    }

    /// <summary>Toggle keys remember which state runs next, per key, until the app restarts.</summary>
    readonly Dictionary<KeyConfig, int> _toggles = new(ReferenceEqualityComparer.Instance);
    readonly MediaPlayer _player = new();

    public async Task Run(KeyConfig key)
    {
        try { await RunOne(key); }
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
            case "page.go": if (int.TryParse(k.Arg("page"), out int p)) host.GoToPage(p - 1, false); break;
            case "screen.saver": host.ShowScreen(Device.ScreenMode.Screensaver); break;
            case "screen.gif": host.ShowScreen(Device.ScreenMode.Gif); break;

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
                break;
            case "audio.play":
                _player.Open(new Uri(Path.GetFullPath(k.Arg("file"))));
                _player.Play();
                break;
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

            // Discord lets only approved apps control it directly; its own global keybinds do the same job.
            case "discord.mute":
            case "discord.deafen":
                NativeInput.Shortcut(Required(k.Arg("keys"), L.ErrNoShortcut));
                break;

            case "flow.multi":
                foreach (var step in k.Steps ?? []) await RunOne(step);
                break;
            case "flow.toggle":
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

    Task Obs(string request, System.Text.Json.Nodes.JsonObject? data = null)
    {
        var (address, port, password) = host.ObsConnection;
        return ObsClient.Request(address, port, password, request, data);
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
