using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace CyberAxonDesk.Keys;

/// <summary>
/// The key pages in one .zip: profile.json plus the custom icons (icons\*), which the profile names by file name only,
/// so a backup moves to another PC. Passwords inside keys are DPAPI-encrypted for this Windows account: on another
/// account or PC they have to be typed again (the app says so when such a key is used).
/// Other profiles go along as profiles/&lt;id&gt;.json.
/// Import reads only "profile.json", plain file names under "icons/" and profile ids under "profiles/": nothing in a
/// zip can write elsewhere.
/// </summary>
public static class ProfileBackup
{
    const string ProfileEntry = "profile.json";
    const string IconsFolder = "icons", ProfilesFolder = "profiles";
    static readonly string[] IconExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif"];

    public static void Export(string dataFolder, string zipPath)
    {
        var temp = zipPath + ".tmp";
        using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
        {
            zip.CreateEntryFromFile(Path.Combine(dataFolder, ProfileEntry), ProfileEntry);
            var icons = Path.Combine(dataFolder, IconsFolder);
            if (Directory.Exists(icons))
                foreach (var f in Directory.EnumerateFiles(icons).Where(IsIcon))
                    zip.CreateEntryFromFile(f, $"{IconsFolder}/{Path.GetFileName(f)}");
            var profiles = Path.Combine(dataFolder, ProfilesFolder);
            if (Directory.Exists(profiles))
                foreach (var f in Directory.EnumerateFiles(profiles, "*.json").Where(f => Profile.IsValidId(Path.GetFileNameWithoutExtension(f))))
                    zip.CreateEntryFromFile(f, $"{ProfilesFolder}/{Path.GetFileName(f)}");
        }
        File.Move(temp, zipPath, overwrite: true);
    }

    /// <summary>Checks the zip holds a readable profile; throws InvalidDataException otherwise. Returns its page count.</summary>
    public static int Validate(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var entry = zip.GetEntry(ProfileEntry) ?? throw new InvalidDataException(L.ErrNotABackup);
        using var s = entry.Open();
        try
        {
            var p = JsonSerializer.Deserialize<Profile>(s);
            return p?.Pages.Count is > 0 ? p.Pages.Count : throw new InvalidDataException(L.ErrNotABackup);
        }
        catch (JsonException) { throw new InvalidDataException(L.ErrNotABackup); }
    }

    /// <summary>Replaces the profile and adds the icons. The current keys are saved first in backups\ (returned path).</summary>
    public static string Import(string zipPath, string dataFolder)
    {
        Validate(zipPath);
        var backups = Directory.CreateDirectory(Path.Combine(dataFolder, "backups")).FullName;
        var before = Path.Combine(backups, $"keys-before-import-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        if (File.Exists(Path.Combine(dataFolder, ProfileEntry))) Export(dataFolder, before);

        using var zip = ZipFile.OpenRead(zipPath);
        var icons = Directory.CreateDirectory(Path.Combine(dataFolder, IconsFolder)).FullName;
        foreach (var e in zip.Entries)
        {
            var parts = e.FullName.Replace('\\', '/').Split('/');
            if (parts is [IconsFolder, var name] && name.Length > 0 && name == Path.GetFileName(name) && IsIcon(name))
                e.ExtractToFile(Path.Combine(icons, name), overwrite: true);
            else if (parts is [ProfilesFolder, var file] && Path.GetExtension(file) == ".json" && Path.GetFileNameWithoutExtension(file) is { Length: 12 } id && Profile.IsValidId(id))
                e.ExtractToFile(Path.Combine(Directory.CreateDirectory(Path.Combine(dataFolder, ProfilesFolder)).FullName, file), overwrite: true);
        }
        var target = Path.Combine(dataFolder, ProfileEntry);
        zip.GetEntry(ProfileEntry)!.ExtractToFile(target + ".tmp", overwrite: true);
        File.Move(target + ".tmp", target, overwrite: true);
        return before;
    }

    static bool IsIcon(string path) => IconExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
