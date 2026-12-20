using System.Text.Json;
using System.Text.Json.Serialization;
using SynastriaLauncher.Core.GitHub;

namespace SynastriaLauncher.Core.Mods;

// One file a mod puts in the game folder. "{dlls}" in the path is the DLL Loader's folder. The file comes from
// url (an archive entry matched by file name at any depth when entry is set), or from content. Config files are
// written only when missing and kept on removal, since players edit them. A pinned sha256 must match.
// Presets apply only to config files; the first one is what a fresh install writes.
public sealed record ModFile(
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("url")] string? Url = null,
    [property: JsonPropertyName("entry")] string? Entry = null,
    [property: JsonPropertyName("sha256")] string? Sha256 = null,
    [property: JsonPropertyName("content")] string? Content = null,
    [property: JsonPropertyName("config")] bool Config = false,
    [property: JsonPropertyName("optional")] bool Optional = false,
    [property: JsonPropertyName("presets")] IReadOnlyList<ModPreset>? Presets = null,
    [property: JsonPropertyName("bundled")] string? Bundled = null);

// A complete config file shipped inside the launcher (Mods/Presets/<file>); one downloaded from someone else's
// site (url, or an archive entry with entry), kept in the preset cache; another preset of the same file (base) with
// some key=value settings changed (set), so it follows that one's updates; or none of these, no config at all so
// the mod runs on its own built-in defaults.
public sealed record ModPreset(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("file")] string? File = null,
    [property: JsonPropertyName("url")] string? Url = null,
    [property: JsonPropertyName("entry")] string? Entry = null,
    [property: JsonPropertyName("base")] string? Base = null,
    [property: JsonPropertyName("set")] Dictionary<string, string>? Set = null)
{
    public bool IsNone => File is null && Url is null && Base is null;
    public bool IsDownloaded => File is null && Url is not null;
}

// Another version of a mod the player can choose, for hardware the listed one doesn't suit. Its files replace the
// mod's files at the same paths; everything else, settings presets included, is shared.
public sealed record ModVersion(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("files")] IReadOnlyList<ModFile> Files);

public sealed record ModDefinition(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("details")] string? Details,
    [property: JsonPropertyName("author")] string? Author,
    [property: JsonPropertyName("homepage")] string? Homepage,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("requires")] IReadOnlyList<string> Requires,
    [property: JsonPropertyName("files")] IReadOnlyList<ModFile> Files,
    [property: JsonPropertyName("origin")] string? Origin = null,
    [property: JsonPropertyName("onlyWith")] string? OnlyWith = null,
    [property: JsonPropertyName("builtFromSource")] bool BuiltFromSource = false,
    [property: JsonPropertyName("followsPart")] string? FollowsPart = null,
    [property: JsonPropertyName("warning")] string? Warning = null,
    [property: JsonPropertyName("versions")] IReadOnlyList<ModVersion>? Versions = null,
    [property: JsonPropertyName("followLatest")] bool FollowLatest = false)
{
    // The mod as the chosen version installs it; the listed version for null or a choice that has left the list.
    public ModDefinition At(string? versionId) =>
        Versions?.FirstOrDefault(v => v.Id == versionId) is { } chosen
            ? this with
            {
                Version = chosen.Version,
                Files = Files.Select(f => chosen.Files.FirstOrDefault(c => c.Path == f.Path) ?? f).ToList(),
            }
            : this;

    // A fix for a Project Reforged part: not listed on the Mods page, installed while that part is on and removed
    // when it's off. Older launchers ignore the field and list it as a normal mod.
    public bool FollowsReforged => FollowsPart is not null;

    // Made for Synastria and shipped inside the launcher, versus a community mod downloaded from its author.
    public bool IsSynastria => Origin == "synastria";
}

// Things a mod can depend on that aren't patches: "reforged" is Project Reforged's graphics overhaul.
public static class ClientFeatures
{
    public const string Reforged = "reforged";

    // Project Reforged installs lettered patches (patch-A.mpq and up); the stock client numbers its own.
    public static bool HasReforged(string gameFolder)
    {
        var data = Path.Combine(gameFolder, "Data");
        return Directory.Exists(data) && Directory.EnumerateFiles(data, "patch-?.mpq")
            .Any(f => char.IsAsciiLetter(Path.GetFileNameWithoutExtension(f)[^1]));
    }

    public static bool Has(string? feature, string gameFolder) =>
        feature is null || feature == Reforged && HasReforged(gameFolder);
}

public sealed record ModManifest(
    [property: JsonPropertyName("revision")] int Revision,
    [property: JsonPropertyName("mods")] IReadOnlyList<ModDefinition> Mods,
    [property: JsonPropertyName("minLauncher")] string? MinLauncher = null) : ILiveList
{
    public const string RemoteUrl = LiveList.RepoFolder + "Mods/mods.json";

    // Every file stays inside the game folder, downloads are https, and ids are unique. Another version only replaces
    // files the mod has, so switching or uninstalling never leaves one behind. A mod that follows its author's latest
    // release downloads everything from one release, presets included, and has no other versions.
    public IReadOnlyList<string> Problems()
    {
        var problems = Mods.GroupBy(m => m.Id).Where(g => g.Count() > 1).Select(g => $"{g.Key} is listed twice").ToList();
        problems.AddRange(Mods.SelectMany(m => m.Files.Where(f => !SafePaths.IsRelative(f.Path)).Select(f => $"{m.Id}: {f.Path} leaves the game folder")));
        problems.AddRange(Mods.SelectMany(m => (m.Versions ?? []).GroupBy(v => v.Id).Where(g => g.Count() > 1)
            .Select(g => $"{m.Id}: version {g.Key} is listed twice")));
        problems.AddRange(Mods.SelectMany(m => (m.Versions ?? []).SelectMany(v => v.Files)
            .Where(f => !m.Files.Any(own => own.Path == f.Path && !own.Config))
            .Select(f => $"{m.Id}: another version adds {f.Path}")));
        problems.AddRange(Mods.Where(m => m.FollowLatest
                && (ModReleases.Repo(m) is null || m.Versions is { Count: > 0 }))
            .Select(m => $"{m.Id}: can't follow its author's latest release"));
        problems.AddRange(Mods.SelectMany(m => m.Files).SelectMany(f => (f.Presets ?? [])
            .Where(p => p.Base is not null && !(f.Presets ?? []).Any(b => b.Id == p.Base && b.Base is null && !b.IsNone))
            .Select(p => $"{f.Path}: preset {p.Id} isn't based on another preset with a file")));
        var urls = Mods.SelectMany(m => m.Files.Concat((m.Versions ?? []).SelectMany(v => v.Files))
            .SelectMany(f => (f.Presets ?? []).Select(p => p.Url).Append(f.Url))
            .Where(u => u is not null).Select(u => (m.Id, Url: u!)));
        problems.AddRange(urls.Where(u => !u.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            .Select(u => $"{u.Id}: {u.Url} isn't an https download"));
        return problems;
    }

    public static ModManifest Parse(string json) =>
        JsonSerializer.Deserialize(json, CoreJson.Default.ModManifest) ?? throw new JsonException("Empty mods manifest");

    public static ModManifest Embedded()
    {
        using var stream = typeof(ModManifest).Assembly.GetManifestResourceStream("SynastriaLauncher.Core.Mods.mods.json")!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    // A mods.json beside launcher.json replaces everything (for testing local packages through file:// URLs).
    public static Task<ModManifest> LoadAsync(GitHubKeyless github, string overridePath, Version launcher,
        CancellationToken cancel = default) =>
        LiveList.LoadAsync(github, RemoteUrl, overridePath, Parse, Embedded(), launcher, cancel);
}

public sealed record ModRecord(string Version, Dictionary<string, string> Hashes, DateTime InstalledAt);
