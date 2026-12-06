using System.IO;
using System.IO.Compression;
using CyberAxonDesk.Keys;

namespace CyberAxonDesk.Tests;

public class UpdateCheckTests
{
    const string Releases = """
    [
      { "tag_name": "beta-v0.7.0", "draft": true,  "html_url": "https://example.test/draft" },
      { "tag_name": "beta-v0.6.1", "draft": false, "html_url": "https://example.test/0.6.1" },
      { "tag_name": "beta-v0.6.0", "draft": false, "html_url": "https://example.test/0.6.0" },
      { "tag_name": "nightly",     "draft": false, "html_url": "https://example.test/nightly" },
      { "tag_name": "beta-v0.5.0", "draft": false, "html_url": "https://example.test/0.5.0" }
    ]
    """;

    [Fact]
    public void Finds_the_newest_published_release_and_skips_drafts_and_odd_tags()
    {
        var found = UpdateCheck.Newest(Releases, new Version(0, 6, 0));
        Assert.NotNull(found);
        Assert.Equal(new Version(0, 6, 1), found.Version);
        Assert.Equal("https://example.test/0.6.1", found.PageUrl);
    }

    [Fact]
    public void Nothing_when_up_to_date_or_ahead()
    {
        Assert.Null(UpdateCheck.Newest(Releases, new Version(0, 6, 1)));
        Assert.Null(UpdateCheck.Newest(Releases, new Version(1, 0, 0)));
        Assert.Null(UpdateCheck.Newest("[]", new Version(0, 6, 0)));
    }

    const string Repo = "https://github.com/Max028/RayCueCyberAxon-DeskApp/releases/download/";
    static string Release(string asset) => $$"""[{ "tag_name": "beta-v0.6.1", "draft": false, "html_url": "https://example.test/p", "assets": [ {{asset}} ] }]""";
    static string Asset(string name = "CyberAxonDesk-Setup-0.6.1-beta.exe", string url = Repo + "beta-v0.6.1/CyberAxonDesk-Setup-0.6.1-beta.exe",
                        string digest = "sha256:3b35268c5fedd01f8333c4d811cbfb9c7fc765a672a5340c385992e4fa10fa0f", long size = 52790444) =>
        $$"""{ "name": "{{name}}", "browser_download_url": "{{url}}", "digest": "{{digest}}", "size": {{size}} }""";

    [Fact]
    public void A_release_with_a_checksummed_installer_from_this_repository_can_be_installed()
    {
        var u = UpdateCheck.Newest(Release(Asset()), new Version(0, 6, 0))!;
        Assert.True(u.CanInstall);
        Assert.Equal(52790444, u.InstallerSize);
        Assert.Equal("3b35268c5fedd01f8333c4d811cbfb9c7fc765a672a5340c385992e4fa10fa0f", u.InstallerSha256);
    }

    [Theory]
    [InlineData("other.exe", null, null)]                                                    // not our installer's name
    [InlineData(null, "https://evil.test/CyberAxonDesk-Setup-0.6.1-beta.exe", null)]           // not this repository
    [InlineData(null, Repo + "beta-v0.5.0/CyberAxonDesk-Setup-0.6.1-beta.exe", null)]         // another release's file
    [InlineData(null, null, "")]                                                              // no checksum from GitHub
    [InlineData(null, null, "md5:0123")]                                                      // not a SHA-256
    public void Otherwise_only_the_release_page_is_offered(string? name, string? url, string? digest)
    {
        var u = UpdateCheck.Newest(Release(Asset(name ?? "CyberAxonDesk-Setup-0.6.1-beta.exe",
                                                 url ?? Repo + "beta-v0.6.1/CyberAxonDesk-Setup-0.6.1-beta.exe",
                                                 digest ?? "sha256:3b35268c5fedd01f8333c4d811cbfb9c7fc765a672a5340c385992e4fa10fa0f")), new Version(0, 6, 0))!;
        Assert.False(u.CanInstall);
        Assert.Equal("https://example.test/p", u.PageUrl);
    }

    [Fact]
    public void Versions_compare_as_numbers_not_text()
    {
        var found = UpdateCheck.Newest("""[{ "tag_name": "beta-v0.10.0", "draft": false }]""", new Version(0, 9, 0));
        Assert.Equal(new Version(0, 10, 0), found?.Version);
    }

    /// <summary>From 1.0.0 releases are stable: tag v1.0.0, installer without "-beta". A 0.9.x install must find them.</summary>
    [Fact]
    public void A_stable_release_is_found_with_its_installer()
    {
        var stable = $$"""{ "tag_name": "v1.0.0", "draft": false, "prerelease": false, "html_url": "https://example.test/1.0.0", "assets": [ {{Asset("CyberAxonDesk-Setup-1.0.0.exe", Repo + "v1.0.0/CyberAxonDesk-Setup-1.0.0.exe")}} ] }""";
        var json = "[" + stable + """, { "tag_name": "beta-v0.9.5", "draft": false, "prerelease": true }]""";
        var u = UpdateCheck.Newest(json, new Version(0, 9, 5))!;
        Assert.Equal((new Version(1, 0, 0), "v1.0.0", true), (u.Version, u.Tag, u.CanInstall));
        Assert.Null(UpdateCheck.Newest(json, new Version(1, 0, 0)));
    }
}

public sealed class ProfileBackupTests : IDisposable
{
    readonly string _root = Directory.CreateTempSubdirectory("cad-backup-").FullName;
    string Folder(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
    public void Dispose() => Directory.Delete(_root, recursive: true);

    const string OnePage = """{ "Pages": [ { "Keys": [ { "Kind": "media.next", "Title": "", "Image": "a1.png", "Args": {} } ] } ] }""";

    [Fact]
    public void Export_then_import_moves_the_pages_and_icons_and_keeps_a_copy_of_the_old_keys()
    {
        var source = Folder("source");
        File.WriteAllText(Path.Combine(source, "profile.json"), OnePage);
        Directory.CreateDirectory(Path.Combine(source, "icons"));
        File.WriteAllBytes(Path.Combine(source, "icons", "a1.png"), [1, 2, 3]);
        var zip = Path.Combine(_root, "keys.zip");
        ProfileBackup.Export(source, zip);

        var target = Folder("target");
        File.WriteAllText(Path.Combine(target, "profile.json"), """{ "Pages": [ { "Keys": [] }, { "Keys": [] } ] }""");
        Assert.Equal(1, ProfileBackup.Validate(zip));
        var before = ProfileBackup.Import(zip, target);

        Assert.Equal(OnePage, File.ReadAllText(Path.Combine(target, "profile.json")));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(target, "icons", "a1.png")));
        Assert.True(File.Exists(before));
        Assert.Equal(2, ProfileBackup.Validate(before));
    }

    [Fact]
    public void Import_ignores_anything_outside_profile_json_and_icons()
    {
        var zip = Path.Combine(_root, "crafted.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            void Add(string name, string text) { using var w = new StreamWriter(z.CreateEntry(name).Open()); w.Write(text); }
            Add("profile.json", OnePage);
            Add("../escape.png", "x");
            Add("icons/../../escape2.png", "x");
            Add("icons/sub/deep.png", "x");
            Add("icons/run.exe", "x");
            Add("settings.json", "{}");
        }
        var target = Folder("target");
        ProfileBackup.Import(zip, target);

        Assert.False(File.Exists(Path.Combine(_root, "escape.png")));
        Assert.False(File.Exists(Path.Combine(_root, "escape2.png")));
        Assert.False(File.Exists(Path.Combine(target, "settings.json")));
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(target, "icons"), "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void A_zip_without_a_profile_is_refused()
    {
        var zip = Path.Combine(_root, "other.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) z.CreateEntry("readme.txt");
        Assert.Throws<InvalidDataException>(() => ProfileBackup.Validate(zip));
        Assert.Throws<InvalidDataException>(() => ProfileBackup.Import(zip, Folder("target")));
    }
}
