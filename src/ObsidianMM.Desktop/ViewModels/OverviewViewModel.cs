using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>One suggested next step on the Overview page and in the right panel's quick actions.</summary>
public sealed record OverviewStep(string Title, string Detail, string ActionText, IRelayCommand Command)
{
    /// <summary>What a screen reader says for the step's button: the action and the item ("Verify game: Verify Black Myth: Wukong").</summary>
    public string ActionName => ActionText + ": " + Title;
}

/// <summary>How a summary tile's value is coloured.</summary>
public enum OverviewTone
{
    Normal,
    Good,
    Warning,
}

/// <summary>One summary tile on the Overview page.</summary>
public sealed record OverviewTile(string Label, string Value, string Detail, OverviewTone Tone = OverviewTone.Normal)
{
    /// <summary>The tile's icon from the app's icon font (Original Glass kit: an icon on every summary tile).</summary>
    public string Icon => Label switch
    {
        "Installed mods" => "\uE7B8", // package
        "Updates" => "\uE895", // sync
        "Save backups" => "\uE74E", // save
        "Mod Doctor" => "\uE9D9", // diagnostic
        _ => "\uE946", // info
    };
}

/// <summary>
/// The Overview page: the active game and whether it is verified, a summary of mods, updates, save backups and
/// Mod Doctor, the launch action, and the next steps. It only reads what the other pages already know; every action
/// goes to the page that does it, so the usual previews and approvals still apply.
/// </summary>
public sealed class OverviewViewModel : ObservableObject
{
    private readonly IActiveGame _activeGame;
    private readonly MyModsViewModel _myMods;
    private readonly Action<PageKey> _navigate;
    private readonly BackupsViewModel? _backups;
    private readonly Func<string?> _profileName;
    private bool _recoveryNeedsAttention;

    public OverviewViewModel(IActiveGame activeGame, MyModsViewModel myMods, Action<PageKey> navigate,
        BackupsViewModel? backups = null, DiagnosticsViewModel? diagnostics = null, Func<string?>? profileName = null)
    {
        ArgumentNullException.ThrowIfNull(activeGame);
        ArgumentNullException.ThrowIfNull(myMods);
        ArgumentNullException.ThrowIfNull(navigate);
        _activeGame = activeGame;
        _myMods = myMods;
        _navigate = navigate;
        _backups = backups;
        Diagnostics = diagnostics;
        _profileName = profileName ?? (() => null);

        ShowVerificationCommand = new RelayCommand(() => _navigate(PageKey.MyMods));

        // Each page refreshes itself first (it subscribed earlier), then the overview reads the result.
        activeGame.ActiveGameChanged += (_, _) => Refresh();
        myMods.Verification.PropertyChanged += (_, _) => Refresh();
        myMods.Installed.InstalledRefreshed += (_, _) => Refresh();
        if (backups is not null)
        {
            backups.Snapshots.CollectionChanged += (_, _) => Refresh();
        }

        if (diagnostics is not null)
        {
            diagnostics.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(DiagnosticsViewModel.HasReport) or nameof(DiagnosticsViewModel.Summary) or nameof(DiagnosticsViewModel.IsChecking))
                {
                    Refresh();
                }
                else if (e.PropertyName == nameof(DiagnosticsViewModel.LaunchStatus))
                {
                    OnPropertyChanged(nameof(LaunchStatus));
                    OnPropertyChanged(nameof(HasLaunchStatus));
                }
            };
        }

        Refresh();
    }

    /// <summary>Launch and "back up saves first" are the Diagnostics page's own, so they behave the same here.</summary>
    public DiagnosticsViewModel? Diagnostics { get; }

    public IRelayCommand ShowVerificationCommand { get; }

    public ObservableCollection<OverviewStep> Steps { get; } = [];

    public ObservableCollection<OverviewTile> Tiles { get; } = [];

    public bool HasSteps => Steps.Count > 0;

    /// <summary>Design V2 heading for the steps: "Needs you · 3", or "Needs you" when there is nothing.</summary>
    public string NeedsYouTitle => HasSteps ? string.Create(CultureInfo.CurrentCulture, $"Needs you · {Steps.Count:N0}") : "Needs you";

    public bool HasGame => _activeGame.ActiveInstallation is not null;

    public bool CanLaunch => HasGame && Diagnostics is not null;

    /// <summary>What happened at the last launch attempt, from the Diagnostics page.</summary>
    public string LaunchStatus => Diagnostics?.LaunchStatus ?? string.Empty;

    public bool HasLaunchStatus => LaunchStatus.Length > 0;

    public string GameName => _activeGame.ActiveInstallation is { } game
        ? GameProfiles.Find(game.AdapterId)?.DisplayName ?? game.AdapterId
        : string.Empty;

    /// <summary>
    /// What the cover tile shows: the first letters of the game's first and last words ("BW" for Black Myth: Wukong).
    /// No game art ships with ObsidianMM (Original Glass kit: licensed images need permission).
    /// </summary>
    public string GameInitials => ViewModels.GameInitials.Of(GameName);

    public string GameDetails
    {
        get
        {
            if (_activeGame.ActiveInstallation is not { } game)
            {
                return string.Empty;
            }

            var parts = new List<string> { $"Added from {game.Source}" };
            if (game.BuildId is { Length: > 0 } build)
            {
                parts.Add("build " + build);
            }

            if (_profileName() is { Length: > 0 } profile)
            {
                parts.Add("profile " + profile);
            }

            return string.Join(" · ", parts);
        }
    }

    public bool NeedsVerification => HasGame && _myMods.Verification.NeedsVerification;

    public bool IsVerified => HasGame && _myMods.Verification.IsVerifiedByCheck;

    /// <summary>One plain sentence on what verification means for installs right now.</summary>
    public string VerificationText =>
        !HasGame ? string.Empty
        : NeedsVerification ? "Until it is, installs are a dry run: you see the exact plan and nothing changes."
        : IsVerified ? "Mods change the game folder only after you approve each plan."
        : _myMods.Verification.VerificationStatusText is { Length: > 0 } text ? text
        : "ObsidianMM can't check this game on this PC yet.";

    /// <summary>The short status shown in the top bar on every page.</summary>
    public string StatusText =>
        NeedsVerification ? "Not verified on this PC"
        : IsVerified ? "Verified on this PC"
        : "Game status unknown";

    /// <summary>Set by the shell when startup recovery found an interrupted change that needs a look.</summary>
    public bool RecoveryNeedsAttention
    {
        get => _recoveryNeedsAttention;
        set
        {
            if (SetProperty(ref _recoveryNeedsAttention, value))
            {
                Refresh();
            }
        }
    }

    /// <summary>Reads the current state again. Cheap: it only reads what the pages already hold.</summary>
    public void Refresh()
    {
        RebuildTiles();
        RebuildSteps();
        OnPropertyChanged(string.Empty);
    }

    private void RebuildTiles()
    {
        Tiles.Clear();
        if (!HasGame)
        {
            return;
        }

        var mods = _myMods.Installed.InstalledMods;
        var enabled = mods.Count(m => m.IsEnabled);
        Tiles.Add(new OverviewTile("Installed mods", mods.Count.ToString(CultureInfo.CurrentCulture),
            mods.Count == 0 ? "None installed yet" : string.Create(CultureInfo.CurrentCulture, $"{enabled} enabled · {mods.Count - enabled} disabled")));

        var checkedForUpdates = mods.Any(m => m.Info.Update is not null);
        var updates = mods.Count(m => m.HasUpdate);
        Tiles.Add(checkedForUpdates
            ? new OverviewTile("Updates", updates.ToString(CultureInfo.CurrentCulture),
                updates == 0 ? "Everything is up to date" : "Found on Nexus Mods", updates > 0 ? OverviewTone.Warning : OverviewTone.Good)
            : new OverviewTile("Updates", "Not checked", mods.Count == 0 ? "Nothing to check yet" : "Check from My Mods"));

        if (_backups is not null)
        {
            var latest = _backups.Snapshots.Select(s => s.Snapshot).OrderByDescending(s => s.CreatedUtc).FirstOrDefault();
            Tiles.Add(latest is null
                ? new OverviewTile("Save backups", "None", "No ObsidianMM save snapshot recorded", OverviewTone.Warning)
                : latest.IsStale(DateTimeOffset.UtcNow)
                    ? new OverviewTile("Save backups", Day(latest.CreatedUtc), "Latest snapshot is more than a week old", OverviewTone.Warning)
                    : new OverviewTile("Save backups", Day(latest.CreatedUtc), latest.Label));
        }

        if (Diagnostics is not null)
        {
            var blockers = Diagnostics.Findings.Count(f => f.IsBlocker);
            var warnings = Diagnostics.Findings.Count(f => f.IsWarning);
            Tiles.Add((Diagnostics.IsChecking, Diagnostics.HasReport, blockers, warnings) switch
            {
                (true, _, _, _) => new OverviewTile("Mod Doctor", "Checking…", "Read-only checks are in progress"),
                (_, false, _, _) => new OverviewTile("Mod Doctor", "Not run", "Checks run before every launch"),
                (_, _, > 0, _) => new OverviewTile("Mod Doctor", string.Create(CultureInfo.CurrentCulture, $"{blockers} blocking"), Diagnostics.Summary, OverviewTone.Warning),
                (_, _, _, > 0) => new OverviewTile("Mod Doctor", string.Create(CultureInfo.CurrentCulture, $"{warnings} warning(s)"), Diagnostics.Summary, OverviewTone.Warning),
                _ => new OverviewTile("Mod Doctor", "No blockers found", Diagnostics.Summary),
            });
        }
    }

    private void RebuildSteps()
    {
        Steps.Clear();

        if (RecoveryNeedsAttention)
        {
            Add("Review an interrupted change", "ObsidianMM stopped during a change last time. Diagnostics shows what was kept.",
                "Open Diagnostics", () => _navigate(PageKey.Diagnostics));
        }

        if (!HasGame)
        {
            Add("Add your game", "Scan for games or add a game folder. Scanning only reads launcher files.",
                "Open Games", () => _navigate(PageKey.Games));
            OnPropertyChanged(nameof(HasSteps));
            OnPropertyChanged(nameof(NeedsYouTitle));
            return;
        }

        if (NeedsVerification)
        {
            Add($"Verify {GameName} on this PC", "Until then every install is a dry run: you see the plan and nothing changes.",
                "Start", () => _navigate(PageKey.MyMods));
        }

        var mods = _myMods.Installed.InstalledMods;
        if (mods.Count == 0)
        {
            Add("Check a mod archive", "ObsidianMM unpacks it privately, scans it and shows what is inside. Your game is not changed.",
                "Choose archive", () =>
                {
                    _navigate(PageKey.MyMods);
                    if (_myMods.Check.CheckArchiveCommand.CanExecute(null))
                    {
                        _myMods.Check.CheckArchiveCommand.Execute(null);
                    }
                });
        }

        var updates = mods.Count(m => m.HasUpdate);
        if (updates > 0)
        {
            Add(string.Create(CultureInfo.CurrentCulture, $"Review {updates} update(s)"), "Each update shows its exact changes before anything is written.",
                "Open My Mods", () => _navigate(PageKey.MyMods));
        }

        if (_backups is not null && _backups.Snapshots.Count == 0)
        {
            Add("Back up your saves", "Take a verified snapshot before you change mods. Restoring always shows what changes first.",
                "Open Backups", () => _navigate(PageKey.Backups));
        }

        if (Diagnostics is { HasReport: false, IsChecking: false })
        {
            var doctor = Diagnostics;
            Add("Run Mod Doctor", "Read-only checks for missing files, changed files and mods without what they need.",
                "Run checks", () =>
                {
                    _navigate(PageKey.Diagnostics);
                    if (doctor.RunChecksCommand.CanExecute(null))
                    {
                        doctor.RunChecksCommand.Execute(null);
                    }
                });
        }

        OnPropertyChanged(nameof(HasSteps));
        OnPropertyChanged(nameof(NeedsYouTitle));
    }

    private void Add(string title, string detail, string action, Action run) =>
        Steps.Add(new OverviewStep(title, detail, action, new RelayCommand(run)));

    private static string Day(DateTimeOffset when)
    {
        var local = when.ToLocalTime().Date;
        var today = DateTime.Today;
        return local == today ? "Today"
            : local == today.AddDays(-1) ? "Yesterday"
            : local.ToString("d MMM", CultureInfo.CurrentCulture);
    }
}
