using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace SynastriaLauncher.Core;

public enum NoteKind
{
    Heading,
    Bullet,
    Text,
}

// One line of release notes. Lead is a bold opening ("Patches:") shown before the rest.
public sealed record NoteLine(NoteKind Kind, string Text, string? Lead = null)
{
    public bool IsHeading => Kind == NoteKind.Heading;
    public bool IsBullet => Kind == NoteKind.Bullet;
    public bool IsText => Kind == NoteKind.Text;
    public bool HasLead => !string.IsNullOrEmpty(Lead);
    public string LeadPrefix => HasLead ? Lead + " " : "";
}

public sealed record NoteRelease(string Version, DateTimeOffset? Date, IReadOnlyList<NoteLine> Lines)
{
    public string DateLabel => Date?.ToLocalTime().ToString("MMMM d, yyyy", CultureInfo.InvariantCulture) ?? "";
    public bool HasDate => Date is not null;
}

// Release notes from GitHub's releases Atom feed (keyless, newest ten releases), and the pick of releases between
// what's installed and what an update brings.
public static partial class ReleaseNotes
{
    [GeneratedRegex(@"<entry>([\s\S]*?)</entry>")]
    private static partial Regex Entry();

    [GeneratedRegex(@"<link[^>]*href=""[^""]*/releases/tag/([^""]+)""")]
    private static partial Regex EntryTag();

    [GeneratedRegex(@"<updated>([^<]+)</updated>")]
    private static partial Regex EntryUpdated();

    [GeneratedRegex(@"<content[^>]*>([\s\S]*?)</content>")]
    private static partial Regex EntryContent();

    [GeneratedRegex(@"<(h[1-6]|li|p)\b[^>]*>([\s\S]*?)</\1>", RegexOptions.IgnoreCase)]
    private static partial Regex Block();

    [GeneratedRegex(@"^\s*<(strong|b)>([\s\S]*?)</\1>\s*", RegexOptions.IgnoreCase)]
    private static partial Regex BoldLead();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex Break();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    public static IReadOnlyList<NoteRelease> ParseAtom(string atom) =>
        Entry().Matches(atom).Select(m => m.Groups[1].Value).Select(entry =>
        {
            var tag = EntryTag().Match(entry) is { Success: true } t ? Uri.UnescapeDataString(t.Groups[1].Value) : "";
            var date = DateTimeOffset.TryParse(EntryUpdated().Match(entry).Groups[1].Value, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var d) ? d : (DateTimeOffset?)null;
            var html = WebUtility.HtmlDecode(EntryContent().Match(entry).Groups[1].Value);
            return new NoteRelease(tag, date, ParseHtml(html));
        }).Where(r => r.Version.Length > 0).ToList();

    public static IReadOnlyList<NoteLine> ParseHtml(string html) =>
        Block().Matches(html).Select(m =>
        {
            var kind = m.Groups[1].Value.ToLowerInvariant() switch
            {
                "li" => NoteKind.Bullet,
                "p" => NoteKind.Text,
                _ => NoteKind.Heading,
            };
            var inner = m.Groups[2].Value;
            var lead = BoldLead().Match(inner);
            return new NoteLine(kind, Plain(lead.Success ? inner[lead.Length..] : inner), lead.Success ? Plain(lead.Groups[2].Value) : null);
        }).Where(l => l.Text.Length > 0 || l.HasLead).ToList();

    private static string Plain(string html) =>
        Space().Replace(WebUtility.HtmlDecode(Tag().Replace(Break().Replace(html, " "), "")), " ").Trim();

    // The releases an update brings: newer than installed, up to latest, newest first. When either version can't be
    // read as a number, only the latest release.
    public static IReadOnlyList<NoteRelease> Between(IReadOnlyList<NoteRelease> releases, string? installed, string latest)
    {
        var from = installed is null ? null : Parse(installed);
        var to = Parse(latest);
        var picked = from is not null && to is not null
            ? releases.Where(r => Parse(r.Version) is { } v && v > from && v <= to).OrderByDescending(r => Parse(r.Version)).ToList()
            : [];
        return picked.Count > 0 ? picked
            : releases.Where(r => Same(r.Version, latest)).Take(1).ToList();
    }

    // Keeps at most maxLines lines across the releases (a release with no lines counts as one); hidden counts the rest.
    public static IReadOnlyList<NoteRelease> Cut(IReadOnlyList<NoteRelease> releases, int maxLines, out int hidden)
    {
        var kept = new List<NoteRelease>();
        var room = maxLines;
        hidden = 0;
        foreach (var release in releases)
        {
            if (room > 0)
            {
                var lines = release.Lines.Take(room).ToList();
                hidden += release.Lines.Count - lines.Count;
                room -= Math.Max(lines.Count, 1);
                kept.Add(release with { Lines = lines });
            }
            else
            {
                hidden += Math.Max(release.Lines.Count, 1);
            }
        }
        return kept;
    }

    public static Version? Parse(string version)
    {
        var key = version.Trim().TrimStart('v', 'V').Trim();
        var digits = new string(key.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray()).Trim('.');
        return Version.TryParse(digits.Contains('.') ? digits : digits + ".0", out var v)
            ? new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0))
            : null;
    }

    private static bool Same(string a, string b) =>
        string.Equals(a.Trim().TrimStart('v', 'V'), b.Trim().TrimStart('v', 'V'), StringComparison.OrdinalIgnoreCase);
}
