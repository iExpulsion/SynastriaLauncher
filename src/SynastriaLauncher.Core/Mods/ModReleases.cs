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

    // The repo all the mod's downloads come from, settings presets included; null unless they share one release,
    // which is the mod's version.
    public static string? Repo(ModDefinition mod)
    {
        var links = mod.Files.SelectMany(f => (f.Presets ?? []).Select(p => p.Url).Append(f.Url)).OfType<string>()
            .Select(u => ReleaseUrl().Match(u)).ToList();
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

    // The mod as another of its author's releases ships it.
    public static ModDefinition At(ModDefinition mod, string tag) =>
        Repo(mod) is { } repo ? AtRelease(mod, repo, tag) : mod;

    // Pinned hashes belong to the pinned release only.
    private static ModDefinition AtRelease(ModDefinition mod, string repo, string tag)
    {
        string? Retag(string? url) => url is null
            ? null
            : $"https://github.com/{repo}/releases/download/{Uri.EscapeDataString(tag)}/{ReleaseUrl().Match(url).Groups[3].Value}";
        return tag == mod.Version
            ? mod
            : mod with
            {
                Version = tag,
                Files = mod.Files.Select(f => f with
                {
                    Url = Retag(f.Url),
                    Sha256 = f.Url is null ? f.Sha256 : null,
                    Presets = f.Presets?.Select(p => p with { Url = Retag(p.Url) }).ToList(),
                }).ToList(),
            };
    }
}
