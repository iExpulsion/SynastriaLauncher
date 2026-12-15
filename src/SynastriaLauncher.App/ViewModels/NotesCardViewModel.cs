using SynastriaLauncher.Core;

namespace SynastriaLauncher.App.ViewModels;

// A What's New hover card: the releases an update brings, cut to what fits in a tooltip, with a line saying where the
// rest is.
public sealed class NotesCardViewModel
{
    public const int MaxLines = 16;

    public string Title { get; }
    public IReadOnlyList<NoteRelease> Releases { get; }
    public string Footer { get; }
    public bool HasFooter => Footer.Length > 0;

    private NotesCardViewModel(string title, IReadOnlyList<NoteRelease> releases, string moreHint)
    {
        Title = title;
        Releases = ReleaseNotes.Cut(releases, MaxLines, out var hidden);
        Footer = hidden == 0 ? "" : $"{hidden} more {(hidden == 1 ? "line" : "lines")}. {moreHint}";
    }

    public static NotesCardViewModel? From(string title, IReadOnlyList<NoteRelease> releases, string moreHint) =>
        releases.Count == 0 ? null : new NotesCardViewModel(title, releases, moreHint);
}
