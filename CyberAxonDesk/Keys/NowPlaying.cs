using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace CyberAxonDesk.Keys;

/// <summary>What Windows says is playing (the media overlay's own source): title, artist, cover, playing or paused.</summary>
public sealed record Track(string Title, string Artist, bool Playing, BitmapSource? Cover);

/// <summary>
/// Reads Windows' "now playing" session (GlobalSystemMediaTransportControlsSessionManager, the one behind the volume
/// overlay: Spotify, browsers, the Media Player…) with a few WinRT calls by hand, so the app needs neither the Windows
/// SDK projection (about 25 MB more in the exe) nor a package. Interface ids and method slots were read from
/// C:\Windows\System32\WinMetadata\Windows.Media.winmd, Windows.Storage.winmd and Windows.Foundation.winmd (2026-12-05).
/// Every call runs on a thread-pool (MTA) thread.
/// </summary>
public static class NowPlaying
{
    static readonly Guid IID_ManagerStatics = new("2050C4EE-11A0-57DE-AED7-C97C70338245");
    static readonly Guid IID_AsyncInfo = new("00000036-0000-0000-C000-000000000046");
    static readonly Guid IID_IStream = new("0000000C-0000-0000-C000-000000000046");
    const string ManagerClass = "Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager";

    // Slots (IUnknown 0-2, IInspectable 3-5): Statics.RequestAsync 6 · Manager.GetCurrentSession 6 ·
    // Session.TryGetMediaPropertiesAsync 7, GetPlaybackInfo 9 · Properties.get_Title 6, get_Artist 9, get_Thumbnail 15 ·
    // PlaybackInfo.get_PlaybackStatus 7 (4 = playing) · StreamReference.OpenReadAsync 6 ·
    // IAsyncOperation<T>.GetResults 8 · IAsyncInfo.get_Status 7 (0 started, 1 completed).

    /// <summary>The current track, or null when nothing is playing or paused (or Windows has no session).</summary>
    public static Task<Track?> Current() => Task.Run(Read);

    static async Task<Track?> Read()
    {
        IntPtr statics = IntPtr.Zero, manager = IntPtr.Zero, session = IntPtr.Zero, props = IntPtr.Zero, info = IntPtr.Zero;
        try
        {
            var iid = IID_ManagerStatics;
            using (var cls = new HString(ManagerClass))
                if (RoGetActivationFactory(cls.Handle, ref iid, out statics) != 0) return null;
            manager = await Await(Ptr(statics, 6));
            if (manager == IntPtr.Zero || Call(manager, 6, out session) != 0 || session == IntPtr.Zero) return null;
            props = await Await(Ptr(session, 7));
            if (props == IntPtr.Zero) return null;
            bool playing = Call(session, 9, out info) == 0 && info != IntPtr.Zero && CallInt(info, 7) == 4;
            var title = Str(props, 6);
            var artist = Str(props, 9);
            if (title.Length == 0 && artist.Length == 0) return null;
            return new Track(title, artist, playing, await Cover(props));
        }
        catch (Exception e) when (e is COMException or InvalidCastException or TimeoutException or NotSupportedException or IOException or FileFormatException)
        {
            return null;
        }
        finally
        {
            foreach (var p in new[] { info, props, session, manager, statics }) if (p != IntPtr.Zero) Marshal.Release(p);
        }
    }

    /// <summary>The cover art, decoded and frozen; null when the player gives none.</summary>
    static async Task<BitmapSource?> Cover(IntPtr props)
    {
        if (Call(props, 15, out var reference) != 0 || reference == IntPtr.Zero) return null;
        IntPtr stream = IntPtr.Zero;
        try
        {
            stream = await Await(Ptr(reference, 6));
            if (stream == IntPtr.Zero) return null;
            var iid = IID_IStream;
            if (CreateStreamOverRandomAccessStream(stream, ref iid, out var com) != 0) return null;
            var bytes = ReadAll((System.Runtime.InteropServices.ComTypes.IStream)com);
            Marshal.ReleaseComObject(com);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 216;
            bmp.StreamSource = new MemoryStream(bytes);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        finally
        {
            if (stream != IntPtr.Zero) Marshal.Release(stream);
            Marshal.Release(reference);
        }
    }

    static byte[] ReadAll(System.Runtime.InteropServices.ComTypes.IStream s)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[64 * 1024];
        var read = Marshal.AllocHGlobal(sizeof(int));
        try
        {
            while (true)
            {
                s.Read(buffer, buffer.Length, read);
                int n = Marshal.ReadInt32(read);
                if (n <= 0) break;
                ms.Write(buffer, 0, n);
                if (ms.Length > 8 * 1024 * 1024) break; // a cover, not a film
            }
        }
        finally { Marshal.FreeHGlobal(read); }
        return ms.ToArray();
    }

    /// <summary>Waits for a WinRT IAsyncOperation (polling IAsyncInfo.Status, at most 3 s) and returns GetResults.</summary>
    static async Task<IntPtr> Await(IntPtr operation)
    {
        if (operation == IntPtr.Zero) return IntPtr.Zero;
        try
        {
            var iid = IID_AsyncInfo;
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(operation, in iid, out var asyncInfo));
            try
            {
                var until = DateTime.UtcNow.AddSeconds(3);
                int status;
                while ((status = CallInt(asyncInfo, 7)) == 0)
                {
                    if (DateTime.UtcNow > until) throw new TimeoutException();
                    await Task.Delay(15).ConfigureAwait(false);
                }
                if (status != 1) return IntPtr.Zero; // canceled or failed
            }
            finally { Marshal.Release(asyncInfo); }
            Marshal.ThrowExceptionForHR(Call(operation, 8, out var result));
            return result;
        }
        finally { Marshal.Release(operation); }
    }

    // ---- raw vtable calls ---------------------------------------------------------------------------------

    delegate int OutPtr(IntPtr self, out IntPtr value);
    delegate int OutInt(IntPtr self, out int value);

    static T Slot<T>(IntPtr obj, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), slot * IntPtr.Size));

    static int Call(IntPtr obj, int slot, out IntPtr value) => Slot<OutPtr>(obj, slot)(obj, out value);

    static IntPtr Ptr(IntPtr obj, int slot)
    {
        Marshal.ThrowExceptionForHR(Call(obj, slot, out var value));
        return value;
    }

    static int CallInt(IntPtr obj, int slot)
    {
        Marshal.ThrowExceptionForHR(Slot<OutInt>(obj, slot)(obj, out int value));
        return value;
    }

    static string Str(IntPtr obj, int slot)
    {
        if (Call(obj, slot, out var h) != 0 || h == IntPtr.Zero) return "";
        try { return Marshal.PtrToStringUni(WindowsGetStringRawBuffer(h, out uint length), (int)length).Trim(); }
        finally { WindowsDeleteString(h); }
    }

    sealed class HString : IDisposable
    {
        public IntPtr Handle;
        public HString(string s) => Marshal.ThrowExceptionForHR(WindowsCreateString(s, s.Length, out Handle));
        public void Dispose() => WindowsDeleteString(Handle);
    }

    [DllImport("combase.dll", PreserveSig = true)] static extern int RoGetActivationFactory(IntPtr classId, ref Guid iid, out IntPtr factory);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int length, out IntPtr hstring);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr hstring);
    [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out uint length);
    [DllImport("shcore.dll")] static extern int CreateStreamOverRandomAccessStream([MarshalAs(UnmanagedType.IUnknown)] object randomAccessStream, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object stream);
    static int CreateStreamOverRandomAccessStream(IntPtr ras, ref Guid iid, out object stream) =>
        CreateStreamOverRandomAccessStream(Marshal.GetObjectForIUnknown(ras), ref iid, out stream);
}
