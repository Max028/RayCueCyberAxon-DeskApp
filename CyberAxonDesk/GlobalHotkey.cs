using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace CyberAxonDesk;

/// <summary>
/// A keyboard shortcut that works in every program (Settings → "Shortcut to open the app"), through RegisterHotKey on
/// a message-only window: it exists even while the main window has never been shown (started in the tray).
/// Windows gives a combination to one program only: Set returns false when another one holds it.
/// </summary>
public sealed class GlobalHotkey : IDisposable
{
    const int WM_HOTKEY = 0x0312, Id = 1;
    const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

    readonly HwndSource _window = new(new HwndSourceParameters("CyberAxonDesk.Hotkey") { ParentWindow = new IntPtr(-3) /* HWND_MESSAGE */ });
    readonly Action _pressed;
    bool _registered;

    public GlobalHotkey(Action pressed)
    {
        _pressed = pressed;
        _window.AddHook(Hook);
    }

    /// <summary>Registers the shortcut ("Ctrl+Alt+D"), replacing the previous one; empty removes it. False: not valid, or taken.</summary>
    public bool Set(string shortcut)
    {
        if (_registered) UnregisterHotKey(_window.Handle, Id);
        _registered = false;
        if (string.IsNullOrWhiteSpace(shortcut)) return true;
        if (!TryParse(shortcut, out uint mods, out uint vk)) return false;
        _registered = RegisterHotKey(_window.Handle, Id, mods | MOD_NOREPEAT, vk);
        return _registered;
    }

    /// <summary>
    /// A stored shortcut as RegisterHotKey wants it: at least one of Ctrl, Alt, Shift, Win, and exactly one other key.
    /// Shift alone is refused: Shift+letter is how capitals are typed.
    /// </summary>
    public static bool TryParse(string shortcut, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        foreach (var part in shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl": mods |= MOD_CONTROL; break;
                case "alt": mods |= MOD_ALT; break;
                case "shift": mods |= MOD_SHIFT; break;
                case "win": mods |= MOD_WIN; break;
                default:
                    if (vk != 0 || !Enum.TryParse<Key>(part, true, out var key)) return false;
                    vk = (uint)KeyInterop.VirtualKeyFromKey(key);
                    if (vk == 0) return false;
                    break;
            }
        }
        return vk != 0 && (mods & ~MOD_SHIFT) != 0;
    }

    IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam == Id) { handled = true; _pressed(); }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_registered) UnregisterHotKey(_window.Handle, Id);
        _registered = false;
        _window.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
