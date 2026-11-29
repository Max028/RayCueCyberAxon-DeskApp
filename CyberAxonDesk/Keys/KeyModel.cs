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

    public string Arg(string name) => Args.TryGetValue(name, out var v) ? v : "";

    public KeyConfig Clone() => JsonSerializer.Deserialize<KeyConfig>(JsonSerializer.Serialize(this))!;
}

public sealed class KeyPage
{
    public KeyConfig?[] Keys { get; set; } = new KeyConfig?[D3Protocol.KeyCount];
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
