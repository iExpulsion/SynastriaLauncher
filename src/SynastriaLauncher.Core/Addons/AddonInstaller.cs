using SynastriaLauncher.Core.GitHub;

namespace SynastriaLauncher.Core.Addons;

public sealed class LinkedFolderException(string folder)
    : IOException($"{folder} is linked to a folder somewhere else, so the launcher leaves it alone");

// Files are the new version's own stamps, even for the Kept files, so the player's changes still show as changes and
// the next update keeps them again.
public sealed record AddonUpdate(IReadOnlyList<string> Folders, Dictionary<string, FileStamp> Files, IReadOnlyList<string> Kept);

public static class AddonInstaller
{
    // A repo with releases installs its latest one: the packaged download when there is one (it often bundles
    // libraries the source lacks), else the release's source. A repo without releases, or one the player switched to
    // Latest Commits, installs the default branch's head. A packaged zip in the repo installs that file as of its last
    // commit. Previous and replaceOverlaps work as in UpdateFromArchiveAsync.
    public static async Task<(InstallRecord Record, IReadOnlyList<string> Kept)?> InstallAsync(GitHubKeyless github, AddonCheck check,
        string addOnsPath, bool keepBackup, InstallRecord? previous, Func<IReadOnlyList<string>, Task<bool>> replaceOverlaps,
        CancellationToken cancel = default)
    {
        var repo = check.Source.Repo;
        var tag = check.LatestCommits ? null : check.ReleaseTag;
        var asset = tag is null ? null : Archives.Best(await github.GetReleaseAssetsAsync(repo, tag, cancel), a => a.Name);
        var gitRef = check.HeadSha ?? check.DefaultBranch ?? "HEAD";
        var url = check.Source.Zip is { } zip ? GitHubKeyless.RawUrl(repo, gitRef, zip)
            : asset?.Url ?? (tag is not null ? GitHubKeyless.TagSourceZipUrl(repo, tag) : GitHubKeyless.SourceZipUrl(repo, gitRef));
        var temp = Directory.CreateTempSubdirectory("launcher-addon-").FullName;
        try
        {
            var download = Path.Combine(temp, "download");
            await github.DownloadAsync(url, download, cancel);
            var update = await UpdateFromArchiveAsync(download, addOnsPath, keepBackup, previous, replaceOverlaps);
            return update is null ? null
                : (new InstallRecord(tag, tag is null ? check.HeadSha : null, update.Folders, DateTime.Now, update.Files,
                    Zip: check.Source.Zip), update.Kept);
        }
        finally
        {
            SafePaths.DeleteTemp(temp);
        }
    }

    // Installs the archive's addon folders over any already there and returns their names.
    public static IReadOnlyList<string> InstallFromArchive(string archivePath, string addOnsPath, bool keepBackup)
    {
        var temp = Directory.CreateTempSubdirectory("launcher-extract-").FullName;
        try
        {
            var addons = Unpack(archivePath, temp, addOnsPath);
            ReplaceAll(addons, addOnsPath, keepBackup);
            return addons.Keys.ToList();
        }
        finally
        {
            SafePaths.DeleteTemp(temp);
        }
    }

    // Installs the archive but keeps the files changed since the previous install, unless the new version changes the
    // same ones: replaceOverlaps is then asked whether to take its copies of those. Null, with nothing touched, when it
    // says no. Without a previous record everything is replaced. With changes, the old copy is always kept as .bak.
    public static async Task<AddonUpdate?> UpdateFromArchiveAsync(string archivePath, string addOnsPath, bool keepBackup,
        InstallRecord? previous, Func<IReadOnlyList<string>, Task<bool>> replaceOverlaps)
    {
        var temp = Directory.CreateTempSubdirectory("launcher-extract-").FullName;
        try
        {
            var addons = Unpack(archivePath, temp, addOnsPath);
            var release = addons
                .SelectMany(a => Directory.EnumerateFiles(a.Value, "*", SearchOption.AllDirectories)
                    .Select(f => (Path: Path.Combine(a.Key, Path.GetRelativePath(a.Value, f)), File: f)))
                .ToDictionary(f => f.Path, f => f.File, StringComparer.OrdinalIgnoreCase);
            var edits = LocalEdits.Compare(addOnsPath, previous, release);
            AddonUpdate? update = null;
            if (edits.Overlaps.Count == 0 || await replaceOverlaps(edits.Overlaps))
            {
                update = new AddonUpdate(addons.Keys.ToList(), InstalledFiles.Stamp(release), edits.Kept);
                edits.CopyKept(addOnsPath, addons);
                ReplaceAll(addons, addOnsPath, keepBackup || edits.Any);
            }
            return update;
        }
        finally
        {
            SafePaths.DeleteTemp(temp);
        }
    }

    // Every folder holding a .toc (outside Libs) is an addon, named after its folder, or after its shortest .toc
    // when it sits at the archive root. Only the shallowest such folders count (siblings like Foo and Foo_Options
    // both do; Foo/legacy/Old.toc doesn't). Returns each addon's folder name with its unpacked folder.
    private static Dictionary<string, string> Unpack(string archivePath, string temp, string addOnsPath)
    {
        Archives.ExtractTo(archivePath, temp);
        var top = Directory.GetFileSystemEntries(temp);
        var root = top.Length == 1 && Directory.Exists(top[0]) ? top[0] : temp;
        var groups = Directory.EnumerateFiles(temp, "*.toc", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(temp, f).Split(Path.DirectorySeparatorChar)
                .Contains("Libs", StringComparer.OrdinalIgnoreCase))
            .GroupBy(f => Path.GetDirectoryName(f)!)
            .ToList();
        var minDepth = groups.Count == 0 ? 0 : groups.Min(g => Depth(g.Key));
        var addons = groups.Where(g => Depth(g.Key) == minDepth)
            .Select(g => (Source: g.Key, Name: g.Key == root
                ? g.Select(Path.GetFileNameWithoutExtension).OrderBy(n => n!.Length).First()!
                : Path.GetFileName(g.Key)))
            .ToList();
        var unusable = addons.Select(a => a.Name).FirstOrDefault(n => !SafePaths.IsChildFolder(addOnsPath, n));
        var linked = addons.Select(a => a.Name)
            .FirstOrDefault(n => SafePaths.IsChildFolder(addOnsPath, n) && IsLink(Path.Combine(addOnsPath, n)));
        if (addons.Count == 0)
        {
            throw new InvalidDataException("The download has no .toc file outside Libs, so it isn't an addon");
        }
        else if (unusable is not null)
        {
            throw new InvalidDataException($"The download names an addon folder \"{unusable}\" that can't be used, so nothing was installed");
        }
        else if (linked is not null)
        {
            throw new LinkedFolderException(linked);
        }
        else
        {
            // Two folders of one name (a/Foo and b/Foo) install as one, the last winning.
            var named = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            addons.ForEach(a => named[a.Name] = a.Source);
            return named;
        }
    }

    private static void ReplaceAll(Dictionary<string, string> addons, string addOnsPath, bool keepBackup)
    {
        Directory.CreateDirectory(addOnsPath);
        foreach (var (name, source) in addons)
        {
            Replace(source, Path.Combine(addOnsPath, name), keepBackup);
        }
    }

    private static int Depth(string path) => path.Split(Path.DirectorySeparatorChar).Length;

    private static bool IsLink(string folder) => Directory.Exists(folder) && new DirectoryInfo(folder).LinkTarget is not null;

    private static void Replace(string source, string target, bool keepBackup)
    {
        var backup = target + ".bak";
        if (Directory.Exists(target) && keepBackup)
        {
            if (Directory.Exists(backup))
            {
                Directory.Delete(backup, recursive: true);
            }
            Directory.Move(target, backup);
        }
        else if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }
        CopyDirectory(source, target);
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var dir in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, dir)));
        }
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)), overwrite: true);
        }
    }

    public static void Uninstall(string addOnsPath, IEnumerable<string> folders)
    {
        var names = folders.ToList();
        var unusable = names.FirstOrDefault(f => !SafePaths.IsChildFolder(addOnsPath, f));
        var paths = names.Select(f => Path.Combine(addOnsPath, f)).Where(Directory.Exists).ToList();
        var linked = paths.FirstOrDefault(IsLink);
        if (unusable is not null)
        {
            throw new IOException($"\"{unusable}\" isn't a folder inside AddOns, so nothing was removed");
        }
        else if (linked is not null)
        {
            throw new LinkedFolderException(Path.GetFileName(linked));
        }
        else
        {
            paths.ForEach(p => Directory.Delete(p, recursive: true));
        }
    }
}
