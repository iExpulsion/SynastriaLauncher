using SynastriaLauncher.Core.Mods;

namespace SynastriaLauncher.Core.Addons;

// What an update does with the files the player changed (paths relative to AddOns). Kept are the ones the new version
// leaves as they were; Overlaps are the ones it changes too, or might, when the install has no hash to compare with.
public sealed record LocalEdits(IReadOnlyList<string> Kept, IReadOnlyList<string> Overlaps)
{
    public bool Any => Kept.Count + Overlaps.Count > 0;

    // Release maps each of the new version's files to its unpacked copy. Files that already match it are no edits.
    public static LocalEdits Compare(string addOnsPath, InstallRecord? previous, IReadOnlyDictionary<string, string> release)
    {
        var folders = release.Keys.Select(TopFolder).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var installed = new Dictionary<string, FileStamp>(previous?.Files ?? [], StringComparer.OrdinalIgnoreCase);
        var edits = InstalledFiles.Changed(addOnsPath, previous)
            .Where(f => folders.Contains(TopFolder(f)))
            .Select(f => (File: f, Mine: HashOf(Path.Combine(addOnsPath, f)), New: HashOf(release.GetValueOrDefault(f))))
            .Where(e => e.Mine != e.New)
            .ToLookup(e => installed.TryGetValue(e.File, out var was) ? was.Hash is not null && was.Hash == e.New : e.New is null,
                e => e.File);
        return new LocalEdits(edits[true].ToList(), edits[false].ToList());
    }

    // Puts the kept files into the unpacked new version: the player's copy, or nothing for a file they deleted.
    public void CopyKept(string addOnsPath, IReadOnlyDictionary<string, string> sources)
    {
        foreach (var file in Kept)
        {
            var mine = Path.Combine(addOnsPath, file);
            var target = Path.Combine(sources[TopFolder(file)], Path.GetRelativePath(TopFolder(file), file));
            if (File.Exists(mine))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(mine, target, overwrite: true);
            }
            else
            {
                File.Delete(target);
            }
        }
    }

    private static string TopFolder(string file) => file.Split(Path.DirectorySeparatorChar)[0];

    private static string? HashOf(string? file) => File.Exists(file) ? ModInstaller.Sha256Of(file) : null;
}
