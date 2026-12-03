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

/// <summary>The key pages, saved as profile.json in the data folder.</summary>
public sealed class Profile
{
    public List<KeyPage> Pages { get; set; } = [new KeyPage()];

    [JsonIgnore] static string FilePath => Path.Combine(AppSettings.DataFolder, "profile.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static Profile Load()
    {
        try
        {
            var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(FilePath), Json);
            if (p == null || p.Pages.Count == 0) return Default();
            foreach (var page in p.Pages)
            {
                var keys = page.Keys ?? [];
                if (keys.Length != D3Protocol.KeyCount) Array.Resize(ref keys, D3Protocol.KeyCount);
                page.Keys = keys;
            }
            return p;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return Default(); }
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
        Directory.CreateDirectory(AppSettings.DataFolder);
        var temp = FilePath + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this, Json));
        File.Move(temp, FilePath, overwrite: true);
    }

    /// <summary>A first page with the everyday media keys, so the D3 is useful before any setup.</summary>
    static Profile Default()
    {
        var page = new KeyPage();
        string[] kinds = ["media.prev", "media.playpause", "media.next", "audio.mute", "audio.down", "audio.up", "win.desktop", "win.screenshot", "win.calc"];
        for (int i = 0; i < kinds.Length; i++) page.Keys[i] = new KeyConfig { Kind = kinds[i] };
        return new Profile { Pages = [page] };
    }
}
