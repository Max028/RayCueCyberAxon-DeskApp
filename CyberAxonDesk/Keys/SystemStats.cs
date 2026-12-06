using System.Runtime.InteropServices;

namespace CyberAxonDesk.Keys;

/// <summary>Processor use and temperature as last read; null where Windows does not give it.</summary>
public sealed record SystemReading(double? Cpu, double? Ram, double? Temperature);

/// <summary>
/// CPU use, memory use and temperature, through Windows' own performance counters (PDH) and GlobalMemoryStatusEx:
/// no packages, no administrator rights. CPU is "% Processor Utility", the figure Task Manager shows. Temperature is the
/// hottest ACPI thermal zone: many PCs report one, some a fixed value, some none (then the key shows "--").
/// </summary>
public sealed class SystemStats : IDisposable
{
    readonly IntPtr _query, _cpu, _temperature;

    public SystemStats()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0) { _query = IntPtr.Zero; return; }
        if (PdhAddEnglishCounter(_query, @"\Processor Information(_Total)\% Processor Utility", IntPtr.Zero, out _cpu) != 0) _cpu = IntPtr.Zero;
        if (PdhAddEnglishCounter(_query, @"\Thermal Zone Information(*)\Temperature", IntPtr.Zero, out _temperature) != 0) _temperature = IntPtr.Zero;
        PdhCollectQueryData(_query); // rates need two samples: the first read comes a second later
    }

    public SystemReading Read()
    {
        double? cpu = null, temperature = null;
        if (_query != IntPtr.Zero && PdhCollectQueryData(_query) == 0)
        {
            if (_cpu != IntPtr.Zero && PdhGetFormattedCounterValue(_cpu, PDH_FMT_DOUBLE, IntPtr.Zero, out var v) == 0 && v.CStatus is 0 or 1)
                cpu = Math.Clamp(v.Value, 0, 100); // above 100 with turbo boost; Task Manager caps it too
            if (_temperature != IntPtr.Zero && Hottest(_temperature) is { } kelvin && kelvin > 200) temperature = kelvin - 273.15;
        }
        var memory = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        double? ram = GlobalMemoryStatusEx(ref memory) ? memory.dwMemoryLoad : null;
        return new SystemReading(cpu, ram, temperature);
    }

    /// <summary>The highest value among a wildcard counter's instances (one per thermal zone).</summary>
    static double? Hottest(IntPtr counter)
    {
        uint size = 0;
        int status = PdhGetFormattedCounterArray(counter, PDH_FMT_DOUBLE, ref size, out _, IntPtr.Zero);
        if (status != PDH_MORE_DATA || size == 0) return null;
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(counter, PDH_FMT_DOUBLE, ref size, out uint count, buffer) != 0) return null;
            double? max = null;
            int itemSize = IntPtr.Size + Marshal.SizeOf<PDH_FMT_COUNTERVALUE>();
            for (int i = 0; i < count; i++)
            {
                var value = Marshal.PtrToStructure<PDH_FMT_COUNTERVALUE>(buffer + i * itemSize + IntPtr.Size);
                if (value.CStatus is 0 or 1 && (max == null || value.Value > max)) max = value.Value;
            }
            return max;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero) PdhCloseQuery(_query);
    }

    const uint PDH_FMT_DOUBLE = 0x200;
    const int PDH_MORE_DATA = unchecked((int)0x800007D2);

    [StructLayout(LayoutKind.Explicit)]
    struct PDH_FMT_COUNTERVALUE { [FieldOffset(0)] public uint CStatus; [FieldOffset(8)] public double Value; }

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string? source, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")] static extern int PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out PDH_FMT_COUNTERVALUE value);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")]
    static extern int PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);
    [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr query);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);
}
