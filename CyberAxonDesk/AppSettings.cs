using System.IO;
using System.Text.Json;
using CyberAxonDesk.Device;
using Microsoft.Win32;

namespace CyberAxonDesk;

/// <summary>Persisted app settings. Portable: lives next to the exe when that folder is writable, else in LocalAppData.</summary>
public sealed class AppSettings
{
    /// <summary>UI language code (one of Languages); empty follows the Windows display language.</summary>
    public string Language { get; set; } = "";
    /// <summary>The D3 placed with its screen on the left (the official app's "Left", the usual way); false = turned round, screen on the right.</summary>
    public bool PortsLeft { get; set; } = true;
    /// <summary>Screen brightness in percent (MinBrightness-100).</summary>
    public int Brightness { get; set; } = 100;
    /// <summary>Lowest brightness offered: below it the screen looks off.</summary>
    public const int MinBrightness = 5;
    /// <summary>What the screen shows when the D3 connects: "screensaver", "keys" or "gif".</summary>
    public string StartScreen { get; set; } = "screensaver";
    /// <summary>
    /// Opt-in for untested models said to share the D3's hardware (the CyberAxon D5): USB IDs written as "VVVV:PPPP" (hex).
    /// Empty by default, so only the D3 is ever opened. Also accepted once from the command line: --device=VVVV:PPPP.
    /// </summary>
    public List<string> ExtraDevices { get; set; } = [];

    /// <summary>The extra devices from settings.json and the command line, parsed; malformed entries are skipped.</summary>
    public IReadOnlyList<(ushort Vid, ushort Pid)> ExtraDeviceIds()
    {
        var cli = Environment.GetCommandLineArgs().Where(a => a.StartsWith("--device=", StringComparison.OrdinalIgnoreCase)).Select(a => a[9..]);
        var ids = new List<(ushort, ushort)>();
        foreach (var entry in ExtraDevices.Concat(cli))
        {
            var parts = entry.Trim().Split(':');
            if (parts.Length == 2 &&
                ushort.TryParse(parts[0], System.Globalization.NumberStyles.HexNumber, null, out var vid) &&
                ushort.TryParse(parts[1], System.Globalization.NumberStyles.HexNumber, null, out var pid) &&
                !ids.Contains((vid, pid)))
                ids.Add((vid, pid));
        }
        return ids;
    }

    public static readonly string[] Languages = { "it", "en" };

    public ScreenMode StartMode => StartScreen switch { "keys" => ScreenMode.Keys, "gif" => ScreenMode.Gif, _ => ScreenMode.Screensaver };
    public static string ModeName(ScreenMode m) => m switch { ScreenMode.Keys => "keys", ScreenMode.Gif => "gif", _ => "screensaver" };

    static string FilePath => Path.Combine(DataFolder, "settings.json");
    public static readonly string DataFolder = ResolveDataFolder();

    public static AppSettings Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            if (!Languages.Contains(s.Language)) s.Language = "";
            s.Brightness = Math.Clamp(s.Brightness, MinBrightness, 100);
            if (s.StartScreen is not ("screensaver" or "keys" or "gif")) s.StartScreen = "screensaver";
            s.ExtraDevices ??= [];
            return s;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new AppSettings(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(DataFolder);
        var temp = FilePath + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, FilePath, overwrite: true);
    }

    static string ResolveDataFolder()
    {
        var portable = Path.Combine(AppContext.BaseDirectory, "CyberAxonData");
        try
        {
            Directory.CreateDirectory(portable);
            var probe = Path.Combine(portable, ".write-test");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return portable;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CyberAxonDesk");
        }
    }

    // ---- start with Windows (per user, no admin rights) --------------------------------------------

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "CyberAxon Desk";

    public static bool StartsWithWindows
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(RunName) is string v && v.Contains(Environment.ProcessPath ?? "\0", StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(RunName, $"\"{Environment.ProcessPath}\" --tray");
            else k.DeleteValue(RunName, throwOnMissingValue: false);
        }
    }
}
