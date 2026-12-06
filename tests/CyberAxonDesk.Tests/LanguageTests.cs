using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CyberAxonDesk.Tests;

/// <summary>
/// Languages other than Italian and English live in Lang/*.json, keyed by the English text in L.cs. A string added or
/// changed in L.cs without its translations would silently show in English: these tests catch it.
/// </summary>
public class LanguageTests
{
    static readonly Regex Call = new(@"\bT\(\s*""((?:\\.|[^""\\])*)""\s*,\s*""((?:\\.|[^""\\])*)""\s*\)", RegexOptions.Singleline);
    static readonly Regex Placeholder = new(@"\{\d+(?::[^}]*)?\}");

    static List<string> EnglishStrings()
    {
        var source = File.ReadAllText(Path.Combine(TestPaths.RepoRoot(), "CyberAxonDesk", "L.cs"));
        return Call.Matches(source).Select(m => JsonSerializer.Deserialize<string>("\"" + m.Groups[2].Value + "\"")!).Distinct().ToList();
    }

    public static TheoryData<string> Translated => new(AppSettings.Languages.Where(l => l is not ("it" or "en")));

    [Theory, MemberData(nameof(Translated))]
    public void Every_string_is_translated_with_the_same_placeholders(string code)
    {
        var table = L.LoadTable(code);
        Assert.NotNull(table); // embedded in the exe
        var english = EnglishStrings();
        Assert.True(english.Count > 300, "L.cs was not parsed");
        Assert.All(english, en =>
        {
            Assert.True(table!.TryGetValue(en, out var t) && t.Trim().Length > 0, $"{code}: missing \"{en}\"");
            Assert.Equal(Placeholder.Matches(en).Select(m => m.Value).Order(), Placeholder.Matches(t!).Select(m => m.Value).Order());
        });
        Assert.Empty(table!.Keys.Except(english)); // no leftovers from strings that changed
    }

    [Fact]
    public void Every_language_has_its_own_name_and_windows_cultures_map_to_it()
    {
        Assert.All(AppSettings.Languages, l => Assert.NotEqual(l, L.NativeName(l)));
        Assert.Equal("zh-Hant", L.SystemCode(new CultureInfo("zh-TW")));
        Assert.Equal("zh-Hans", L.SystemCode(new CultureInfo("zh-CN")));
        Assert.Equal("de", L.SystemCode(new CultureInfo("de-AT")));
        Assert.Contains(L.SystemCode(new CultureInfo("pt-PT")), AppSettings.Languages);
    }
}
