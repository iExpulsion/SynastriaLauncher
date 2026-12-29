namespace SynastriaLauncher.Core.Addons;

// A GitHub repo the launcher tracks. Folders are the addon folders it installs into AddOns; TocPath is the main
// .toc inside the repo, used to compare versions of a copy installed some other way. Requires lists the repos
// installed along with it (by Id); a Library is only there for the addons that require it. Zip is a packaged addon
// kept as a file inside the repo (a collection of addons): it installs that file, and follows the commits that change
// it. Such an addon's Id is the repo and the zip, so one collection can hold many; any other addon's Id is its repo.
// AuthorName credits whoever wrote an addon the repo's owner only collects.
public sealed record AddonSource(string Repo, string Name, IReadOnlyList<string> Folders, string? TocPath, bool Curated,
    string? Description = null, IReadOnlyList<string>? Requires = null, bool Library = false, bool Wotlk = false,
    string? Zip = null, string? AuthorName = null)
{
    public string Id => Zip is null ? Repo : $"{Repo}:{Zip}";

    public static string RepoOf(string id) => id.Split(':')[0];

    public string Owner => Repo.Split('/')[0];

    public string Author => AuthorName ?? Owner;

    // Who gathered the addon into their collection, when that's someone other than its author.
    public string? Curator => Zip is not null && !string.Equals(Author, Owner, StringComparison.OrdinalIgnoreCase) ? Owner : null;

    public string PageUrl => Zip is null ? $"https://github.com/{Repo}" : $"https://github.com/{Repo}/blob/HEAD/{Zip}";
}

// Files holds each installed file's size, write time and hash (paths relative to AddOns), so later edits can be
// spotted. Name and Zip keep the addon's name and packaged file for when it leaves the curated list.
public sealed record InstallRecord(string? Tag, string? Sha, IReadOnlyList<string>? Folders, DateTime InstalledAt,
    Dictionary<string, FileStamp>? Files = null, string? Name = null, string? Zip = null);

// Hash is null in records written before it was added; those fall back to size and write time alone.
public sealed record FileStamp(long Size, DateTime WrittenUtc, string? Hash = null);

public static class InstalledFiles
{
    public static Dictionary<string, FileStamp> Stamp(string addOnsPath, IEnumerable<string> folders) =>
        Stamp(FilesIn(addOnsPath, folders).ToDictionary(f => Path.GetRelativePath(addOnsPath, f)));

    // Files maps each path relative to AddOns to the file to read.
    public static Dictionary<string, FileStamp> Stamp(IReadOnlyDictionary<string, string> files) =>
        files.ToDictionary(p => p.Key,
            p => new FileStamp(new FileInfo(p.Value).Length, File.GetLastWriteTimeUtc(p.Value), Mods.ModInstaller.Sha256Of(p.Value)));

    // Files changed, added or removed since install. The game's own cache files (WTF) live elsewhere, so anything
    // different inside the addon's folders was done by hand or by another tool. A new write time alone isn't a
    // change: a backup restored or the same release copied over keeps the same contents.
    public static IReadOnlyList<string> Changed(string addOnsPath, InstallRecord? record)
    {
        var now = record?.Files is { Count: > 0 } && record.Folders is { } folders
            ? FilesIn(addOnsPath, folders).ToDictionary(f => Path.GetRelativePath(addOnsPath, f))
            : null;
        return now is null ? []
            : now.Where(p => !(record!.Files!.TryGetValue(p.Key, out var then) && Unchanged(p.Value, then))).Select(p => p.Key)
                .Concat(record!.Files!.Keys.Where(k => !now.ContainsKey(k)))
                .ToList();
    }

    static IEnumerable<string> FilesIn(string addOnsPath, IEnumerable<string> folders) =>
        folders.Select(f => Path.Combine(addOnsPath, f))
            .Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories));

    static bool Unchanged(string file, FileStamp then) =>
        new FileInfo(file).Length == then.Size
        && (File.GetLastWriteTimeUtc(file) == then.WrittenUtc || then.Hash is not null && Mods.ModInstaller.Sha256Of(file) == then.Hash);
}

