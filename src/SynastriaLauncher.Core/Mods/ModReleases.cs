using System.Text.RegularExpressions;
using SynastriaLauncher.Core.GitHub;

namespace SynastriaLauncher.Core.Mods;

// Mods that follow their author's latest GitHub release instead of the one mods.json pins. The pinned release still
// serves launchers from before followLatest.
public static partial class ModReleases
{
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(10);

    [GeneratedRegex("^https://github\\.com/([^/]+/[^/]+)/releases/download/([^/]+)/([^/]+)$")]
    private static partial Regex ReleaseUrl();

    // The repo all the mod's downloads come from; null unless they share one release, which is the mod's version.
    public static string? Repo(ModDefinition mod)
    {
        var links = mod.Files.Where(f => f.Url is not null).Select(f => ReleaseUrl().Match(f.Url!)).ToList();
        var repos = links.Select(l => l.Groups[1].Value).Distinct().ToList();
        return repos.Count == 1 && links.All(l => l.Success && Uri.UnescapeDataString(l.Groups[2].Value) == mod.Version)
            ? repos[0]
            : null;
    }

    // The mod at its author's latest release. When GitHub can't say, the installed release stands, so an older pinned
    // one is never offered as an update.
    public static async Task<ModDefinition> LatestAsync(GitHubKeyless github, ModDefinition mod, ModRecord? record,
        CancellationToken cancel = default)
    {
        var result = mod;
        if (mod.FollowLatest && Repo(mod) is { } repo)
        {
            string? latest;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                timeout.CancelAfter(LookupTimeout);
                latest = await github.GetLatestReleaseTagAsync(repo, timeout.Token);
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException && !cancel.IsCancellationRequested)
            {
                latest = null;
            }
            result = AtRelease(mod, repo, latest ?? record?.Version ?? mod.Version);
        }
        return result;
    }

    // Pinned hashes belong to the pinned release only.
    private static ModDefinition AtRelease(ModDefinition mod, string repo, string tag) =>
        tag == mod.Version
            ? mod
            : mod with
            {
                Version = tag,
                Files = mod.Files.Select(f => f.Url is null ? f : f with
                {
                    Url = $"https://github.com/{repo}/releases/download/{Uri.EscapeDataString(tag)}/{ReleaseUrl().Match(f.Url).Groups[3].Value}",
                    Sha256 = null,
                }).ToList(),
            };
}
