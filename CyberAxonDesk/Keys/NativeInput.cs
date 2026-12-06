using System.Runtime.InteropServices;
using System.Windows.Input;

namespace CyberAxonDesk.Keys;

/// <summary>Keyboard input, media keys and the microphone mute, through the plain Windows APIs.</summary>
public static class NativeInput
{
    public const ushort VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B;
    public const ushort VK_VOLUME_MUTE = 0xAD, VK_VOLUME_DOWN = 0xAE, VK_VOLUME_UP = 0xAF;
    public const ushort VK_MEDIA_NEXT = 0xB0, VK_MEDIA_PREV = 0xB1, VK_MEDIA_STOP = 0xB2, VK_MEDIA_PLAY_PAUSE = 0xB3;

    /// <summary>Presses the keys in order and releases them in reverse (a shortcut such as Ctrl+Shift+Esc).</summary>
    public static void Chord(params ushort[] vks)
    {
        var inputs = new List<INPUT>();
        foreach (var vk in vks) inputs.Add(KeyInput(vk, false));
        for (int i = vks.Length - 1; i >= 0; i--) inputs.Add(KeyInput(vks[i], true));
        Send(inputs);
    }

    /// <summary>Types text as Unicode characters, independent of the keyboard layout.</summary>
    public static void Type(string text)
    {
        var inputs = new List<INPUT>();
        foreach (char c in text.Replace("\r\n", "\n"))
        {
            if (c == '\n') { inputs.Add(KeyInput(0x0D, false)); inputs.Add(KeyInput(0x0D, true)); continue; }
            inputs.Add(Unicode(c, false));
            inputs.Add(Unicode(c, true));
        }
        Send(inputs);
    }

    /// <summary>Parses a shortcut as stored in the profile ("Ctrl+Shift+Esc") and sends it.</summary>
    public static void Shortcut(string text)
    {
        var vks = ShortcutKeys(text);
        if (vks.Count > 0) Chord(vks.ToArray());
    }

    /// <summary>
    /// Holds a shortcut down (Discord push-to-talk while the finger rests on the D3) or lets it go, in reverse order.
    /// </summary>
    public static void Hold(string text, bool down)
    {
        var vks = ShortcutKeys(text);
        if (!down) vks.Reverse();
        Send(vks.Select(vk => KeyInput(vk, up: !down)).ToList());
    }

    /// <summary>The virtual-key codes of a stored shortcut, modifiers first; unknown parts are skipped.</summary>
    public static List<ushort> ShortcutKeys(string text)
    {
        var vks = new List<ushort>();
        foreach (var part in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            ushort vk = part.ToLowerInvariant() switch
            {
                "ctrl" => VK_CONTROL,
                "shift" => VK_SHIFT,
                "alt" => VK_MENU,
                "win" => VK_LWIN,
                _ => Enum.TryParse<Key>(part, true, out var k) ? (ushort)KeyInterop.VirtualKeyFromKey(k) : (ushort)0,
            };
            if (vk != 0) vks.Add(vk);
        }
        return vks;
    }

    /// <summary>Shortcut text for a key press in the editor, modifiers first ("Ctrl+Shift+S").</summary>
    public static string Describe(ModifierKeys mods, Key key)
    {
        var parts = new List<string>();
        if (mods.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (mods.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (mods.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (mods.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        if (key is not (Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.System))
            parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    /// <summary>A click or a wheel step at the pointer's current position ("left", "double", "right", "middle", "wheelup", "wheeldown").</summary>
    public static void Mouse(string kind)
    {
        const uint LEFTDOWN = 0x02, LEFTUP = 0x04, RIGHTDOWN = 0x08, RIGHTUP = 0x10, MIDDLEDOWN = 0x20, MIDDLEUP = 0x40, WHEEL = 0x800;
        const int WHEEL_DELTA = 120;
        var inputs = new List<INPUT>();
        void Add(uint flags, int data = 0) => inputs.Add(new INPUT { type = 0, u = new InputUnion { mi = new MOUSEINPUT { dwFlags = flags, mouseData = unchecked((uint)data) } } });
        switch (kind)
        {
            case "double": Add(LEFTDOWN); Add(LEFTUP); Add(LEFTDOWN); Add(LEFTUP); break;
            case "right": Add(RIGHTDOWN); Add(RIGHTUP); break;
            case "middle": Add(MIDDLEDOWN); Add(MIDDLEUP); break;
            case "wheelup": Add(WHEEL, WHEEL_DELTA); break;
            case "wheeldown": Add(WHEEL, -WHEEL_DELTA); break;
            default: Add(LEFTDOWN); Add(LEFTUP); break;
        }
        Send(inputs);
    }

    [DllImport("user32.dll")] public static extern bool LockWorkStation();

    // ---- SendInput ---------------------------------------------------------------------------------

    static INPUT KeyInput(ushort vk, bool up) => new()
    {
        type = 1,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = (up ? 2u : 0u) | (IsExtended(vk) ? 1u : 0u) } },
    };

    static INPUT Unicode(char c, bool up) => new()
    {
        type = 1,
        u = new InputUnion { ki = new KEYBDINPUT { wScan = c, dwFlags = 4u | (up ? 2u : 0u) } },
    };

    static bool IsExtended(ushort vk) => vk is >= 0x21 and <= 0x2E or VK_LWIN or >= 0xAD and <= 0xB3;

    static void Send(List<INPUT> inputs)
    {
        if (inputs.Count > 0) SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
    }

    [StructLayout(LayoutKind.Sequential)]
    struct INPUT { public uint type; public InputUnion u; }

    [StructLayout(LayoutKind.Explicit)]
    struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, INPUT[] inputs, int size);

    // ---- microphone mute (Core Audio) --------------------------------------------------------------

    /// <summary>Whether the default recording device is muted (for the microphone key's face); null when there is none.</summary>
    public static bool? MicrophoneMuted() => WithMicrophone(volume =>
    {
        Marshal.ThrowExceptionForHR(volume.GetMute(out bool muted));
        return muted;
    });

    static bool? WithMicrophone(Func<IAudioEndpointVolume, bool> act)
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        try
        {
            if (enumerator.GetDefaultAudioEndpoint(1 /* eCapture */, 0 /* eConsole */, out var device) != 0) return null;
            try
            {
                var iid = typeof(IAudioEndpointVolume).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, 1 /* CLSCTX_INPROC */, IntPtr.Zero, out var o));
                var volume = (IAudioEndpointVolume)o;
                try { return act(volume); }
                finally { Marshal.ReleaseComObject(volume); }
            }
            finally { Marshal.ReleaseComObject(device); }
        }
        finally { Marshal.ReleaseComObject(enumerator); }
    }

    /// <summary>Toggles the mute of the default recording device; returns the new state, null when there is none.</summary>
    public static bool? ToggleMicrophone()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        try
        {
            if (enumerator.GetDefaultAudioEndpoint(1 /* eCapture */, 0 /* eConsole */, out var device) != 0) return null;
            var iid = typeof(IAudioEndpointVolume).GUID;
            Marshal.ThrowExceptionForHR(device.Activate(ref iid, 1 /* CLSCTX_INPROC */, IntPtr.Zero, out var o));
            var volume = (IAudioEndpointVolume)o;
            Marshal.ThrowExceptionForHR(volume.GetMute(out bool muted));
            var ctx = Guid.Empty;
            Marshal.ThrowExceptionForHR(volume.SetMute(!muted, ref ctx));
            Marshal.ReleaseComObject(volume);
            Marshal.ReleaseComObject(device);
            return !muted;
        }
        finally { Marshal.ReleaseComObject(enumerator); }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
