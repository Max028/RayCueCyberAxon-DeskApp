using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using CyberAxonDesk.Device;

namespace CyberAxonDesk.Keys;

/// <summary>What one key does and how it looks. Kind is an ActionDef id; Args holds that action's parameters.</summary>
public sealed class KeyConfig
{
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>Custom picture (copied into the data folder); when empty the action's glyph is drawn.</summary>
    public string? Image { get; set; }
    public Dictionary<string, string> Args { get; set; } = new();
    /// <summary>Multi-action: the actions run in order. Toggle: the two states.</summary>
    public List<KeyConfig>? Steps { get; set; }
    /// <summary>Run instead of the key's action when the key is held (TouchTracker.LongPress); null = same action.</summary>
    public KeyConfig? Hold { get; set; }

    // ---- look (all optional: null draws the app's own style) ----
    /// <summary>An icon from IconLibrary (one Segoe Fluent Icons character) instead of the action's own.</summary>
    public string? Glyph { get; set; }
    /// <summary>Tile colour, "#RRGGBB".</summary>
    public string? Background { get; set; }
    /// <summary>Colour of the icon and the text, "#RRGGBB"; null = white, or dark on a light tile.</summary>
    public string? TextColor { get; set; }
    /// <summary>Size of the label: "small", "large"; null = normal.</summary>
    public string? TextSize { get; set; }

    public string Arg(string name) => Args.TryGetValue(name, out var v) ? v : "";

    public KeyConfig Clone() => JsonSerializer.Deserialize<KeyConfig>(JsonSerializer.Serialize(this))!;
}

public sealed class KeyPage
{
    /// <summary>Program this page belongs to ("obs64.exe"): it comes up while that program is in front; null = none.</summary>
    public string? App { get; set; }
    public KeyConfig?[] Keys { get; set; } = new KeyConfig?[D3Protocol.KeyCount];

    /// <summary>A copy with copies of its keys. The program link is not copied: two pages for one program would compete.</summary>
    public KeyPage Duplicate() => new() { Keys = Keys.Select(k => k?.Clone()).ToArray() };
}

/// <summary>
/// A set of key pages ("Work", "Games"…). The main one is profile.json in the data folder, as before profiles existed;
/// the others are profiles\&lt;id&gt;.json. Settings remember which one is active.
/// </summary>
public sealed class Profile
{
    /// <summary>Shown in the profile menu; empty for the main profile until renamed (shown as L.MainProfile).</summary>
    public string Name { get; set; } = "";
    public List<KeyPage> Pages { get; set; } = [new KeyPage()];

    /// <summary>Which file this is: "" = profile.json, else profiles\{Id}.json.</summary>
    [JsonIgnore] public string Id { get; private set; } = "";
    [JsonIgnore] public string DisplayName => Name.Length > 0 ? Name : L.MainProfile;

    static string PathOf(string id) => id.Length == 0
        ? Path.Combine(AppSettings.DataFolder, "profile.json")
        : Path.Combine(AppSettings.DataFolder, "profiles", id + ".json");
    [JsonIgnore] string FilePath => PathOf(Id);
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>A profile id is the file name the app gave it: 12 hex digits (never a path from outside).</summary>
    public static bool IsValidId(string id) => id.Length == 0 || id.Length == 12 && id.All(Uri.IsHexDigit);

    /// <summary>Every profile, the main one first, then the others by name.</summary>
    public static List<Profile> All()
    {
        var list = new List<Profile> { Load("") };
        var folder = Path.Combine(AppSettings.DataFolder, "profiles");
        if (Directory.Exists(folder))
            foreach (var f in Directory.EnumerateFiles(folder, "*.json"))
                if (Path.GetFileNameWithoutExtension(f) is var id && IsValidId(id) && id.Length > 0) list.Add(Load(id));
        return [list[0], .. list.Skip(1).OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>A new profile saved at once: a copy of <paramref name="from"/>'s pages, or one empty page.</summary>
    public static Profile Create(string name, Profile? from = null)
    {
        var p = new Profile
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            Name = name,
            Pages = from?.Pages.Select(page => new KeyPage { App = null, Keys = page.Keys.Select(k => k?.Clone()).ToArray() }).ToList() ?? [new KeyPage()],
        };
        p.Save();
        return p;
    }

    /// <summary>Deletes a profile's file (never the main one).</summary>
    public void Delete()
    {
        if (Id.Length > 0 && File.Exists(FilePath)) File.Delete(FilePath);
    }

    public static Profile Load() => Load("");

    /// <summary>Profile <paramref name="id"/>; the main profile when it is not there (deleted, or a bad id).</summary>
    public static Profile Load(string id)
    {
        if (!IsValidId(id) || id.Length > 0 && !File.Exists(PathOf(id))) id = "";
        try
        {
            var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(PathOf(id)), Json);
            if (p == null || p.Pages.Count == 0) return Default(id);
            p.Id = id;
            foreach (var page in p.Pages)
            {
                var keys = page.Keys ?? [];
                if (keys.Length != D3Protocol.KeyCount) Array.Resize(ref keys, D3Protocol.KeyCount);
                page.Keys = keys;
            }
            return p;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return Default(id); }
    }

    /// <summary>Puts a copy of page <paramref name="index"/> right after it; returns the copy's index.</summary>
    public int DuplicatePage(int index)
    {
        Pages.Insert(index + 1, Pages[index].Duplicate());
        return index + 1;
    }

    /// <summary>Moves a page one place left (-1) or right (+1); returns its new index (unchanged at either end).</summary>
    public int MovePage(int index, int step)
    {
        int to = index + step;
        if (to < 0 || to >= Pages.Count) return index;
        (Pages[index], Pages[to]) = (Pages[to], Pages[index]);
        return to;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this, Json));
        File.Move(temp, FilePath, overwrite: true);
    }

    /// <summary>A first page with the everyday media keys, so the D3 is useful before any setup.</summary>
    static Profile Default(string id = "")
    {
        if (id.Length > 0) return new Profile { Id = id };
        var page = new KeyPage();
        string[] kinds = ["media.prev", "media.playpause", "media.next", "audio.mute", "audio.down", "audio.up", "win.desktop", "win.screenshot", "win.calc"];
        for (int i = 0; i < kinds.Length; i++) page.Keys[i] = new KeyConfig { Kind = kinds[i] };
        return new Profile { Pages = [page] };
    }
}
