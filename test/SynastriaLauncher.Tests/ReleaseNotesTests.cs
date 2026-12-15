// Covers release notes read from GitHub's releases Atom feed: parsing entries into headings, bullets with bold leads
// and paragraphs, picking the releases between installed and latest, and the hover card's line limit.

using SynastriaLauncher.Core;

namespace SynastriaLauncher.Tests;

public sealed class ReleaseNotesTests
{
    private static string Entry(string tag, string html) =>
        $"<entry><id>tag:github.com,2008:Repository/1/{tag}</id><updated>2026-12-04T01:31:19Z</updated>"
        + $"<link rel=\"alternate\" type=\"text/html\" href=\"https://github.com/o/r/releases/tag/{tag}\"/>"
        + $"<title>{tag}</title><content type=\"html\">{System.Net.WebUtility.HtmlEncode(html)}</content></entry>";

    private static string Feed(params string[] entries) => "<feed>" + string.Concat(entries) + "</feed>";

    // An entry's tag, date and notes come out as headings, bullets (with a bold lead split off) and paragraphs.
    [Fact]
    public void ParsesFeedEntries()
    {
        var releases = ReleaseNotes.ParseAtom(Feed(Entry("v1.0.18",
            "<h3>Patches</h3>\n<ul>\n<li><strong>Exact Position:</strong> Tells addons<br>\nwhere you are &amp; how high.</li>\n</ul>\n<p>Thanks, all.</p>")));
        var release = Assert.Single(releases);
        Assert.Equal("v1.0.18", release.Version);
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 1, 31, 19, TimeSpan.Zero), release.Date);
        Assert.Equal([NoteKind.Heading, NoteKind.Bullet, NoteKind.Text], release.Lines.Select(l => l.Kind));
        Assert.Equal("Exact Position:", release.Lines[1].Lead);
        Assert.Equal("Tells addons where you are & how high.", release.Lines[1].Text);
        Assert.Equal("Thanks, all.", release.Lines[2].Text);
    }

    // An update shows every release after the installed version up to the latest, newest first.
    [Fact]
    public void PicksReleasesBetweenInstalledAndLatest()
    {
        var releases = ReleaseNotes.ParseAtom(Feed(
            Entry("v1.12.0", "<p>c</p>"), Entry("v1.11.5", "<p>b</p>"), Entry("1.11.4", "<p>a</p>"), Entry("v1.11.3", "<p>old</p>")));
        Assert.Equal(["v1.12.0", "v1.11.5"], ReleaseNotes.Between(releases, "1.11.4", "v1.12.0").Select(r => r.Version));
        Assert.Equal(["v1.11.5"], ReleaseNotes.Between(releases, "1.11.4", "v1.11.5").Select(r => r.Version));
    }

    // When the installed version isn't a number, only the latest release shows; a latest release missing from the
    // feed shows nothing.
    [Fact]
    public void FallsBackToTheLatestRelease()
    {
        var releases = ReleaseNotes.ParseAtom(Feed(Entry("v2.0", "<p>new</p>"), Entry("v1.0", "<p>old</p>")));
        Assert.Equal(["v2.0"], ReleaseNotes.Between(releases, "c54297f", "v2.0").Select(r => r.Version));
        Assert.Equal(["v2.0"], ReleaseNotes.Between(releases, null, "2.0").Select(r => r.Version));
        Assert.Empty(ReleaseNotes.Between(releases, "2.0", "v3.0"));
    }

    // Versions with fewer parts compare equal to their padded form.
    [Fact]
    public void ComparesShortVersions()
    {
        Assert.Equal(ReleaseNotes.Parse("1.0"), ReleaseNotes.Parse("v1.0.0"));
        Assert.True(ReleaseNotes.Parse("1.6.0.1") > ReleaseNotes.Parse("1.6"));
        Assert.Null(ReleaseNotes.Parse("abc"));
    }

    // The hover card keeps at most its line limit and counts the lines it left out, a whole release included.
    [Fact]
    public void CutKeepsTheLineLimit()
    {
        var lines = Enumerable.Range(1, 12).Select(i => new NoteLine(NoteKind.Bullet, $"line {i}")).ToList();
        var kept = ReleaseNotes.Cut([new("v3", null, lines), new("v2", null, lines), new("v1", null, lines)], 16, out var hidden);
        Assert.Equal(["v3", "v2"], kept.Select(r => r.Version));
        Assert.Equal(16, kept.Sum(r => r.Lines.Count));
        Assert.Equal(20, hidden);
    }
}
