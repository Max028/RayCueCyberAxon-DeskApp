using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace CyberAxonDesk.Keys;

/// <summary>
/// The volume of one program (its audio sessions on the default playback device), as in Windows' Volume Mixer.
/// A program plays through one or more sessions (a browser often has several): all of them are changed together.
/// Core Audio through COM, no packages. A program that is not playing anything has no session: the action says so.
/// </summary>
public static class AppVolume
{
    /// <summary>Changes the volume by <paramref name="delta"/> (-1..1); returns the new level 0..1, or null when the program has no session.</summary>
    public static float? Change(string program, float delta)
    {
        float? level = null;
        Each(program, v =>
        {
            Marshal.ThrowExceptionForHR(v.GetMasterVolume(out float now));
            float next = Math.Clamp(now + delta, 0f, 1f);
            var ctx = Guid.Empty;
            Marshal.ThrowExceptionForHR(v.SetMasterVolume(next, ref ctx));
            if (next > 0) { Marshal.ThrowExceptionForHR(v.SetMute(false, ref ctx)); }
            level = next;
        });
        return level;
    }

    /// <summary>Mutes or unmutes the program (following its first session); returns the new state, or null without a session.</summary>
    public static bool? ToggleMute(string program)
    {
        bool? target = null;
        Each(program, v =>
        {
            if (target == null) { Marshal.ThrowExceptionForHR(v.GetMute(out bool muted)); target = !muted; }
            var ctx = Guid.Empty;
            Marshal.ThrowExceptionForHR(v.SetMute(target.Value, ref ctx));
        });
        return target;
    }

    /// <summary>"C:\...\Spotify.exe", "Spotify.exe" or "Spotify" all name the process "Spotify".</summary>
    public static string ProcessName(string program) => Path.GetFileNameWithoutExtension(program.Trim());

    static void Each(string program, Action<ISimpleAudioVolume> act)
    {
        var name = ProcessName(program);
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        try
        {
            if (enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out var device) != 0) return;
            try
            {
                var iid = typeof(IAudioSessionManager2).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref iid, 1 /* CLSCTX_INPROC */, IntPtr.Zero, out var o));
                var manager = (IAudioSessionManager2)o;
                try
                {
                    Marshal.ThrowExceptionForHR(manager.GetSessionEnumerator(out var sessions));
                    try
                    {
                        Marshal.ThrowExceptionForHR(sessions.GetCount(out int count));
                        for (int i = 0; i < count; i++)
                        {
                            if (sessions.GetSession(i, out var control) != 0) continue;
                            try
                            {
                                var control2 = (IAudioSessionControl2)control;
                                if (control2.GetProcessId(out uint pid) != 0 || pid == 0 || !Matches(pid, name)) continue;
                                act((ISimpleAudioVolume)control);
                            }
                            finally { Marshal.ReleaseComObject(control); }
                        }
                    }
                    finally { Marshal.ReleaseComObject(sessions); }
                }
                finally { Marshal.ReleaseComObject(manager); }
            }
            finally { Marshal.ReleaseComObject(device); }
        }
        finally { Marshal.ReleaseComObject(enumerator); }
    }

    static bool Matches(uint pid, string name)
    {
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return string.Equals(p.ProcessName, name, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { return false; } // the process has just ended
    }

    // ---- COM declarations (Core Audio sessions) -----------------------------------------------------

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

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, int flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, int flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        // IAudioSessionControl
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, ref Guid ctx);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, ref Guid ctx);
        [PreserveSig] int GetGroupingParam(out Guid group);
        [PreserveSig] int SetGroupingParam(ref Guid group, ref Guid ctx);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr client);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr client);
        // IAudioSessionControl2
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint pid);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
