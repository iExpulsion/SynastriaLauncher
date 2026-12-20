// Covers mods without the network: the built-in manifest, installing from file:// zips with hash checks, config
// files, detection and removal, following an author's latest release, and launcher version tags.

using System.IO.Compression;
using System.Net;
using SynastriaLauncher.Core;
using SynastriaLauncher.Core.GitHub;
using SynastriaLauncher.Core.Mods;

namespace SynastriaLauncher.Tests;

public sealed class ModTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("launcher-mods-").FullName;
    private readonly GitHubKeyless _github = new();

    public ModTests() => ModPresets.CacheFolder = Path.Combine(_root, "presets");

    public void Dispose()
    {
        _github.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private string Game => Directory.CreateDirectory(Path.Combine(_root, "game")).FullName;

    private string MakeZip(params (string Path, string Text)[] files)
    {
        var path = Path.Combine(_root, $"{Guid.NewGuid()}.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, text) in files)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(text);
        }
        return new Uri(path).AbsoluteUri;
    }

    private static string Sha(string text) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));

    // The built-in manifest loads, every mod has files, and every file names its source (download, text, bundled or presets).
    [Fact]
    public void EmbeddedManifestLoads()
    {
        var manifest = ModManifest.Embedded();
        Assert.NotEmpty(manifest.Mods);
        Assert.All(manifest.Mods, m => Assert.NotEmpty(m.Files));
        Assert.All(manifest.Mods.SelectMany(m => m.Files),
            f => Assert.True(f.Url is not null || f.Content is not null || f.Bundled is not null || f.Presets is { Count: > 0 }));
        Assert.Equal(manifest.Mods.Count, manifest.Mods.Select(m => m.Id).Distinct().Count());
        Assert.Empty(manifest.Problems());
        // 1.0.22 is the first launcher that knows presets based on another preset.
        Assert.True(LiveList.Supports(manifest, new Version(1, 0, 22)));
    }

    // A published mods list with a file outside the game folder is refused.
    [Fact]
    public void ModFilesMustStayInTheGameFolder()
    {
        var mod = ModManifest.Embedded().Mods[0];
        Assert.NotEmpty(new ModManifest(99, [mod with { Files = [new ModFile("..\\..\\evil.dll", Content: "x")] }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Files = [new ModFile("C:\\Windows\\evil.dll", Content: "x")] }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Files = [new ModFile("x.dll", Url: "file://server/share/x.dll")] }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Files = [new ModFile("x.dll", Url: "http://example.com/x.dll")] }]).Problems());
    }

    // Every bundled file of the Synastria mods ships inside the launcher; other mods bundle files only when the
    // launcher builds them from source.
    [Fact]
    public void BundledFilesAreEmbedded()
    {
        var mods = ModManifest.Embedded().Mods;
        Assert.All(mods.Where(m => m.IsSynastria).SelectMany(m => m.Files).Where(f => f.Bundled is not null),
            f => Assert.NotNull(BundledFiles.Read(f.Bundled!)));
        Assert.All(mods.Where(m => m.Files.Any(f => f.Bundled is not null)), m => Assert.True(m.IsSynastria || m.BuiltFromSource));
    }

    // wow-optimize's DLL is built into the launcher (CI runs tools/build-wow-optimize.ps1 first; skips locally until
    // then); its settings file comes from presets, not the bundle.
    [Fact]
    public void WowOptimizeIsBuiltIn()
    {
        Assert.SkipWhen(BundledFiles.Read("wow-optimize/wow_optimize.dll") is null, "Run tools/build-wow-optimize.ps1");
        var mod = ModManifest.Embedded().Mods.Single(m => m.Id == "wow-optimize");
        Assert.All(mod.Files.Where(f => !f.Optional && !f.Config), f => Assert.NotNull(BundledFiles.Read(f.Bundled!)));
        Assert.DoesNotContain(mod.Files, ModInstaller.IsProxy);
    }

    // A bundled mod installs offline and reads as installed by its bundled files' hashes, with no record needed.
    [Fact]
    public async Task InstallsBundledMod()
    {
        var mod = ModManifest.Embedded().Mods.Single(m => m.Id == "login-screens");
        await ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken);
        Assert.True(File.Exists(Path.Combine(Game, "Data", "Interface", "GlueXML", "CharacterSelectReorder.lua")));
        Assert.Equal(ModState.Installed, ModInstaller.Detect(mod, Game, "DLLs", null));
    }

    // A bundled file an earlier launcher wrote for the same version (rebuilt, so its bytes differ) reads as installed;
    // for another version, or a file nobody recorded, it reads as a different version.
    [Fact]
    public async Task EarlierLauncherBuildOfABundledModIsInstalled()
    {
        var mod = ModManifest.Embedded().Mods.Single(m => m.Id == "login-screens");
        var record = await ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken);
        var file = mod.Files.First(f => f.Bundled is not null && !f.Config && !f.Optional);
        var path = ModInstaller.ResolvePath(Game, "DLLs", file.Path);
        File.AppendAllText(path, "\n-- an earlier build\n");
        var earlier = record with { Hashes = new Dictionary<string, string>(record.Hashes) { [file.Path] = ModInstaller.Sha256Of(path) } };
        Assert.Equal(ModState.Installed, ModInstaller.Detect(mod, Game, "DLLs", earlier));
        Assert.Equal(ModState.OtherVersion, ModInstaller.Detect(mod, Game, "DLLs", earlier with { Version = "older" }));
        Assert.Equal(ModState.OtherVersion, ModInstaller.Detect(mod, Game, "DLLs", record));
    }

    // Every fix that follows a Reforged part names a real part, and the character creation fix follows Interface,
    // whose patch-I.mpq holds the files its GlueXML.toc loads.
    [Fact]
    public void ReforgedFixesFollowRealParts()
    {
        var followers = ModManifest.Embedded().Mods.Where(m => m.FollowsReforged).ToList();
        Assert.All(followers, m => Assert.Contains(SynastriaLauncher.Core.Reforged.ReforgedCatalog.Parts, p => p.Id == m.FollowsPart));
        Assert.Equal("interface", Assert.Single(followers, m => m.Id == "reforged-fix").FollowsPart);
    }

    // Project Reforged is detected by its lettered patches; the stock client's numbered ones don't count.
    [Fact]
    public void DetectsReforged()
    {
        var data = Directory.CreateDirectory(Path.Combine(Game, "Data")).FullName;
        File.WriteAllText(Path.Combine(data, "patch-3.MPQ"), "");
        Assert.False(ClientFeatures.HasReforged(Game));
        Assert.True(ClientFeatures.Has(null, Game));
        File.WriteAllText(Path.Combine(data, "patch-I.mpq"), "");
        Assert.True(ClientFeatures.Has(ClientFeatures.Reforged, Game));
    }

    // Cleanup finds old addon folders and replaced settings files (parked ones too), never WowExt.exe.bak or links.
    [Fact]
    public void FindsBackups()
    {
        var addOns = Directory.CreateDirectory(Path.Combine(Game, "Interface", "AddOns")).FullName;
        Directory.CreateDirectory(Path.Combine(addOns, "Foo.bak"));
        File.WriteAllText(Path.Combine(addOns, "Foo.bak", "a.lua"), "12345");
        Directory.CreateDirectory(Path.Combine(addOns, "Bar"));
        File.WriteAllText(Path.Combine(Game, "WowExt.exe.bak"), "original");
        Directory.CreateDirectory(Path.Combine(Game, "WTF"));
        File.WriteAllText(Path.Combine(Game, "WTF", "dxvk.conf.bak"), "old");
        var parked = new ModDefinition("p", "P", "", null, null, null, "1", [], [new ModFile("{dlls}/P.ini", Config: true)]);
        Directory.CreateDirectory(Path.Combine(Game, "DLLs", "_Disabled"));
        File.WriteAllText(Path.Combine(Game, "DLLs", "_Disabled", "P.ini.bak"), "");
        var found = Backups.Find(Game, [DxvkMod(), parked], "DLLs");
        Assert.Equal(3, found.Count);
        Assert.Contains(found, b => b.Path.EndsWith("Foo.bak") && b.Bytes == 5);
        Assert.DoesNotContain(found, b => b.Path.EndsWith("WowExt.exe.bak"));
    }

    // Every bundled preset ships inside the launcher; the no-file one has none, and downloaded ones none until fetched.
    [Fact]
    public void PresetFilesAreEmbedded() =>
        Assert.All(ModManifest.Embedded().Mods.SelectMany(m => m.Files).SelectMany(f => f.Presets ?? []),
            p => Assert.Equal(p.File is not null, ModPresets.Content(p) is not null));

    private ModDefinition DownloadedPresetMod(string zip, string other) =>
        new("lux", "Lux", "", null, null, null, "1", [], [
            new ModFile("{dlls}/Lux.dll", Url: zip, Entry: "Lux.dll"),
            new ModFile("{dlls}/Lux.ini", Url: zip, Entry: "Lux.ini", Config: true, Presets: [
                new ModPreset("default", "Mod Defaults", "", Url: zip, Entry: "Lux.ini"),
                new ModPreset("other", "Other", "", Url: other)])]);

    // Installing writes the first downloaded preset from the mod's own archive and caches it, so it's recognized
    // without fetching again.
    [Fact]
    public async Task InstallCachesFirstDownloadedPreset()
    {
        var zip = MakeZip(("Lux.dll", "dll"), ("Lux.ini", "stock=1"));
        var mod = DownloadedPresetMod(zip, new Uri(Path.Combine(_root, "missing.ini")).AbsoluteUri);
        await ModInstaller.InstallAsync(_github, mod, Game, "DLLs");
        Assert.Equal("stock=1", File.ReadAllText(Path.Combine(Game, "DLLs", "Lux.ini")));
        Assert.Equal("default", ModPresets.Detect(ModPresets.PresetFile(mod)!, Game, "DLLs").Current?.Id);
    }

    // A preset downloaded from a plain URL applies after fetching and then reads as itself; before fetching the
    // file it wrote counts as custom.
    [Fact]
    public async Task FetchesAndAppliesDownloadedPreset()
    {
        var zip = MakeZip(("Lux.dll", "dll"), ("Lux.ini", "stock=1"));
        var otherPath = Path.Combine(_root, "other.ini");
        File.WriteAllText(otherPath, "tuned=1");
        var mod = DownloadedPresetMod(zip, new Uri(otherPath).AbsoluteUri);
        var file = ModPresets.PresetFile(mod)!;
        await ModInstaller.InstallAsync(_github, mod, Game, "DLLs");
        File.WriteAllText(Path.Combine(Game, "DLLs", "Lux.ini"), "tuned=1");
        Assert.True(ModPresets.Detect(file, Game, "DLLs").IsCustom);
        var other = Preset(file, "other");
        await ModPresets.FetchAsync(_github, other);
        Assert.Equal("other", ModPresets.Detect(file, Game, "DLLs").Current?.Id);
        ModPresets.Apply(file, Preset(file, "default"), Game, "DLLs");
        Assert.Equal("stock=1", File.ReadAllText(Path.Combine(Game, "DLLs", "Lux.ini")));
        Assert.Equal("tuned=1", File.ReadAllText(Path.Combine(Game, "DLLs", "Lux.ini.bak")));
    }

    // Luxvelum's Mod Defaults is the settings file from its own release (Project Reforged uses the same file), and its
    // other presets are made from it.
    [Fact]
    public void LuxvelumSettingsComeFromItsRelease()
    {
        var file = ModPresets.PresetFile(ModManifest.Embedded().Mods.Single(m => m.Id == "luxvelum"))!;
        Assert.Equal(["default", "stock-lighting", "water-only"], file.Presets!.Select(p => p.Id));
        Assert.StartsWith("https://github.com/Stormhand-dev/Luxvelum/releases/download/", file.Presets![0].Url);
        Assert.All(file.Presets!.Skip(1), p => Assert.Equal("default", p.Base));
    }

    private static ModFile DerivedPresetFile(string baseUrl) => new("{dlls}/Lux.ini", Config: true, Presets: [
        new ModPreset("default", "Mod Defaults", "", Url: baseUrl),
        new ModPreset("calm", "Calm", "", Base: "default", Set: new() { ["Fog"] = "0", ["water"] = "2", ["Added"] = "1" })]);

    // A derived preset is its base with the listed keys set, keeping comments and line endings and adding missing
    // keys at the end; once applied it reads as itself, and Mod Defaults again after switching back.
    [Fact]
    public async Task AppliesDerivedPreset()
    {
        var basePath = Path.Combine(_root, "base.ini");
        File.WriteAllText(basePath, "; Fog density\r\n[Lux]\r\nFog=1\r\nWater=1\r\n");
        var file = DerivedPresetFile(new Uri(basePath).AbsoluteUri);
        var calm = Preset(file, "calm");
        Assert.Null(ModPresets.Content(file, calm));
        await ModPresets.FetchAsync(_github, ModPresets.Source(file, calm));
        ModPresets.Apply(file, calm, Game, "DLLs");
        Assert.Equal("; Fog density\r\n[Lux]\r\nFog=0\r\nWater=2\r\nAdded=1\r\n", File.ReadAllText(Path.Combine(Game, "DLLs", "Lux.ini")));
        Assert.Equal("calm", ModPresets.Detect(file, Game, "DLLs").Current?.Id);
        ModPresets.Apply(file, Preset(file, "default"), Game, "DLLs");
        Assert.Equal("default", ModPresets.Detect(file, Game, "DLLs").Current?.Id);
    }

    // A published list is refused when a preset is based on one the file doesn't have.
    [Fact]
    public void RefusesDerivedPresetWithoutBase()
    {
        var file = DerivedPresetFile("https://example.com/base.ini");
        var mod = new ModDefinition("lux", "Lux", "", null, null, null, "1", [], [file]);
        Assert.Empty(new ModManifest(99, [mod]).Problems());
        var orphan = file with { Presets = [file.Presets![1]] };
        Assert.NotEmpty(new ModManifest(99, [mod with { Files = [orphan] }]).Problems());
    }

    private static ModDefinition DxvkMod() => ModManifest.Embedded().Mods.Single(m => m.Id == "dxvk");

    // wow-optimize offers Mod Defaults (no settings file, so a fresh install writes none) and Fewer Diagnostics,
    // which turns off only its logging and diagnostic switches.
    [Fact]
    public void WowOptimizeHasDiagnosticsPreset()
    {
        var file = ModPresets.PresetFile(ModManifest.Embedded().Mods.Single(m => m.Id == "wow-optimize"))!;
        Assert.Equal("WTF/wow_opt.ini", file.Path);
        Assert.True(ModPresets.InstallsNothing(file));
        var ini = System.Text.Encoding.UTF8.GetString(ModPresets.Content(Preset(file, "fewer-diagnostics"))!);
        Assert.All(new[] { "SessionLogs=0", "NetDiag=0", "ClientCodeAudit=0", "FlightRecorder=0", "FileAttrCensus=0", "LuaCompileCensus=0" },
            s => Assert.Contains(s, ini));
        Assert.DoesNotContain("=1", ini);
    }

    private static ModPreset Preset(ModFile file, string id) => file.Presets!.Single(p => p.Id == id);

    // DXVK offers the NVIDIA multisampling presets, downloaded from this repo so launchers built before them get them.
    [Fact]
    public void DxvkHasNvidiaPresets()
    {
        var file = ModPresets.PresetFile(DxvkMod())!;
        Assert.Equal(["default", "original-cursor", "nvidia-msaa", "nvidia-msaa-original-cursor"], file.Presets!.Select(p => p.Id));
        Assert.All(file.Presets!.Where(p => p.Id.StartsWith("nvidia")), p => Assert.True(p.IsDownloaded));
    }

    // A preset downloaded from this repo names a file that's in the repo's Presets folder.
    [Fact]
    public void RepoPresetsExist()
    {
        var presets = ModManifest.Embedded().Mods.SelectMany(m => m.Files).SelectMany(f => f.Presets ?? [])
            .Where(p => p.Url?.StartsWith(LiveList.RepoFolder, StringComparison.Ordinal) == true).ToList();
        Assert.NotEmpty(presets);
        Assert.All(presets, p =>
        {
            var name = p.Url![(LiveList.RepoFolder + "Mods/Presets/").Length..];
            Assert.NotNull(typeof(ModPresets).Assembly.GetManifestResourceStream($"SynastriaLauncher.Core.Mods.Presets.{name}"));
        });
    }

    // With no config file, Mod Defaults is current; a written preset reads as itself.
    [Fact]
    public void DetectsPresets()
    {
        var file = ModPresets.PresetFile(DxvkMod())!;
        Assert.Equal("default", ModPresets.Detect(file, Game, "DLLs").Current?.Id);
        Directory.CreateDirectory(Path.Combine(Game, "WTF"));
        File.WriteAllBytes(Path.Combine(Game, "WTF", "dxvk.conf"), ModPresets.Content(Preset(file, "original-cursor"))!);
        Assert.Equal("original-cursor", ModPresets.Detect(file, Game, "DLLs").Current?.Id);
    }

    // A fresh DXVK install writes no config, so DXVK runs on its own defaults.
    [Fact]
    public async Task FreshInstallWritesNoConfig()
    {
        var mod = DxvkMod() with { Files = [new ModFile("{dlls}/d3d9.dll", Content: "dll"), ModPresets.PresetFile(DxvkMod())!] };
        await ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken);
        Assert.True(File.Exists(Path.Combine(Game, "DLLs", "d3d9.dll")));
        Assert.False(File.Exists(Path.Combine(Game, "WTF", "dxvk.conf")));
    }

    // Choosing Mod Defaults saves the player's file as .bak and removes it.
    [Fact]
    public void ModDefaultsRemovesConfig()
    {
        var file = ModPresets.PresetFile(DxvkMod())!;
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(Game, "WTF")).FullName, "dxvk.conf");
        File.WriteAllText(path, "mine");
        ModPresets.Apply(file, Preset(file, "default"), Game, "DLLs");
        Assert.False(File.Exists(path));
        Assert.Equal("mine", File.ReadAllText(path + ".bak"));
        Assert.Equal("default", ModPresets.Detect(file, Game, "DLLs").Current?.Id);
    }

    // Line-ending differences still match a preset, and a file matching none reads as custom.
    [Fact]
    public void ToleratesLineEndingsAndSpotsCustom()
    {
        var file = ModPresets.PresetFile(DxvkMod())!;
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(Game, "WTF")).FullName, "dxvk.conf");
        File.WriteAllText(path, "d3d9.enlargeHardwareCursor = 1\r\n\r\n");
        Assert.Equal("original-cursor", ModPresets.Detect(file, Game, "DLLs").Current?.Id);
        File.WriteAllText(path, "d3d9.maxFrameRate = 60\n");
        Assert.True(ModPresets.Detect(file, Game, "DLLs").IsCustom);
    }

    // Applying a preset saves the player's file as .bak first.
    [Fact]
    public void ApplyingKeepsBackup()
    {
        var file = ModPresets.PresetFile(DxvkMod())!;
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(Game, "WTF")).FullName, "dxvk.conf");
        File.WriteAllText(path, "mine");
        ModPresets.Apply(file, Preset(file, "original-cursor"), Game, "DLLs");
        Assert.Equal("mine", File.ReadAllText(path + ".bak"));
        Assert.Equal("original-cursor", ModPresets.Detect(file, Game, "DLLs").Current?.Id);
    }

    // A disabled mod's config is found, and changed, where it's parked.
    [Fact]
    public void PresetsFollowParkedConfig()
    {
        var file = new ModFile("{dlls}/Test.conf", Config: true, Presets: ModPresets.PresetFile(DxvkMod())!.Presets);
        var parked = Path.Combine(Directory.CreateDirectory(Path.Combine(Game, "DLLs", "_Disabled")).FullName, "Test.conf");
        File.WriteAllText(parked, "mine");
        ModPresets.Apply(file, Preset(file, "original-cursor"), Game, "DLLs");
        Assert.Equal("original-cursor", ModPresets.Detect(file, Game, "DLLs").Current?.Id);
        Assert.False(File.Exists(Path.Combine(Game, "DLLs", "Test.conf")));
    }

    // No mod in the built-in manifest installs a proxy loader such as version.dll or dinput8.dll.
    [Fact]
    public void ManifestHasNoProxyLoaders() =>
        Assert.DoesNotContain(AllFiles(), ModInstaller.IsProxy);

    // Every downloaded file other than a settings file has a pinned hash, so a changed upstream file is refused.
    [Fact]
    public void DownloadedFilesArePinned() =>
        Assert.All(AllFiles().Where(f => f.Url is not null && !f.Config), f => Assert.Matches("^[0-9a-f]{64}$", f.Sha256 ?? ""));

    private static IEnumerable<ModFile> AllFiles() =>
        ModManifest.Embedded().Mods.SelectMany(m => m.Files.Concat((m.Versions ?? []).SelectMany(v => v.Files)));

    // DXVK's versions for older Radeon cards swap only the DLL and keep the settings presets; an unknown choice
    // gives the listed version.
    [Theory]
    [InlineData("amd-rdna", "v2.7.1")]
    [InlineData("amd-polaris-vega", "v2.6.2")]
    public void DxvkOffersOlderVersions(string id, string version)
    {
        var mod = DxvkMod();
        var older = mod.At(id);
        Assert.Equal(version, older.Version);
        Assert.Contains($"/{version}/", older.Files.Single(f => !f.Config).Url);
        Assert.Same(ModPresets.PresetFile(mod), ModPresets.PresetFile(older));
        Assert.Same(mod, mod.At(null));
        Assert.Same(mod, mod.At("gone"));
    }

    // A published list is refused when another version adds a file, replaces settings, isn't https or is listed twice.
    [Fact]
    public void RefusesBadVersions()
    {
        static ModVersion Version(ModFile file) => new("old", "Old", "", "0", [file]);
        var mod = TestMod("https://example.com/a.zip");
        var good = Version(new ModFile("{dlls}/Test.dll", "https://example.com/b.zip"));
        Assert.Empty(new ModManifest(99, [mod with { Versions = [good] }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Versions = [good, good] }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Versions = [Version(new ModFile("..\\evil.dll", Content: "x"))] }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Versions = [Version(new ModFile("{dlls}/Test.ini", Content: "x"))] }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Versions = [Version(new ModFile("{dlls}/Test.dll", "http://example.com/b.zip"))] }]).Problems());
    }

    private ModDefinition VersionedMod(string? oldSha = null) =>
        TestMod(MakeZip(("Test.dll", "new"), ("Test.ini", "ini")), Sha("new")) with
        {
            Versions = [new ModVersion("old", "Old", "", "0", [new ModFile("{dlls}/Test.dll", MakeZip(("Test.dll", "old")), "Test.dll", oldSha ?? Sha("old"))])],
        };

    // Switching versions replaces the DLL, and only the chosen version then reads as installed, so the listed one
    // isn't offered as an update.
    [Fact]
    public async Task SwitchesVersions()
    {
        var mod = VersionedMod();
        await ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken);
        var record = await ModInstaller.SwitchVersionAsync(_github, mod.At("old"), Game, "DLLs", disabled: false, TestContext.Current.CancellationToken);
        Assert.Equal("old", File.ReadAllText(Path.Combine(Game, "DLLs", "Test.dll")));
        Assert.Equal("0", record.Version);
        Assert.Equal(ModState.Installed, ModInstaller.Detect(mod.At("old"), Game, "DLLs", record));
        Assert.Equal(ModState.OtherVersion, ModInstaller.Detect(mod, Game, "DLLs", record));
    }

    // A disabled mod stays disabled through a switch, with the player's settings kept, and through a failed one, with
    // its old DLL kept too.
    [Theory]
    [InlineData(false, "old")]
    [InlineData(true, "new")]
    public async Task SwitchingKeepsADisabledModParked(bool fails, string dll)
    {
        var mod = VersionedMod(fails ? Sha("something else") : null);
        await ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken);
        File.WriteAllText(Path.Combine(Game, "DLLs", "Test.ini"), "mine");
        ModInstaller.SetEnabled(mod, Game, "DLLs", enabled: false);
        var error = await Record.ExceptionAsync(() =>
            ModInstaller.SwitchVersionAsync(_github, mod.At("old"), Game, "DLLs", disabled: true, TestContext.Current.CancellationToken));
        Assert.Equal(fails, error is InvalidDataException);
        Assert.Equal(ModState.Disabled, ModInstaller.Detect(mod.At("old"), Game, "DLLs", null));
        Assert.Equal(dll, File.ReadAllText(Path.Combine(Game, "DLLs", "_Disabled", "Test.dll")));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(Game, "DLLs", "_Disabled", "Test.ini")));
    }

    // The chosen versions survive saving and loading the launcher's data.
    [Fact]
    public void RemembersChosenVersions()
    {
        var path = Path.Combine(_root, "launcher.json");
        new LauncherData { ModVersions = { ["dxvk"] = "amd-rdna" } }.Save(path);
        Assert.Equal("amd-rdna", LauncherData.Load(path).ModVersions["dxvk"]);
    }

    private const string FollowedRepo = "someone/Mod";

    // A repo with one release, like an author who deletes the old one with each new one. A null tag is GitHub failing.
    private sealed class FakeReleases(string? tag, string dll, bool hasDownload = true) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;
            var response = new HttpResponseMessage(tag is null ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NotFound);
            if (tag is not null && url == $"https://github.com/{FollowedRepo}/releases/latest")
            {
                response = new HttpResponseMessage(HttpStatusCode.Found);
                response.Headers.Location = new Uri($"https://github.com/{FollowedRepo}/releases/tag/{tag}");
            }
            else if (hasDownload && url == $"https://github.com/{FollowedRepo}/releases/download/{tag}/Test.dll")
            {
                response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(dll) };
            }
            else if (hasDownload && url == $"https://github.com/{FollowedRepo}/releases/download/{tag}/Test.ini")
            {
                response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"stock={tag}") };
            }
            return Task.FromResult(response);
        }
    }

    private static ModDefinition FollowedMod(string version = "v1") => new("test", "Test", "", null, null, null, version, [],
        [new ModFile("{dlls}/Test.dll", $"https://github.com/{FollowedRepo}/releases/download/{version}/Test.dll", Sha256: Sha("one"))],
        FollowLatest: true);

    private static ModDefinition FollowedModWithSettings() => FollowedMod() with
    {
        Files = [.. FollowedMod().Files, new ModFile("{dlls}/Test.ini", Config: true, Presets: [
            new ModPreset("default", "Mod Defaults", "", Url: $"https://github.com/{FollowedRepo}/releases/download/v1/Test.ini")])],
    };

    private string TestIni => Path.Combine(Game, "DLLs", "Test.ini");

    // Updating to a new release replaces a settings file still matching the old release's, and reads as Mod Defaults.
    [Fact]
    public async Task UpdateReplacesUntouchedSettings()
    {
        using var v1 = new GitHubKeyless(new FakeReleases("v1", "one"));
        var old = await ModReleases.LatestAsync(v1, FollowedModWithSettings(), null, TestContext.Current.CancellationToken);
        var record = await ModInstaller.InstallAsync(v1, old, Game, "DLLs", TestContext.Current.CancellationToken);
        Assert.Equal("stock=v1", File.ReadAllText(TestIni));
        using var v2 = new GitHubKeyless(new FakeReleases("v2", "two"));
        var latest = await ModReleases.LatestAsync(v2, FollowedModWithSettings(), record, TestContext.Current.CancellationToken);
        Assert.EndsWith("/v2/Test.ini", latest.Files[1].Presets![0].Url);
        await ModInstaller.InstallAsync(v2, latest, Game, "DLLs", TestContext.Current.CancellationToken, record.Version);
        Assert.Equal("stock=v2", File.ReadAllText(TestIni));
        Assert.Equal("default", ModPresets.Detect(ModPresets.PresetFile(latest)!, Game, "DLLs").Current?.Id);
    }

    // Updating keeps a settings file the player changed, which reads as custom against the new release's.
    [Fact]
    public async Task UpdateKeepsChangedSettings()
    {
        using var v1 = new GitHubKeyless(new FakeReleases("v1", "one"));
        var old = await ModReleases.LatestAsync(v1, FollowedModWithSettings(), null, TestContext.Current.CancellationToken);
        var record = await ModInstaller.InstallAsync(v1, old, Game, "DLLs", TestContext.Current.CancellationToken);
        File.WriteAllText(TestIni, "tuned=1");
        using var v2 = new GitHubKeyless(new FakeReleases("v2", "two"));
        var latest = await ModReleases.LatestAsync(v2, FollowedModWithSettings(), record, TestContext.Current.CancellationToken);
        await ModInstaller.InstallAsync(v2, latest, Game, "DLLs", TestContext.Current.CancellationToken, record.Version);
        Assert.Equal("tuned=1", File.ReadAllText(TestIni));
        Assert.True(ModPresets.Detect(ModPresets.PresetFile(latest)!, Game, "DLLs").IsCustom);
    }

    // Lexara and Luxvelum follow their author's latest release; DXVK and the rest stay on the listed one.
    [Fact]
    public void OnlyLexaraAndLuxvelumFollowTheirAuthor() =>
        Assert.Equal(["lexara", "luxvelum"], ModManifest.Embedded().Mods.Where(m => m.FollowLatest).Select(m => m.Id).Order());

    // A newer release than the pinned one is offered as an update, installs without a pinned hash, and then reads as
    // installed.
    [Fact]
    public async Task FollowsTheLatestRelease()
    {
        using var github = new GitHubKeyless(new FakeReleases("v2", "two"));
        var old = new ModRecord("v1", new Dictionary<string, string> { ["{dlls}/Test.dll"] = Sha("one") }, DateTime.Now);
        Directory.CreateDirectory(Path.Combine(Game, "DLLs"));
        File.WriteAllText(Path.Combine(Game, "DLLs", "Test.dll"), "one");
        var latest = await ModReleases.LatestAsync(github, FollowedMod(), old, TestContext.Current.CancellationToken);
        Assert.Equal("v2", latest.Version);
        Assert.Equal(ModState.OtherVersion, ModInstaller.Detect(latest, Game, "DLLs", old));
        var record = await ModInstaller.InstallAsync(github, latest, Game, "DLLs", TestContext.Current.CancellationToken);
        Assert.Equal("v2", record.Version);
        Assert.Equal("two", File.ReadAllText(Path.Combine(Game, "DLLs", "Test.dll")));
        Assert.Equal(ModState.Installed, ModInstaller.Detect(latest, Game, "DLLs", record));
    }

    // A mod that doesn't follow its author stays on the listed release.
    [Fact]
    public async Task OtherModsStayPinned()
    {
        using var github = new GitHubKeyless(new FakeReleases("v2", "two"));
        var pinned = FollowedMod() with { FollowLatest = false };
        Assert.Same(pinned, await ModReleases.LatestAsync(github, pinned, null, TestContext.Current.CancellationToken));
    }

    // Files replaced under the pinned tag still install for a mod that follows its author, and read as installed.
    [Fact]
    public async Task FollowedModTakesReplacedFiles()
    {
        using var github = new GitHubKeyless(new FakeReleases("v1", "one again"));
        var mod = await ModReleases.LatestAsync(github, FollowedMod(), null, TestContext.Current.CancellationToken);
        var record = await ModInstaller.InstallAsync(github, mod, Game, "DLLs", TestContext.Current.CancellationToken);
        Assert.Equal(ModState.Installed, ModInstaller.Detect(mod, Game, "DLLs", record));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            ModInstaller.InstallAsync(github, mod with { FollowLatest = false }, Game, "DLLs", TestContext.Current.CancellationToken));
    }

    // When GitHub can't be reached, an installed release newer than the pinned one isn't offered the older one, and a
    // mod that isn't installed stays on the listed release.
    [Fact]
    public async Task NeverOffersAnOlderReleaseOffline()
    {
        using var github = new GitHubKeyless(new FakeReleases(null, ""));
        Directory.CreateDirectory(Path.Combine(Game, "DLLs"));
        File.WriteAllText(Path.Combine(Game, "DLLs", "Test.dll"), "two");
        var record = new ModRecord("v2", new Dictionary<string, string> { ["{dlls}/Test.dll"] = Sha("two") }, DateTime.Now);
        var mod = await ModReleases.LatestAsync(github, FollowedMod(), record, TestContext.Current.CancellationToken);
        Assert.Equal("v2", mod.Version);
        Assert.Equal(ModState.Installed, ModInstaller.Detect(mod, Game, "DLLs", record));
        Assert.Equal("v1", (await ModReleases.LatestAsync(github, FollowedMod(), null, TestContext.Current.CancellationToken)).Version);
    }

    // A release without the expected download leaves the installed files alone.
    [Fact]
    public async Task ReleaseMissingItsDownloadChangesNothing()
    {
        using var github = new GitHubKeyless(new FakeReleases("v2", "two", hasDownload: false));
        Directory.CreateDirectory(Path.Combine(Game, "DLLs"));
        File.WriteAllText(Path.Combine(Game, "DLLs", "Test.dll"), "one");
        var latest = await ModReleases.LatestAsync(github, FollowedMod(), null, TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            ModInstaller.InstallAsync(github, latest, Game, "DLLs", TestContext.Current.CancellationToken));
        Assert.Equal("one", File.ReadAllText(Path.Combine(Game, "DLLs", "Test.dll")));
    }

    // A published list is refused when a mod that follows its author has a version that isn't its release's tag,
    // downloads from elsewhere (presets included), or other versions to choose from.
    [Fact]
    public void RefusesModsThatCannotFollow()
    {
        var mod = FollowedMod();
        Assert.Empty(new ModManifest(99, [mod]).Problems());
        Assert.Empty(new ModManifest(99, [FollowedModWithSettings()]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Files = [.. mod.Files, new ModFile("x.ini", Config: true,
            Presets: [new ModPreset("default", "Mod Defaults", "", Url: "https://example.com/x.ini")])] }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Version = "1" }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Files = [.. mod.Files, new ModFile("x.dll", "https://example.com/x.dll")] }]).Problems());
        Assert.NotEmpty(new ModManifest(99, [mod with { Versions = [new ModVersion("old", "Old", "", "0", mod.Files)] }]).Problems());
    }

    // A manifest entry that would install a proxy loader is refused before anything is written.
    [Fact]
    public async Task RefusesProxyLoaders()
    {
        var url = MakeZip(("version.dll", "proxy"));
        var mod = new ModDefinition("p", "P", "", null, null, null, "1", [], [new ModFile("version.dll", url, "version.dll")]);
        await Assert.ThrowsAsync<InvalidDataException>(() => ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken));
        Assert.False(File.Exists(Path.Combine(Game, "version.dll")));
    }

    private static ModDefinition TestMod(string url, string? sha = null) => new("test", "Test", "", null, null, null, "1", [],
    [
        new ModFile("{dlls}/Test.dll", url, "Test.dll", sha),
        new ModFile("{dlls}/Test.ini", url, "Test.ini", Config: true),
        new ModFile("WTF/test.conf", Content: "a = 1", Config: true),
    ]);

    // Installing writes entries found at any depth, records hashes, and detects as installed afterwards.
    [Fact]
    public async Task InstallsAndDetects()
    {
        var mod = TestMod(MakeZip(("pkg/bin/Test.dll", "dll"), ("pkg/Test.ini", "ini")));
        Assert.Equal(ModState.NotInstalled, ModInstaller.Detect(mod, Game, "DLLs", null));
        var record = await ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken);
        Assert.Equal("dll", File.ReadAllText(Path.Combine(Game, "DLLs", "Test.dll")));
        Assert.Equal("a = 1", File.ReadAllText(Path.Combine(Game, "WTF", "test.conf")));
        Assert.Equal(Sha("dll"), record.Hashes["{dlls}/Test.dll"]);
        Assert.Equal(ModState.Installed, ModInstaller.Detect(mod, Game, "DLLs", record));
        Assert.Equal(ModState.OtherVersion, ModInstaller.Detect(mod, Game, "DLLs", null));
    }

    // A config file the player already has is never overwritten, and removal leaves it in place.
    [Fact]
    public async Task KeepsConfigFiles()
    {
        var mod = TestMod(MakeZip(("Test.dll", "dll"), ("Test.ini", "new")));
        Directory.CreateDirectory(Path.Combine(Game, "DLLs"));
        File.WriteAllText(Path.Combine(Game, "DLLs", "Test.ini"), "mine");
        await ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken);
        Assert.Equal("mine", File.ReadAllText(Path.Combine(Game, "DLLs", "Test.ini")));
        ModInstaller.Uninstall(mod, Game, "DLLs");
        Assert.False(File.Exists(Path.Combine(Game, "DLLs", "Test.dll")));
        Assert.True(File.Exists(Path.Combine(Game, "DLLs", "Test.ini")));
    }

    // Disabling parks a DLL mod's files in _Disabled (config included) and enabling brings them back.
    [Fact]
    public async Task DisablesAndEnables()
    {
        var mod = TestMod(MakeZip(("Test.dll", "dll"), ("Test.ini", "ini"))) with
        {
            Files = [new ModFile("{dlls}/Test.dll", null, Content: "dll"), new ModFile("{dlls}/Test.ini", Content: "ini", Config: true)],
        };
        var record = await ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken);
        ModInstaller.SetEnabled(mod, Game, "DLLs", enabled: false);
        Assert.Equal(ModState.Disabled, ModInstaller.Detect(mod, Game, "DLLs", record));
        Assert.True(File.Exists(Path.Combine(Game, "DLLs", "_Disabled", "Test.ini")));
        ModInstaller.SetEnabled(mod, Game, "DLLs", enabled: true);
        Assert.Equal(ModState.Installed, ModInstaller.Detect(mod, Game, "DLLs", record));
    }

    // A pinned hash that doesn't match stops the install before anything is written.
    [Fact]
    public async Task RefusesWrongHash()
    {
        var mod = TestMod(MakeZip(("Test.dll", "tampered"), ("Test.ini", "")), Sha("dll"));
        await Assert.ThrowsAsync<InvalidDataException>(() => ModInstaller.InstallAsync(_github, mod, Game, "DLLs", TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(Path.Combine(Game, "DLLs")));
    }

    // A required entry missing from the download fails; an optional one is skipped.
    [Fact]
    public async Task HandlesMissingEntries()
    {
        var url = MakeZip(("Other.dll", ""));
        await Assert.ThrowsAsync<InvalidDataException>(() => ModInstaller.InstallAsync(_github, TestMod(url), Game, "DLLs", TestContext.Current.CancellationToken));
        var optional = new ModDefinition("o", "O", "", null, null, null, "1", [], [new ModFile("{dlls}/x.sym", url, "x.sym", Optional: true)]);
        var record = await ModInstaller.InstallAsync(_github, optional, Game, "DLLs", TestContext.Current.CancellationToken);
        Assert.Empty(record.Hashes);
    }

    // The DLL folder setting decides where {dlls} files go.
    [Fact]
    public void ResolvesDllFolder() =>
        Assert.Equal(Path.Combine("G", "Mods", "Native", "a.dll"), ModInstaller.ResolvePath("G", @"Mods\Native", "{dlls}/a.dll"));

    // Launcher release tags parse with or without a leading v.
    [Theory]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("0.4", "0.4")]
    [InlineData("build-1", null)]
    public void ParsesLauncherTags(string tag, string? expected) =>
        Assert.Equal(expected, SelfUpdate.ParseTag(tag)?.ToString());
}
