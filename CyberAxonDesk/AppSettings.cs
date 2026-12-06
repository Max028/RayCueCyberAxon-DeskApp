using System.IO;
using System.Runtime.InteropServices;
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

    /// <summary>OBS Studio's WebSocket server (OBS → Tools → WebSocket Server Settings); 4455 is OBS's default port. 127.0.0.1 rather than "localhost": Windows tries ::1 first and takes ~2 s per refused loopback attempt.</summary>
    public string ObsAddress { get; set; } = "127.0.0.1";
    public int ObsPort { get; set; } = 4455;
    /// <summary>Encrypted with DPAPI for this Windows user (Keys.Secret), never stored in clear.</summary>
    public string ObsPassword { get; set; } = "";

    /// <summary>Action groups the user folded in the library (category ids).</summary>
    public List<string> CollapsedCategories { get; set; } = [];

    /// <summary>Closing the window keeps the app in the notification area (keys keep working); false quits it.</summary>
    public bool CloseToTray { get; set; } = true;

    /// <summary>Look for a newer release on GitHub at most once a day, when the app starts (Settings → Updates).</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>The D3's screen turns off while the PC is locked or asleep (HAN) and back on at unlock (DIS).</summary>
    public bool DarkWhenLocked { get; set; } = true;

    /// <summary>A second, lower brightness from NightFrom to NightTo ("HH:mm", across midnight when From is later).</summary>
    public bool NightDimming { get; set; }
    public string NightFrom { get; set; } = "22:00";
    public string NightTo { get; set; } = "07:00";
    public int NightBrightness { get; set; } = 20;

    /// <summary>Whether <paramref name="now"/> falls in the night hours (only when night dimming is on).</summary>
    public bool IsNight(DateTime now) =>
        NightDimming && ParseTime(NightFrom) is { } from && ParseTime(NightTo) is { } to && InWindow(now.TimeOfDay, from, to);

    /// <summary>From included, To excluded; a window that crosses midnight (22:00–07:00) wraps; From = To is never.</summary>
    public static bool InWindow(TimeSpan t, TimeSpan from, TimeSpan to) => from <= to ? t >= from && t < to : t >= from || t < to;

    /// <summary>"7:00" or "07:00"; null for anything else.</summary>
    public static TimeSpan? ParseTime(string text) =>
        TimeSpan.TryParseExact(text.Trim(), ["h\\:mm", "hh\\:mm"], System.Globalization.CultureInfo.InvariantCulture, out var t) && t < TimeSpan.FromDays(1) ? t : null;

    /// <summary>One of Themes.Names: "dark" (default), "light", "glassdark", "glasslight". Applies at the next start.</summary>
    public string Theme { get; set; } = "dark";

    /// <summary>The profile shown (Keys.Profile.Id): "" = the main one.</summary>
    public string ActiveProfile { get; set; } = "";

    /// <summary>Milliseconds a finger rests on a key for a long press: one of TouchTracker.LongPressChoices.</summary>
    public int LongPressMs { get; set; } = 500;

    /// <summary>Minutes without mouse or keyboard after which the D3's screen turns off; 0 = never.</summary>
    public int DarkAfterMinutes { get; set; }
    public static readonly int[] DarkAfterChoices = [0, 5, 10, 15, 30, 60];
    public DateTime? LastUpdateCheck { get; set; }

    /// <summary>The version whose window was last opened (x.y.z), to show What's new once after an update.</summary>
    public string LastSeenVersion { get; set; } = "";

    /// <summary>Shortcut that brings the window up from any program ("Ctrl+Alt+D"); empty = none. See GlobalHotkey.</summary>
    public string OpenShortcut { get; set; } = "";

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

    /// <summary>The languages of the official app, Italian and English first (written in L.cs), the others in Lang/*.json.</summary>
    public static readonly string[] Languages = ["it", "en", "de", "es", "fr", "pt", "pl", "ru", "ja", "ko", "zh-Hans", "zh-Hant", "ar"];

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
            if (!DarkAfterChoices.Contains(s.DarkAfterMinutes)) s.DarkAfterMinutes = 0;
            if (!TouchTracker.LongPressChoices.Contains(s.LongPressMs)) s.LongPressMs = 500;
            s.NightBrightness = Math.Clamp(s.NightBrightness, MinBrightness, 100);
            if (ParseTime(s.NightFrom ?? "") == null) s.NightFrom = "22:00";
            if (ParseTime(s.NightTo ?? "") == null) s.NightTo = "07:00";
            if (s.StartScreen is not ("screensaver" or "keys" or "gif")) s.StartScreen = "screensaver";
            s.ExtraDevices ??= [];
            s.CollapsedCategories ??= [];
            if (string.IsNullOrWhiteSpace(s.ObsAddress)) s.ObsAddress = "127.0.0.1";
            if (s.ObsPort is < 1 or > 65535) s.ObsPort = 4455;
            s.ObsPassword ??= "";
            return s;
        }
        // First start: nothing was updated, so there is no "What's new" to show.
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return new AppSettings { LastSeenVersion = UpdateCheck.Current.ToString(3) }; }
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

    // A shortcut in the user's Startup folder, not a Run value. Seen on Windows 11 build 26300 (logon tests, 2026-11-30):
    // Run values pointing at unsigned programs were skipped at sign-in even when marked enabled (the shell's Run log
    // listed only the signed ones; a tiny unsigned test program was skipped too), while a Startup-folder shortcut to the
    // same unsigned program ran. Task Manager lists both kinds under "Startup apps".
    const string ShortcutName = "CyberAxon Desk.lnk";
    static string ShortcutPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), ShortcutName);

    // Task Manager's switches: first byte even (02, 06) = enabled, odd (03) = switched off by the user.
    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    // Before 0.6.0 the app started from this Run value.
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "CyberAxon Desk";

    static bool SwitchedOff(string kind, string name)
    {
        using var a = Registry.CurrentUser.OpenSubKey(ApprovedKey + kind);
        return a?.GetValue(name) is byte[] { Length: > 0 } state && (state[0] & 1) == 1;
    }

    static void ForgetApproval(string kind, string name)
    {
        using var a = Registry.CurrentUser.OpenSubKey(ApprovedKey + kind, writable: true);
        a?.DeleteValue(name, throwOnMissingValue: false);
    }

    /// <summary>Moves a Run value left by an earlier version to a Startup-folder shortcut, keeping the user's on/off choice.</summary>
    public static void MigrateStartup()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
            {
                if (k?.GetValue(RunName) is not string) return;
                bool wanted = !SwitchedOff("Run", RunName);
                k.DeleteValue(RunName, throwOnMissingValue: false);
                ForgetApproval("Run", RunName);
                if (wanted && !File.Exists(ShortcutPath)) StartsWithWindows = true;
                Log.Info($"Start with Windows moved from the Run value to the Startup folder ({(wanted ? "on" : "kept off")})");
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException or COMException) { }
    }

    public static bool StartsWithWindows
    {
        get => string.Equals(ShellLink.Target(ShortcutPath), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)
               && !SwitchedOff("StartupFolder", ShortcutName);
        set
        {
            if (value)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ShortcutPath)!);
                ShellLink.Create(ShortcutPath,Environment.ProcessPath!, "--tray", "CyberAxon Desk");
                ForgetApproval("StartupFolder", ShortcutName); // turning it on here overrides an old "off" in Task Manager
            }
            else
            {
                File.Delete(ShortcutPath);
                ForgetApproval("StartupFolder", ShortcutName);
            }
        }
    }
}
