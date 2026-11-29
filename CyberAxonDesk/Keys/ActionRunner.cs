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
    }

    /// <summary>Toggle keys remember which state runs next, per key, until the app restarts.</summary>
    readonly Dictionary<KeyConfig, int> _toggles = new(ReferenceEqualityComparer.Instance);
    readonly MediaPlayer _player = new();

    public async Task Run(KeyConfig key)
    {
        try { await RunOne(key); }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or FormatException)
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

            case "win.open": Shell(k.Arg("path")); break;
            case "win.web": Shell(NormaliseUrl(k.Arg("url"))); break;
            case "win.hotkey": NativeInput.Shortcut(k.Arg("keys")); break;
            case "win.text": NativeInput.Type(k.Arg("text")); break;
            case "win.desktop": NativeInput.Chord(NativeInput.VK_LWIN, 0x44 /* D */); break;
            case "win.lock": NativeInput.LockWorkStation(); break;
            case "win.screenshot": NativeInput.Chord(NativeInput.VK_LWIN, NativeInput.VK_SHIFT, 0x53 /* S */); break;
            case "win.taskmgr": NativeInput.Chord(NativeInput.VK_CONTROL, NativeInput.VK_SHIFT, 0x1B /* Esc */); break;
            case "win.explorer": NativeInput.Chord(NativeInput.VK_LWIN, 0x45 /* E */); break;
            case "win.calc": Shell("calc.exe"); break;
            case "win.settings": Shell("ms-settings:"); break;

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
