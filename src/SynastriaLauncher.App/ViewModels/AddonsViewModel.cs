using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SynastriaLauncher.App.Services;
using SynastriaLauncher.Core;
using SynastriaLauncher.Core.Addons;

namespace SynastriaLauncher.App.ViewModels;

public sealed partial class AddonItemViewModel(AddonSource source, AddonsViewModel owner) : ObservableObject
{
    public AddonSource Source { get; } = source;
    public string Name => Source.Name;
    public string Repo => Source.Repo;
    public string Id => Source.Id;
    public string Description => Source.Description ?? "";
    public bool HasDescription => Description.Length > 0;
    public string ByAuthor => Source.Curator is { } curator ? $"by {Source.Author}  ·  curated by {curator}" : $"by {Source.Author}";
    public string Origin => (Source.Zip is null ? $"github.com/{Source.Repo}" : $"github.com/{Source.Repo}/{Source.Zip}")
        + (Source.Curated ? "" : ", added by you");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateLabel), nameof(PrimaryLabel), nameof(HasPrimary), nameof(CanReinstall), nameof(CanRemove), nameof(CanResetSettings),
        nameof(Versions), nameof(NeedsUpdate), nameof(HasUpdate), nameof(IsGood), nameof(IsAccent), nameof(IsInfo), nameof(IsBad),
        nameof(StateHint), nameof(HasEdits), nameof(EditsHint), nameof(CanUpdateAnyway), nameof(CanHold), nameof(ShowState), nameof(IsWorking),
        nameof(CanChooseLatestCommits), nameof(UsesLatestCommits), nameof(LatestCommitsLabel), nameof(LatestCommitsHint))]
    public partial AddonCheck? Check { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateLabel), nameof(HasPrimary), nameof(CanReinstall), nameof(CanRemove), nameof(CanResetSettings), nameof(CanUpdateAnyway),
        nameof(ShowState), nameof(IsWorking))]
    public partial bool IsBusy { get; set; }

    // Up to Date and Not Installed go without saying, and an update has its Update button; only states that need a
    // look get a pill.
    public bool ShowState => IsBusy || State is not (AddonState.NotInstalled or AddonState.UpToDate) && !NeedsUpdate;
    public bool IsWorking => IsBusy || State is null;

    // Under the description: the libraries that come with it, or what an install brings along.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRequiresLine), nameof(DescriptionTip))]
    public partial string RequiresLine { get; set; } = "";

    public bool HasRequiresLine => RequiresLine.Length > 0;
    public string? DescriptionTip => HasRequiresLine ? $"{Description}\n{RequiresLine}".Trim() : HasDescription ? Description : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HideLabel))]
    public partial bool IsHidden { get; set; }

    // Held: the player keeps their own version; Update All and the update count pass it by.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HoldLabel), nameof(NeedsUpdate), nameof(StateLabel), nameof(HasPrimary), nameof(IsAccent),
        nameof(IsInfo), nameof(StateHint), nameof(CanUpdateAnyway), nameof(Versions), nameof(ShowState))]
    public partial bool IsHeld { get; set; }

    public AddonState? State => Check?.State;
    public bool HasUpdate => State == AddonState.UpdateAvailable;
    public bool NeedsUpdate => HasUpdate && !IsHeld;
    public bool HasEdits => Check is { HasLocalEdits: true };
    public bool IsGood => State == AddonState.UpToDate;
    public bool IsAccent => NeedsUpdate || State == AddonState.Unknown;
    public bool IsInfo => State == AddonState.Linked || HasUpdate && IsHeld;
    public bool IsBad => State is AddonState.RepoNotFound or AddonState.Failed;
    public string HoldLabel => IsHeld ? "Allow Updates" : "Hold Updates";
    public bool CanHold => State is AddonState.UpToDate or AddonState.UpdateAvailable or AddonState.Unknown || IsHeld;
    public bool CanUpdateAnyway => !IsBusy && HasUpdate && IsHeld;

    public static string FileList(IReadOnlyList<string> files) =>
        string.Join(", ", files.Take(5).Select(Path.GetFileName)) + (files.Count > 5 ? $" and {files.Count - 5} more" : "");

    public string ChangedLine => Check?.ChangedFiles is { Count: > 0 } files
        ? $"Changed since the launcher installed it: {FileList(files)}."
        : "";

    public string EditsHint => HasEdits
        ? $"{ChangedLine} Updates keep your changes, and ask first if the new version changes the same files."
        : "";

    public string StateLabel => IsBusy ? "Installing"
        : State switch
        {
            AddonState.UpToDate => "Up to Date",
            AddonState.UpdateAvailable when IsHeld => "Update Held",
            AddonState.UpdateAvailable => "Update Available",
            AddonState.NotInstalled => "Not Installed",
            AddonState.Unknown => "Version Unknown",
            AddonState.Linked => "Linked",
            AddonState.RepoNotFound => "Repo Not Found",
            AddonState.Failed => "Check Failed",
            _ => "Checking",
        };

    public string StateHint => State switch
    {
        AddonState.UpdateAvailable when IsHeld => "You're holding updates for this addon. Update Anyway is beside it.",
        AddonState.Unknown => "Installed some other way, so its version can't be compared. Reinstall it once to track updates.",
        AddonState.Linked => "Its folder is linked to a folder somewhere else, such as another game install, so the launcher "
            + "leaves it alone: no updates, no reinstalling or removing.",
        AddonState.Failed => Check?.Error ?? "",
        AddonState.RepoNotFound => "GitHub has no public repo by this name anymore.",
        _ => "",
    };

    public string Versions => Check is null ? ""
        : HasUpdate ? $"{Check.LocalVersion ?? "Installed"}  →  {Check.LatestLabel}"
        : State == AddonState.NotInstalled ? (Check.LatestLabel.Length > 0 ? $"Latest {Check.LatestLabel}" : "")
        : Check.LocalVersion ?? Check.LatestLabel;

    public string PrimaryLabel => State == AddonState.NotInstalled ? "Install" : "Update";
    public bool HasPrimary => !IsBusy && (State == AddonState.NotInstalled || NeedsUpdate);
    public bool CanReinstall => !IsBusy && State is AddonState.UpToDate or AddonState.Unknown;
    public bool CanRemove => !IsBusy && State is AddonState.UpToDate or AddonState.UpdateAvailable or AddonState.Unknown;
    public bool CanResetSettings => !IsBusy && State is AddonState.UpToDate or AddonState.UpdateAvailable or AddonState.Unknown
        or AddonState.Linked;
    public string HideLabel => !Source.Curated ? "Remove from List" : IsHidden ? "Show on the List" : "Hide from the List";

    [RelayCommand]
    private Task InstallAsync() => owner.InstallAsync(this);

    [RelayCommand]
    private Task RemoveAsync() => owner.RemoveAsync(this);

    [RelayCommand]
    private Task ResetSettingsAsync() => owner.ResetSettingsAsync(this);

    [RelayCommand]
    private void ToggleHidden() => owner.ToggleHidden(this);

    [RelayCommand]
    private void ToggleHeld() => owner.ToggleHeld(this);

    // Only repos with releases have a choice; the others always follow their commits.
    public bool CanChooseLatestCommits => Check is { ReleaseTag: not null } && State is not (AddonState.Linked or null);
    public bool UsesLatestCommits => Check is { LatestCommits: true };
    public string LatestCommitsLabel => UsesLatestCommits ? "Use Releases" : "Use Latest Commits";
    public string LatestCommitsHint => UsesLatestCommits
        ? "Go back to updating only when a new release is out."
        : "Update to every new commit, before it's released. Newer, but less tested.";

    [RelayCommand]
    private Task ToggleLatestCommitsAsync() => owner.ToggleLatestCommitsAsync(this);

    [RelayCommand]
    private void OpenPage() => GameProcess.OpenUrl(Source.PageUrl);

    // What an available update brings, from its releases' notes; null until they're read, or when there are none.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWhatsNew))]
    public partial NotesCardViewModel? WhatsNew { get; set; }

    public bool HasWhatsNew => WhatsNew is not null;

    [RelayCommand]
    private void OpenReleaseNotes() => GameProcess.OpenUrl($"https://github.com/{Repo}/releases");
}

public sealed partial class AddonSectionViewModel(string title, IReadOnlyList<AddonItemViewModel> items, AddonsViewModel owner)
    : ObservableObject
{
    public string Title { get; } = title;
    public IReadOnlyList<AddonItemViewModel> Items { get; } = items;
    public string Count => Items.Count.ToString();
    public bool IsExpanded => owner.IsExpanded(Title);
    public string ToggleHint => IsExpanded ? "Fold this section" : "Show this section";

    [RelayCommand]
    private void Toggle()
    {
        owner.ToggleSection(Title);
        OnPropertyChanged(nameof(IsExpanded));
        OnPropertyChanged(nameof(ToggleHint));
    }
}

public sealed partial class AddonsViewModel(MainViewModel main) : ObservableObject
{
    public ObservableCollection<AddonItemViewModel> Items { get; } = [];
    public ObservableCollection<AddonSectionViewModel> Sections { get; } = [];

    // Not installed yet: shown as cards under the list, Synastria players' addons apart from well-known WotLK ones.
    public ObservableCollection<AddonSectionViewModel> AvailableSections { get; } = [];

    private string SectionKey(string title) => $"Addons/{title}";

    public bool IsExpanded(string title) => !main.Data.CollapsedSections.Contains(SectionKey(title));

    public void ToggleSection(string title)
    {
        if (!main.Data.CollapsedSections.Remove(SectionKey(title)))
        {
            main.Data.CollapsedSections.Add(SectionKey(title));
        }
        main.Data.Save();
    }

    [ObservableProperty]
    public partial bool ShowHidden { get; set; }

    [ObservableProperty]
    public partial string Filter { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CheckLabel), nameof(CanCheck))]
    public partial bool IsChecking { get; set; }

    [ObservableProperty]
    public partial bool IsLoadingList { get; set; }

    [ObservableProperty]
    public partial bool IsAdding { get; set; }

    [ObservableProperty]
    public partial string NewRepo { get; set; } = "";

    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdates), nameof(UpdateAllLabel))]
    public partial int UpdateCount { get; set; }

    public bool HasUpdates => UpdateCount > 0;
    public string UpdateAllLabel => $"Update All ({UpdateCount})";
    public string CheckLabel => IsChecking ? "Checking..." : "Check for Updates";
    public bool HasGame => main.HasGameFolder;
    public int HiddenCount => Items.Count(i => i.IsHidden);
    public string ShowHiddenLabel => $"Show Hidden ({HiddenCount})";

    partial void OnShowHiddenChanged(bool value) => RefreshVisible();
    partial void OnFilterChanged(string value) => RefreshVisible();

    private string? AddOnsPath => main.GameFolder is null ? null : GameFolder.AddOnsPath(main.GameFolder);

    [RelayCommand]
    private void OpenAddOnsFolder()
    {
        if (AddOnsPath is { } path)
        {
            Directory.CreateDirectory(path);
            GameProcess.OpenUrl(path);
        }
    }

    private AddonItemViewModel? Find(string id) => Items.FirstOrDefault(i => LauncherData.SameRepo(i.Id, id));

    private AddonState? StateOf(string id) => Find(id)?.State;

    private bool Matches(AddonItemViewModel item)
    {
        var filter = Filter.Trim();
        return filter.Length == 0 || item.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || item.Id.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || item.Source.Author.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || item.Description.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private string RequiresLine(AddonItemViewModel item)
    {
        var missing = AddonDependencies.Missing(item.Source, StateOf);
        var libraries = (item.Source.Requires ?? []).Select(Find).Where(r => r is { Source.Library: true }).ToList();
        return item.State == AddonState.NotInstalled && missing.Count > 0
            ? "Also installs " + string.Join(" and ", missing.Select(r => Find(r)?.Name ?? r))
            : libraries.Count > 0 ? "Includes " + string.Join(" and ", libraries.Select(r => r!.Name))
            : "";
    }

    private void RefreshVisible()
    {
        var all = Items.Select(i => (i.Source, i.State)).ToList();
        var shown = Items.Where(i => (ShowHidden || !i.IsHidden) && Matches(i)
            && !AddonDependencies.IsFolded(i.Source, i.State, i.NeedsUpdate, all)).ToList();
        foreach (var item in Items)
        {
            item.RequiresLine = RequiresLine(item);
        }
        (string Title, Func<AddonItemViewModel, bool> Match)[] sections =
        [
            ("Updates Available", i => i.NeedsUpdate),
            ("Checking", i => i.State is null),
            ("Installed", i => i.State is AddonState.UpToDate or AddonState.Unknown || i.HasUpdate && i.IsHeld),
            ("Linked Folders", i => i.State == AddonState.Linked),
            ("Problems", i => i.State is AddonState.RepoNotFound or AddonState.Failed),
        ];
        Sections.Clear();
        foreach (var (title, match) in sections)
        {
            var items = shown.Where(match).OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
            if (items.Count > 0)
            {
                Sections.Add(new AddonSectionViewModel(title, items, this));
            }
        }
        var available = shown.Where(i => i.State == AddonState.NotInstalled).OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
        (string Title, Func<AddonItemViewModel, bool> Match)[] browse =
        [
            ("From Synastria Players", i => i.Source.Curated && !i.Source.Wotlk),
            ("Popular WotLK Addons", i => i.Source.Curated && i.Source.Wotlk),
            ("Added by You", i => !i.Source.Curated),
        ];
        AvailableSections.Clear();
        foreach (var (title, match) in browse)
        {
            var items = available.Where(match).ToList();
            if (items.Count > 0)
            {
                AvailableSections.Add(new AddonSectionViewModel(title, items, this));
            }
        }
        UpdateCount = Items.Count(i => !i.IsHidden && i.NeedsUpdate);
        var installed = Items.Count(i => !i.Source.Library && AddonDependencies.IsInstalled(i.State));
        Summary = IsChecking ? "Checking GitHub for Updates"
            : $"{installed} Installed   ·   {StatusText.Updates(UpdateCount)}";
        OnPropertyChanged(nameof(HiddenCount));
        OnPropertyChanged(nameof(ShowHiddenLabel));
        OnPropertyChanged(nameof(HasGame));
        main.Play.Refresh();
    }

    private IReadOnlyList<AddonSource> _curated = AddonCatalog.Embedded().Sources;

    // Each check also picks up the curated list as published now.
    [RelayCommand]
    public async Task CheckAllAsync()
    {
        var path = AddOnsPath;
        Items.Clear();
        IsChecking = true;
        IsLoadingList = true;
        Summary = "Loading the Addon List";
        _curated = (await AddonCatalog.LoadAsync(main.GitHub, Path.Combine(LauncherData.DefaultFolder, "addons.json"),
            SelfUpdate.CurrentVersion)).Sources;
        foreach (var source in main.Data.AddonSources(_curated))
        {
            Items.Add(new AddonItemViewModel(source, this)
            {
                IsHidden = main.Data.HiddenRepos.Any(h => LauncherData.SameRepo(h, source.Id)),
                IsHeld = main.Data.HeldRepos.Any(h => LauncherData.SameRepo(h, source.Id)),
            });
        }
        IsChecking = path is not null;
        IsLoadingList = false;
        RefreshVisible();
        if (path is not null)
        {
            var checking = Items.ToList();
            var checks = await AddonChecker.CheckAllAsync(main.GitHub, checking.Select(i => i.Source), path, main.Data.Installed,
                main.Data.UsesLatestCommits);
            foreach (var (item, check) in checking.Zip(checks))
            {
                item.Check = check;
            }
            IsChecking = false;
            RefreshVisible();
            await Task.WhenAll(checking.Select(LoadWhatsNewAsync));
        }
        RefreshVisible();
    }

    private async Task RecheckAsync(AddonItemViewModel item)
    {
        item.Check = await AddonChecker.CheckAsync(main.GitHub, item.Source, AddOnsPath!, main.Data.Installed.GetValueOrDefault(item.Id),
            main.Data.UsesLatestCommits(item.Id));
        RefreshVisible();
        await LoadWhatsNewAsync(item);
    }

    // Release notes only for an update to a newer release; following commits has none to show.
    private async Task LoadWhatsNewAsync(AddonItemViewModel item)
    {
        var check = item.Check;
        var notes = check is { State: AddonState.UpdateAvailable, FollowsRelease: true }
            ? ReleaseNotes.Between(await main.GitHub.GetReleaseNotesAsync(item.Repo), check.LocalVersion, check.ReleaseTag!)
            : [];
        item.WhatsNew = NotesCardViewModel.From($"What's New in {item.Name}", notes, "Release Notes in the … menu has the rest.");
    }

    private string BackupNote => main.Data.KeepAddonBackups
        ? "The current copy is kept as a .bak folder."
        : "Turn on Keep the Previous Version in Settings first if you want a copy kept.";

    // An update keeps the player's changes. A reinstall is the way back to a clean copy, so it asks first.
    public async Task InstallAsync(AddonItemViewModel item)
    {
        var go = item.HasUpdate || !item.HasEdits || await main.Dialogs.ConfirmAsync($"Replace Your Changes to {item.Name}?",
            $"{item.ChangedLine} Reinstalling replaces them.\n\n{BackupNote}", "Replace Them", "Keep Mine");
        if (go)
        {
            await ShowKeptAsync([(item.Name, await DoInstallAsync(item))]);
        }
    }

    private async Task ShowKeptAsync(IEnumerable<(string Name, IReadOnlyList<string> Files)> updated)
    {
        var kept = updated.Where(u => u.Files.Count > 0).ToList();
        if (kept.Count > 0)
        {
            await main.Dialogs.AlertAsync("Updated with Your Changes",
                string.Join("\n", kept.Select(k => $"{k.Name}: kept your {AddonItemViewModel.FileList(k.Files)}"))
                + "\n\nIf something stops working, your changes may not fit the new version: Reinstall in the … menu gives you a "
                + "clean copy. The version from before the update is kept as a .bak folder.");
        }
    }

    private Task<bool> ReplaceOverlapsAsync(AddonItemViewModel item, IReadOnlyList<string> files) =>
        main.Dialogs.ConfirmAsync($"Replace Some of Your Changes to {item.Name}?",
            $"The new version may also change files you changed: {AddonItemViewModel.FileList(files)}.\n\nUpdating replaces your "
            + "copies of these and keeps any other changes you made. The current version is kept as a .bak folder.",
            "Update", "Skip This Update");

    // Returns the changed files the install kept. Required addons that aren't installed go in first. An addon already
    // being installed (from Update All and a click, say) is left to that install.
    private async Task<IReadOnlyList<string>> DoInstallAsync(AddonItemViewModel item)
    {
        IReadOnlyList<string> kept = [];
        if (!item.IsBusy && item.Check is { } check)
        {
            item.IsBusy = true;
            OnPropertyChanged(nameof(CanCheck));
            try
            {
                foreach (var required in AddonDependencies.Missing(item.Source, StateOf).Select(Find))
                {
                    if (required is not null)
                    {
                        await DoInstallAsync(required);
                    }
                }
                var previous = item.HasUpdate ? main.Data.Installed.GetValueOrDefault(item.Id) : null;
                var installed = await AddonInstaller.InstallAsync(main.GitHub, check, AddOnsPath!, main.Data.KeepAddonBackups, previous,
                    files => ReplaceOverlapsAsync(item, files));
                if (installed is { } done)
                {
                    main.Data.RecordInstall(item.Id, done.Record with { Name = item.Name }, _curated);
                    main.Data.Save();
                    kept = done.Kept;
                }
            }
            catch (OperationCanceledException)
            {
                await main.Dialogs.AlertAsync($"Couldn't Install {item.Name}", "GitHub took too long to answer. Try again in a moment.");
            }
            catch (Exception e) when (e is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                await main.Dialogs.AlertAsync($"Couldn't Install {item.Name}", e.Message);
            }
            finally
            {
                item.IsBusy = false;
                OnPropertyChanged(nameof(CanCheck));
            }
            await RecheckAsync(item);
        }
        return kept;
    }

    // Not while an addon installs: a check rebuilds the list, which would offer the same install again.
    public bool CanCheck => !IsChecking && !Items.Any(i => i.IsBusy);

    // Held addons are passed by. Each is looked at again when its turn comes, since a click may have updated it meanwhile.
    [RelayCommand]
    private async Task UpdateAllAsync()
    {
        var updated = new List<(string Name, IReadOnlyList<string> Files)>();
        foreach (var item in Items.Where(i => !i.IsHidden && i.NeedsUpdate).ToList())
        {
            if (item.NeedsUpdate && Items.Contains(item))
            {
                updated.Add((item.Name, await DoInstallAsync(item)));
            }
        }
        await ShowKeptAsync(updated);
    }

    public void ToggleHeld(AddonItemViewModel item)
    {
        if (item.IsHeld)
        {
            main.Data.HeldRepos.RemoveAll(h => LauncherData.SameRepo(h, item.Id));
        }
        else
        {
            main.Data.HeldRepos.Add(item.Id);
        }
        item.IsHeld = !item.IsHeld;
        main.Data.Save();
        RefreshVisible();
    }

    // Switching back to releases leaves the installed copy alone until the next release is out.
    public async Task ToggleLatestCommitsAsync(AddonItemViewModel item)
    {
        if (main.Data.UsesLatestCommits(item.Id))
        {
            main.Data.LatestCommitRepos.RemoveAll(r => LauncherData.SameRepo(r, item.Id));
        }
        else
        {
            main.Data.LatestCommitRepos.Add(item.Id);
        }
        main.Data.Save();
        await RecheckAsync(item);
    }

    public async Task RemoveAsync(AddonItemViewModel item)
    {
        var folders = main.Data.Installed.GetValueOrDefault(item.Id)?.Folders ?? item.Source.Folders;
        var settings = main.GameFolder is { } game ? SavedSettings.Of(game, folders) : [];
        var question = $"Delete {string.Join(", ", folders)} from your AddOns folder?";
        var choice = settings.Count == 0
            ? await main.Dialogs.ConfirmAsync($"Remove {item.Name}", question, "Remove") ? (bool?)false : null
            : await main.Dialogs.ConfirmWithOptionAsync($"Remove {item.Name}",
                $"{question} Its saved settings stay in WTF unless you move them aside too, so a reinstall would start fresh.",
                "Also Move Its Saved Settings Aside", "Remove");
        if (choice is { } moveSettings)
        {
            var removed = false;
            try
            {
                AddonInstaller.Uninstall(AddOnsPath!, folders);
                main.Data.Installed.Remove(item.Id);
                main.Data.Save();
                removed = true;
            }
            catch (IOException e)
            {
                await main.Dialogs.AlertAsync($"Couldn't Remove {item.Name}", e.Message);
            }
            if (removed && moveSettings)
            {
                await main.RunGameWriteAsync($"move {item.Name}'s saved settings", () =>
                {
                    SavedSettings.MoveAside(main.GameFolder!, settings, DateTime.Now);
                    return Task.CompletedTask;
                });
                main.RefreshBackups();
            }
            await RecheckAsync(item);
        }
    }

    // Moves the addon's saved settings aside on every account and character, so it starts with its defaults.
    public async Task ResetSettingsAsync(AddonItemViewModel item)
    {
        var folders = main.Data.Installed.GetValueOrDefault(item.Id)?.Folders ?? item.Source.Folders;
        var settings = main.GameFolder is { } game ? SavedSettings.Of(game, folders) : [];
        if (settings.Count == 0)
        {
            await main.Dialogs.AlertAsync("Nothing to Reset", $"{item.Name} has no saved settings yet.");
        }
        else if (await main.Dialogs.ConfirmAsync($"Reset {item.Name}'s Settings",
            $"Move its saved settings ({settings.Count} file{(settings.Count == 1 ? "" : "s")}, on every account and character) "
            + "to WTF\\_RemovedAddonSettings? It starts with its defaults the next time the game loads.\n\n"
            + "Put a file back where it was to restore it.", "Reset Settings"))
        {
            await main.RunGameWriteAsync($"reset {item.Name}'s settings", () =>
            {
                SavedSettings.MoveAside(main.GameFolder!, settings, DateTime.Now);
                return Task.CompletedTask;
            });
            main.RefreshBackups();
        }
    }

    // Curated entries are hidden; ones the user added are taken off the list.
    public void ToggleHidden(AddonItemViewModel item)
    {
        if (!item.Source.Curated)
        {
            main.Data.UserAddons.RemoveAll(u => LauncherData.SameRepo(u.Id, item.Id));
            Items.Remove(item);
        }
        else if (item.IsHidden)
        {
            main.Data.HiddenRepos.RemoveAll(h => LauncherData.SameRepo(h, item.Id));
            item.IsHidden = false;
        }
        else
        {
            main.Data.HiddenRepos.Add(item.Id);
            item.IsHidden = true;
        }
        main.Data.Save();
        // The Show Hidden toggle disappears with the last hidden addon, so it mustn't stay on unseen.
        if (HiddenCount == 0)
        {
            ShowHidden = false;
        }
        RefreshVisible();
    }

    [RelayCommand]
    private void ToggleAdding() => IsAdding = !IsAdding;

    [RelayCommand]
    private async Task AddRepoAsync()
    {
        var repo = UserAddons.ParseRepo(NewRepo);
        var known = repo is not null && main.Data.AddonSources(_curated).Any(s => LauncherData.SameRepo(s.Id, repo));
        if (repo is null)
        {
            await main.Dialogs.AlertAsync("Not a GitHub Repo", "Type it as owner/repo, or paste the repo's GitHub link.");
        }
        else if (known)
        {
            await main.Dialogs.AlertAsync("Already Listed", $"{repo} is already on the list.");
        }
        else
        {
            try
            {
                var source = await UserAddons.CreateAsync(main.GitHub, repo);
                if (source is null)
                {
                    await main.Dialogs.AlertAsync("Repo Not Found", $"GitHub has no public repo called {repo}.");
                }
                else
                {
                    main.Data.UserAddons.Add(source);
                    main.Data.Save();
                    var item = new AddonItemViewModel(source, this);
                    Items.Add(item);
                    NewRepo = "";
                    IsAdding = false;
                    await RecheckAsync(item);
                }
            }
            catch (HttpRequestException e)
            {
                await main.Dialogs.AlertAsync("Couldn't Add the Repo", e.Message);
            }
        }
    }
}
