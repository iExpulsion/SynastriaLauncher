using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace SynastriaLauncher.Core.Reforged;

public sealed record ReforgedChange(string Version, DateTimeOffset? Date, IReadOnlyDictionary<string, IReadOnlyList<string>> ByPatch);

// Project Reforged's patch notes page: each version lists its changes under the patch letter they're in ("Patch C"),
// so a part's notes are the lines under its own letters.
public static partial class ReforgedChangelog
{
    public const string Page = "https://projectreforged.github.io/wotlk/changelog.html";

    [GeneratedRegex(@"class=""version-block[^""]*""")]
    private static partial Regex VersionBlock();

    [GeneratedRegex(@"version-num"">\s*([^<]+?)\s*<")]
    private static partial Regex VersionNum();

    [GeneratedRegex(@"version-date"">\s*([^<]+?)\s*<")]
    private static partial Regex VersionDate();

    [GeneratedRegex(@"patch-group-tag"">\s*Patch\s+([A-Za-z])\s*<([\s\S]*?)</ul>")]
    private static partial Regex PatchGroup();

    [GeneratedRegex(@"<li\b[^>]*>([\s\S]*?)</li>")]
    private static partial Regex Item();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    [GeneratedRegex(@"(\d+)(st|nd|rd|th)\b")]
    private static partial Regex Ordinal();

    public static IReadOnlyList<ReforgedChange> Parse(string html)
    {
        var starts = VersionBlock().Matches(html).Select(m => m.Index).Append(html.Length).ToList();
        var changes = new List<ReforgedChange>();
        for (var i = 0; i + 1 < starts.Count; i++)
        {
            var block = html[starts[i]..starts[i + 1]];
            var version = VersionNum().Match(block).Groups[1].Value.TrimStart('v', 'V');
            var byPatch = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (Match group in PatchGroup().Matches(block))
            {
                var letter = group.Groups[1].Value.ToUpperInvariant();
                var items = Item().Matches(group.Groups[2].Value).Select(m => Plain(m.Groups[1].Value)).Where(t => t.Length > 0);
                byPatch[letter] = (byPatch.GetValueOrDefault(letter) ?? []).Concat(items).ToList();
            }
            if (version.Length > 0)
            {
                changes.Add(new ReforgedChange(version, ParseDate(VersionDate().Match(block).Groups[1].Value), byPatch));
            }
        }
        return changes;
    }

    private static string Plain(string html) => Space().Replace(WebUtility.HtmlDecode(Tag().Replace(html, "")), " ").Trim();

    private static DateTimeOffset? ParseDate(string text) =>
        DateTime.TryParse(Ordinal().Replace(text, "$1"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var date)
            ? new DateTimeOffset(date)
            : null;

    public static string? Latest(IReadOnlyList<ReforgedChange> changes) =>
        changes.Where(c => ReleaseNotes.Parse(c.Version) is not null).MaxBy(c => ReleaseNotes.Parse(c.Version))?.Version;

    // What changed in a part's patch letters after the version it was last seen current at, newest first. With no
    // version seen, or nothing newer listed yet, only the newest version that touched them. Parts with several letters get a heading per letter.
    public static IReadOnlyList<NoteRelease> NotesFor(IReadOnlyList<ReforgedChange> changes, IReadOnlyList<string> letters, string? seen)
    {
        var from = seen is null ? null : ReleaseNotes.Parse(seen);
        var touching = changes
            .Where(c => ReleaseNotes.Parse(c.Version) is not null && letters.Any(c.ByPatch.ContainsKey))
            .OrderByDescending(c => ReleaseNotes.Parse(c.Version))
            .ToList();
        var newer = from is null ? [] : touching.Where(c => ReleaseNotes.Parse(c.Version) > from).ToList();
        var picked = newer.Count > 0 ? newer : touching.Take(1);
        return picked.Select(c => new NoteRelease("v" + c.Version, c.Date, letters
            .Where(c.ByPatch.ContainsKey)
            .SelectMany(letter => (letters.Count > 1 ? [new NoteLine(NoteKind.Heading, "Patch " + letter)] : Array.Empty<NoteLine>())
                .Concat(c.ByPatch[letter].Select(t => new NoteLine(NoteKind.Bullet, t))))
            .ToList())).ToList();
    }

    // The patch letters of a part's files: patch-B.mpq is B.
    public static IReadOnlyList<string> Letters(ReforgedPart part) =>
        part.Files.Select(f => Path.GetFileNameWithoutExtension(f)).Where(n => n.StartsWith("patch-", StringComparison.OrdinalIgnoreCase))
            .Select(n => n["patch-".Length..].ToUpperInvariant()).Where(l => l.Length == 1).ToList();
}
