using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CyberAxonDesk.Device;

/// <summary>
/// The D3's vendor HID interface (MI_00, standard Windows HID driver, report ID 0): 1024-byte output reports carry
/// commands and data, 512-byte input reports carry acknowledgements and touches. A background loop reads every input
/// report and hands it to <see cref="Received"/>. Writes are serialised by the caller (D3Device).
/// </summary>
public sealed class D3Transport : IDisposable
{
    const int OutputLength = 1 + D3Protocol.PayloadBytes;
    const int InputLength = 1 + D3Protocol.InputBytes;

    readonly SafeFileHandle _handle;
    readonly FileStream _stream;
    readonly CancellationTokenSource _stop = new();

    /// <summary>Raised on the reader thread for every input report (payload without the report ID).</summary>
    public event Action<byte[]>? Received;
    /// <summary>Raised once, on the reader thread, when the device goes away.</summary>
    public event Action? Lost;

    /// <summary>
    /// USB IDs opened besides the D3's, only when the user opts in (settings "ExtraDevices" or --device=): the D5 is
    /// sold as the same hardware but nobody has tested it here. Set once at startup.
    /// </summary>
    public static IReadOnlyList<(ushort Vid, ushort Pid)> ExtraIds { get; set; } = [];

    static IEnumerable<(ushort Vid, ushort Pid)> AcceptedIds => ExtraIds.Prepend((D3Protocol.VendorId, D3Protocol.ProductId));

    /// <summary>The USB ID of the device opened.</summary>
    public (ushort Vid, ushort Pid) Id { get; }
    /// <summary>True for an opted-in model other than the D3.</summary>
    public bool IsExperimental => Id != (D3Protocol.VendorId, D3Protocol.ProductId);

    D3Transport(SafeFileHandle handle, (ushort, ushort) id)
    {
        _handle = handle;
        Id = id;
        _stream = new FileStream(handle, FileAccess.ReadWrite, OutputLength, isAsync: true);
    }

    /// <summary>Opens the D3 if it is plugged in. Throws when it is there but another program holds it exclusively.</summary>
    public static D3Transport? TryOpen()
    {
        bool busy = false;
        foreach (var path in EnumerateCandidates())
        {
            var h = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE,
                Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h.IsInvalid) { busy = true; continue; }
            if (Match(h) is not { } id) { h.Dispose(); continue; }
            var t = new D3Transport(h, id);
            t.StartReading();
            return t;
        }
        if (busy) throw new IOException(L.ErrDeviceBusy);
        return null;
    }

    public void Send(byte[] payload)
    {
        if (payload.Length != D3Protocol.PayloadBytes) throw new ArgumentException("Payload must be 1024 bytes.");
        var report = new byte[OutputLength];
        payload.CopyTo(report, 1);
        _stream.Write(report, 0, report.Length);
    }

    void StartReading()
    {
        var thread = new Thread(ReadLoop) { IsBackground = true, Name = "D3 input" };
        thread.Start();
    }

    void ReadLoop()
    {
        var buffer = new byte[InputLength];
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                int n = _stream.ReadAsync(buffer, 0, InputLength, _stop.Token).GetAwaiter().GetResult();
                if (n <= 1) throw new IOException("Device gone.");
                Received?.Invoke(buffer[1..n]);
            }
        }
        catch (Exception) when (_stop.IsCancellationRequested) { }
        catch (Exception) { Lost?.Invoke(); }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _stream.Dispose(); } catch (IOException) { }
        _handle.Dispose();
    }

    /// <summary>
    /// An accepted VID and PID plus the report sizes of the D3's vendor interface (opted-in models must have the same):
    /// keyboard interfaces and every other device are never opened.
    /// </summary>
    static (ushort, ushort)? Match(SafeFileHandle h)
    {
        var a = new Native.HIDD_ATTRIBUTES { Size = Marshal.SizeOf<Native.HIDD_ATTRIBUTES>() };
        if (!Native.HidD_GetAttributes(h, ref a) || !AcceptedIds.Contains((a.VendorID, a.ProductID))) return null;
        return HasD3Reports(h) ? (a.VendorID, a.ProductID) : null;
    }

    static bool HasD3Reports(SafeFileHandle h)
    {
        if (!Native.HidD_GetPreparsedData(h, out var data)) return false;
        try
        {
            return Native.HidP_GetCaps(data, out var caps) == Native.HIDP_STATUS_SUCCESS &&
                   caps.InputReportByteLength == InputLength && caps.OutputReportByteLength == OutputLength;
        }
        finally { Native.HidD_FreePreparsedData(data); }
    }

    /// <summary>True when a D3 is plugged in, without opening it.</summary>
    public static bool IsPresent() => EnumerateCandidates().Count > 0;

    static List<string> EnumerateCandidates()
    {
        var paths = new List<string>();
        Native.HidD_GetHidGuid(out var guid);
        var set = Native.SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
        if (set == new IntPtr(-1)) return paths;
        try
        {
            var data = new Native.SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<Native.SP_DEVICE_INTERFACE_DATA>() };
            for (uint i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref data); i++)
            {
                Native.SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out int size, IntPtr.Zero);
                if (size <= 0) continue;
                var detail = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (Native.SetupDiGetDeviceInterfaceDetail(set, ref data, detail, size, out _, IntPtr.Zero))
                    {
                        var path = Marshal.PtrToStringUni(detail + 4);
                        // Cheap pre-filter; the interface itself is checked before it is used.
                        if (path != null && AcceptedIds.Any(id => path.Contains($"vid_{id.Vid:x4}&pid_{id.Pid:x4}&mi_00", StringComparison.OrdinalIgnoreCase))) paths.Add(path);
                    }
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { Native.SetupDiDestroyDeviceInfoList(set); }
        return paths;
    }

    static class Native
    {
        public const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;
        public const uint DIGCF_PRESENT = 0x2, DIGCF_DEVICEINTERFACE = 0x10;
        public const int HIDP_STATUS_SUCCESS = 0x00110000;

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES { public int Size; public ushort VendorID, ProductID, VersionNumber; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
                NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
        [DllImport("hid.dll")] public static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr data, out HIDP_CAPS caps);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid guid, uint index, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, int size, out int required, IntPtr info);
        [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    }
}
