using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Text;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Updates;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>
/// Installed mods (Phase 10): enable, disable, uninstall, reinstall, repair, bulk actions, Vanilla Mode and undo.
/// Every action first shows its exact plan; nothing changes until Apply. The list only shows mods ObsidianMM manages.
/// Also versions, pins, compatibility notes and updates (Phase 14). Checking is opt-in: only on click, or once a day if the
/// user turned automatic checks on. A newer file is downloaded into the queue, checked in My Mods, registered as a
/// disabled version, and then switched to with a preview; switching back is a rollback.
/// Part of the My Mods page since S06 (moved unchanged from <see cref="MyModsViewModel"/>).
/// </summary>
public sealed class InstalledModsViewModel : ObservableObject
{
    private readonly MyModsContext _context;
    private readonly IInstallSettingsStore? _installSettings;
    private readonly IModLifecycle? _lifecycle;
    private readonly VerificationPanelViewModel _verification;
    private LifecyclePlan? _pending;
    private long? _shownInstallationId;
    private string _pendingTitle = string.Empty;
    private string _lifecycleStatus = string.Empty;
    private bool _isVanilla;
    private string _undoText = string.Empty;
    private string _searchText = string.Empty;
    private InstalledModFilter _filter;
    private InstalledModSort _sort;
    private readonly Dictionary<long, InstalledModSort> _sortByGame = [];
    private readonly IModListViewStore? _listViews;
    private readonly Dictionary<long, InstalledModFilter> _filterByGame = [];
    private string _shownSummary = string.Empty;
    private readonly IModUpdates? _updates;
    private readonly ICompatibilityChecker? _compatibility;
    private CompatibilityReport? _report;
    private CompatibilityReport? _fullReport;
    private string _compatibilitySummary = string.Empty;
    private readonly IUrlOpener? _browser;
    private readonly Dictionary<long, UpdateCheckResult> _updateResults = [];
    private InstalledModRow? _detailsRow;
    private InstalledModRow? _focusedRow;
    private string _detailsFilesSummary = string.Empty;
    private string _updateStatus = string.Empty;

    internal InstalledModsViewModel(
        MyModsContext context,
        IModLifecycle? lifecycle,
        IModUpdates? updates,
        IUrlOpener? browser,
        VerificationPanelViewModel verification,
        IModListViewStore? listViews = null,
        ICompatibilityChecker? compatibility = null,
        IInstallSettingsStore? installSettings = null)
    {
        _compatibility = compatibility;
        _installSettings = installSettings;
        _listViews = listViews;
        _context = context;
        _lifecycle = lifecycle;
        _updates = updates;
        _browser = browser;
        _verification = verification;
        _context.BusyChanged += (_, _) => RaiseLifecycleCommands();
        InitializeUpdates();

        bool Ready() => _lifecycle is not null && _context.ActiveGame.ActiveInstallation is not null && !_context.IsBusy && _pending is null;
        bool AnySelected() => Ready() && ShownMods.Any(m => m.IsSelected); // only rows the user can see

        EnableSelectedCommand = new AsyncRelayCommand(() => PlanSelectedAsync(LifecycleAction.Enable), AnySelected);
        DisableSelectedCommand = new AsyncRelayCommand(() => PlanSelectedAsync(LifecycleAction.Disable), AnySelected);
        UninstallSelectedCommand = new AsyncRelayCommand(() => PlanSelectedAsync(LifecycleAction.Uninstall), AnySelected);
        CheckFilesCommand = new RelayCommand(CheckFiles, Ready);
        RepairAllCommand = new AsyncRelayCommand(
            () => PlanAsync(g => _lifecycle!.PlanAsync(g, LifecycleAction.Repair, InstalledMods.Select(m => m.Mod.ModVersionId).ToList(), CancellationToken.None)),
            Ready);
        VanillaCommand = new AsyncRelayCommand(() => PlanAsync(g => _lifecycle!.PlanVanillaAsync(g, !IsVanilla, CancellationToken.None)), Ready);
        UndoCommand = new AsyncRelayCommand(() => PlanAsync(g => _lifecycle!.PlanUndoAsync(g, CancellationToken.None)), () => Ready() && CanUndo);
        ApplyPendingCommand = new AsyncRelayCommand(ApplyPendingAsync, () => CanApplyPending);
        CancelPendingCommand = new RelayCommand(CancelPending, () => _pending is not null && !_context.IsBusy);
        CloseDetailsCommand = new RelayCommand(() => LoadDetails(null));
        ClearSelectionCommand = new RelayCommand(() => AllShownSelected = false);
        ToggleSelectionCommand = new RelayCommand<InstalledModRow>(row => row!.IsSelected = !row.IsSelected, row => row is not null);
        OpenDetailsCommand = new RelayCommand<InstalledModRow>(row => ShowDetails(row!), row => row is not null);
        CheckCompatibilityCommand = new AsyncRelayCommand(CheckCompatibilityAsync, CanCheckCompatibility);
        UninstallRowCommand = new AsyncRelayCommand<InstalledModRow>(
            row => row!.UninstallCommand.ExecuteAsync(null), row => row is not null && Ready());

        _shownInstallationId = _context.ActiveGame.ActiveInstallation?.Id;
        LoadView();
        RefreshInstalled();
    }

    public ObservableCollection<InstalledModRow> InstalledMods { get; } = [];

    // ---- S09: search across installed mods. WPF builds every row it shows, so the list shows at most MaxShown rows. ----

    /// <summary>At most this many rows are shown at once; the search finds the others.</summary>
    public const int MaxShown = 200;

    /// <summary>The search box appears once a game has this many installed mods.</summary>
    public const int SearchFrom = 1;

    /// <summary>The rows the list shows: those matching <see cref="SearchText"/>, at most <see cref="MaxShown"/>.</summary>
    public ObservableCollection<InstalledModRow> ShownMods { get; } = [];

    // ---- U04 (Obsidian Glass V2): the focused row for the keyboard, and the selection for the bulk bar. ----

    /// <summary>The row the keyboard acts on (the list's current item). Selection for bulk actions is separate.</summary>
    public InstalledModRow? FocusedRow
    {
        get => _focusedRow;
        set => SetProperty(ref _focusedRow, value);
    }

    /// <summary>Selected rows among those shown; hidden rows never count and are never acted on.</summary>
    public int SelectedCount => ShownMods.Count(m => m.IsSelected);

    public bool HasSelection => SelectedCount > 0;

    public string SelectionText => string.Create(CultureInfo.CurrentCulture, $"{SelectedCount} selected");

    /// <summary>The headers' select-all box: true when every shown row is selected, false when none, null for some.</summary>
    public bool? AllShownSelected
    {
        get
        {
            var selected = SelectedCount;
            return selected == 0 ? false : selected == ShownMods.Count ? true : null;
        }

        set
        {
            var select = value == true;
            foreach (var row in ShownMods)
            {
                row.IsSelected = select;
            }

            RaiseSelection();
        }
    }

    public IRelayCommand ClearSelectionCommand { get; private set; } = null!;

    /// <summary>Space: selects or unselects the focused row.</summary>
    public IRelayCommand<InstalledModRow> ToggleSelectionCommand { get; private set; } = null!;

    /// <summary>Enter: opens the focused row's details.</summary>
    public IRelayCommand<InstalledModRow> OpenDetailsCommand { get; private set; } = null!;

    /// <summary>Delete: prepares the focused row's uninstall plan, like its Uninstall button. Nothing changes until Apply.</summary>
    public IAsyncRelayCommand<InstalledModRow> UninstallRowCommand { get; private set; } = null!;

    // ---- Details pane: one mod's facts and the files it put in the game folder. Read only. ----

    /// <summary>At most this many file lines are shown; the rest are counted.</summary>
    public const int MaxDetailFiles = 200;

    /// <summary>The mod whose details are shown, or null.</summary>
    public InstalledModRow? DetailsRow
    {
        get => _detailsRow;
        private set
        {
            if (SetProperty(ref _detailsRow, value))
            {
                OnPropertyChanged(nameof(HasDetails));
            }
        }
    }

    public bool HasDetails => _detailsRow is not null;

    // ---- Compatibility check: each mod against the game build, what it needs, its files, framework versions; and this PC. ----

    /// <summary>Checks again, including every enabled mod's files (the automatic check on each refresh skips the files).</summary>
    public IAsyncRelayCommand CheckCompatibilityCommand { get; private set; } = null!;

    /// <summary>"Checked at 17:10: 1 blocked, 2 OK." after Check compatibility; empty before.</summary>
    public string CompatibilitySummary
    {
        get => _compatibilitySummary;
        private set
        {
            if (SetProperty(ref _compatibilitySummary, value))
            {
                OnPropertyChanged(nameof(HasCompatibilitySummary));
            }
        }
    }

    public bool HasCompatibilitySummary => _compatibilitySummary.Length > 0;

    /// <summary>This PC: Windows, the verification check, the framework folder check and free space.</summary>
    public ObservableCollection<CompatibilityLine> SystemChecks { get; } = [];

    public bool HasSystemChecks => SystemChecks.Count > 0;

    /// <summary>Every compatibility check of the mod in the details pane.</summary>
    public ObservableCollection<CompatibilityLine> DetailsCompatibility { get; } = [];

    public bool HasDetailsCompatibility => DetailsCompatibility.Count > 0;

    private bool CanCheckCompatibility() => _compatibility is not null && _context.ActiveGame.ActiveInstallation is not null && !_context.IsBusy;

    private async Task CheckCompatibilityAsync()
    {
        _verification.RefreshVerification();
        var game = CurrentGame();
        var installation = _context.ActiveGame.ActiveInstallation;
        if (_compatibility is null || game is null || installation is null)
        {
            return;
        }

        var verification = _verification.Status;
        try
        {
            var report = await Task.Run(() => _compatibility.Check(game, installation, verification, includeFiles: true)).ConfigureAwait(true);
            if (_context.ActiveGame.ActiveInstallation != installation)
            {
                return;
            }

            CompatibilitySummary = "Checked at " + report.CheckedUtc.ToLocalTime().ToString("t", CultureInfo.CurrentCulture) + ": " + report.SummaryText;
            _fullReport = report;
            RefreshInstalled();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            CompatibilitySummary = "The compatibility check could not finish: " + ex.Message;
        }
    }

    // The quick check runs on every refresh and never hashes files; a full check from the button is used once, then replaced.
    private void RunCompatibilityCheck(LifecycleGame game)
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        _report = _fullReport;
        _fullReport = null;
        if (_report is null && _compatibility is not null && installation is not null)
        {
            try
            {
                _report = _compatibility.Check(game, installation, _verification.Status, includeFiles: false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                _report = null;
                _context.Log.Warn("mods", "The compatibility check failed: " + ex.Message);
            }
        }

        SystemChecks.Clear();
        foreach (var check in _report?.System ?? [])
        {
            SystemChecks.Add(new CompatibilityLine(check));
        }

        OnPropertyChanged(nameof(HasSystemChecks));
    }

    /// <summary>For the Safety confirmation: what the compatibility check says about the mods a plan enables.</summary>
    private string? PendingCompatibility(LifecyclePlan plan)
    {
        var enabling = plan.Changes.Where(c => c.CanApply && c.Action == LifecycleAction.Enable).ToList();
        if (_report is null || enabling.Count == 0)
        {
            return null;
        }

        var notes = enabling.Select(c => _report.For(c.Mod.ModVersionId)).OfType<ModCompatibility>().Where(m => m.Level != CompatibilityLevel.Ok).ToList();
        return notes.Count == 0
            ? "Every mod in this change passed the compatibility check."
            : string.Join(" ", notes.Select(m => m.Name + ": " + m.Summary));
    }

    public ObservableCollection<string> DetailsFiles { get; } = [];

    public string DetailsFilesSummary
    {
        get => _detailsFilesSummary;
        private set => SetProperty(ref _detailsFilesSummary, value);
    }

    public IRelayCommand CloseDetailsCommand { get; private set; } = null!;

    internal void ShowDetails(InstalledModRow row) => LoadDetails(row);

    private void LoadDetails(InstalledModRow? row)
    {
        DetailsFiles.Clear();
        DetailsCompatibility.Clear();
        foreach (var check in row?.Info.Compatibility?.Checks ?? [])
        {
            DetailsCompatibility.Add(new CompatibilityLine(check));
        }

        OnPropertyChanged(nameof(HasDetailsCompatibility));
        DetailsRow = row;
        if (row is null)
        {
            DetailsFilesSummary = string.Empty;
            return;
        }

        var files = _lifecycle?.ListFiles(row.Mod.ModVersionId) ?? [];
        foreach (var file in files.OrderBy(f => f.TargetRelativePath, StringComparer.OrdinalIgnoreCase).Take(MaxDetailFiles))
        {
            DetailsFiles.Add(file.TargetRelativePath + " · " + ByteSize.Format(file.SizeBytes));
        }

        if (files.Count > MaxDetailFiles)
        {
            DetailsFiles.Add(string.Create(CultureInfo.CurrentCulture, $"…and {files.Count - MaxDetailFiles} more"));
        }

        DetailsFilesSummary = files.Count == 0
            ? "No files are recorded for this mod in the game folder."
            : string.Create(CultureInfo.CurrentCulture,
                $"{files.Count} file(s) in the game folder, {ByteSize.Format(files.Sum(f => f.SizeBytes))} in all.");
    }

    /// <summary>Words to find in a mod's name, version or archive file name. Kept when the list is reloaded.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                ApplySearch();
            }
        }
    }

    public bool CanSearch => InstalledMods.Count >= SearchFrom;

    /// <summary>
    /// Which mods the list shows, together with the search. Each game keeps its own while ObsidianMM runs; it is not
    /// saved between runs.
    /// </summary>
    public InstalledModFilter Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value))
            {
                RememberView();
                ApplySearch();
            }
        }
    }

    /// <summary>The chips: All, Enabled and Disabled always; Updates and Pinned when a mod has one, or when chosen.</summary>
    public ObservableCollection<InstalledModFilterOption> FilterOptions { get; } = [];

    /// <summary>Filters appear once a game has two or more installed mods.</summary>
    public bool CanFilter => InstalledMods.Count >= 2;

    /// <summary>
    /// The order the list is shown in, for every game while ObsidianMM runs. Display only: the load order the game uses
    /// (and that enable, disable and profiles keep) never changes.
    /// </summary>
    public InstalledModSort Sort
    {
        get => _sort;
        set
        {
            if (SetProperty(ref _sort, value))
            {
                OnPropertyChanged(nameof(HasSortNote));
                RememberView();
                ApplySearch();
            }
        }
    }

    /// <summary>Load order, Name and Enabled first always; Updates first when a mod has one, or while chosen.</summary>
    public ObservableCollection<InstalledModSortOption> SortOptions { get; } = [];

    /// <summary>Shown under the chips while another order than the load order is chosen.</summary>
    public bool HasSortNote => _sort != InstalledModSort.LoadOrder;

    /// <summary>What the shown list holds, when it is not simply every installed mod.</summary>
    public string ShownSummary
    {
        get => _shownSummary;
        private set
        {
            if (SetProperty(ref _shownSummary, value))
            {
                OnPropertyChanged(nameof(HasShownSummary));
            }
        }
    }

    public bool HasShownSummary => ShownSummary.Length > 0;

    /// <summary>
    /// Design V2 status strip: where this game's mods stand, in one line ("3 mods · 2 on · 1 off · 1 needs review").
    /// Counts every installed mod, whatever the search or filter shows.
    /// </summary>
    public string StatusStripText
    {
        get
        {
            var total = InstalledMods.Count;
            if (total == 0)
            {
                return string.Empty;
            }

            var on = InstalledMods.Count(r => r.IsEnabled);
            var text = string.Create(CultureInfo.CurrentCulture, $"{total:N0} {(total == 1 ? "mod" : "mods")} · {on:N0} on · {total - on:N0} off");
            var review = InstalledMods.Count(r => r.NeedsReview);
            if (review > 0)
            {
                text += string.Create(CultureInfo.CurrentCulture, $" · {review:N0} {(review == 1 ? "needs" : "need")} review");
            }

            return text;
        }
    }

    public bool HasStatusStrip => InstalledMods.Count > 0;

    public ObservableCollection<string> PendingLines { get; } = [];

    public ObservableCollection<string> PendingBlockers { get; } = [];

    public ObservableCollection<string> ResultLines { get; } = [];

    public ObservableCollection<string> IntegrityLines { get; } = [];

    public IAsyncRelayCommand EnableSelectedCommand { get; private set; } = null!;

    public IAsyncRelayCommand DisableSelectedCommand { get; private set; } = null!;

    public IAsyncRelayCommand UninstallSelectedCommand { get; private set; } = null!;

    public IRelayCommand CheckFilesCommand { get; private set; } = null!;

    public IAsyncRelayCommand RepairAllCommand { get; private set; } = null!;

    public IAsyncRelayCommand VanillaCommand { get; private set; } = null!;

    public IAsyncRelayCommand UndoCommand { get; private set; } = null!;

    public IAsyncRelayCommand ApplyPendingCommand { get; private set; } = null!;

    public IRelayCommand CancelPendingCommand { get; private set; } = null!;

    public bool LifecycleAvailable => _lifecycle is not null && _context.ActiveGame.ActiveInstallation is not null;

    public bool HasInstalledMods => InstalledMods.Count > 0;

    public bool HasPending => _pending is not null;

    /// <summary>U05: what the pending plan changes, what was checked and what is backed up first.</summary>
    public SafetyConfirmation? PendingConfirmation => _pending is null
        ? null
        : SafetyConfirmation.ForLifecycle(_pending) with { Compatibility = PendingCompatibility(_pending) };

    public bool CanApplyPending => _pending?.CanApply == true && !_context.IsBusy;

    public bool HasPendingBlockers => PendingBlockers.Count > 0;

    public bool HasResults => ResultLines.Count > 0;

    public bool HasIntegrityLines => IntegrityLines.Count > 0;

    public string PendingTitle
    {
        get => _pendingTitle;
        private set => SetProperty(ref _pendingTitle, value);
    }

    public string LifecycleStatus
    {
        get => _lifecycleStatus;
        private set
        {
            if (SetProperty(ref _lifecycleStatus, value))
            {
                OnPropertyChanged(nameof(HasLifecycleStatus));
            }
        }
    }

    public bool HasLifecycleStatus => LifecycleStatus.Length > 0;

    public bool IsVanilla
    {
        get => _isVanilla;
        private set
        {
            if (SetProperty(ref _isVanilla, value))
            {
                OnPropertyChanged(nameof(VanillaButtonText));
            }
        }
    }

    public string VanillaButtonText => IsVanilla ? "Leave Vanilla Mode" : "Vanilla Mode";

    public string UndoText
    {
        get => _undoText;
        private set
        {
            if (SetProperty(ref _undoText, value))
            {
                OnPropertyChanged(nameof(CanUndo));
            }
        }
    }

    public bool CanUndo => UndoText.Length > 0;

    /// <summary>
    /// True when the game in use is another one than the list shows (S06: the page then drops everything that belonged to the
    /// old game). Records the new game as shown.
    /// </summary>
    internal bool TakeGameChange()
    {
        var id = _context.ActiveGame.ActiveInstallation?.Id;
        if (id == _shownInstallationId)
        {
            return false;
        }

        _shownInstallationId = id;
        return true;
    }

    /// <summary>Drops the pending plan and the results that belonged to the previous game.</summary>
    internal void ClearPerGameState()
    {
        CancelPending();
        SearchText = string.Empty;
        LoadView();
        ResultLines.Clear();
        IntegrityLines.Clear();
        LifecycleStatus = string.Empty;
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasIntegrityLines));
    }

    private LifecycleGame? CurrentGame()
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        return installation is null
            ? null
            : new LifecycleGame(installation.Id, installation.RootPath, _verification.ResolveProfile(installation))
            {
                FrameworksAllowed = _verification.Status?.AllowsFrameworks == true,

                // BUG-031: read now, so a change on the Settings page applies to the next mod change.
                Security = _installSettings?.Load().Security ?? SecurityProfile.Balanced,
            };
    }

    /// <summary>Raised after the installed list was reloaded (for the Frameworks page).</summary>
    public event EventHandler? InstalledRefreshed;

    /// <summary>The active installation's verification status, or null before it is known.</summary>
    internal VerificationStatus? CurrentVerification => _verification.Status;

    /// <summary>The active game as the lifecycle sees it (with the verified profile), or null without a game.</summary>
    internal LifecycleGame? CurrentLifecycleGame => CurrentGame();

    /// <summary>Reloads the installed list, Vanilla Mode state and the undo label for the active game.</summary>
    public void RefreshInstalled()
    {
        InstalledMods.Clear();
        var game = CurrentGame();
        if (_lifecycle is not null && game is not null)
        {
            var installedList = _lifecycle.ListInstalled(game);
            RunCompatibilityCheck(game);
            var infos = BuildRowInfos(game.InstallationId, installedList);
            foreach (var mod in installedList)
            {
                var row = new InstalledModRow(mod, PlanOneAsync, infos.GetValueOrDefault(mod.ModVersionId), this);
                row.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(InstalledModRow.IsSelected))
                    {
                        RaiseLifecycleCommands();
                    }
                };
                InstalledMods.Add(row);
            }

            IsVanilla = _lifecycle.IsVanilla(game);
            UndoText = _lifecycle.LastUndoable(game) is { } last ? "Undo " + Describe(last.Kind) : string.Empty;
        }
        else
        {
            IsVanilla = false;
            UndoText = string.Empty;
        }

        OnPropertyChanged(nameof(HasInstalledMods));
        OnPropertyChanged(nameof(LifecycleAvailable));

        // Details stay on the same mod version after a reload, and close when it is gone (another game, uninstalled).
        if (_detailsRow is { } shown)
        {
            LoadDetails(InstalledMods.FirstOrDefault(m => m.Mod.ModVersionId == shown.Mod.ModVersionId));
        }

        ApplySearch();
        InstalledRefreshed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Fills <see cref="ShownMods"/> from the full list and says what is left out.</summary>
    private void ApplySearch()
    {
        var query = CanSearch ? SearchText.Trim() : string.Empty; // without a search box, nothing is hidden
        var filter = CanFilter ? _filter : InstalledModFilter.All; // nor without the chips
        var matches = _sort.Apply(InstalledMods.Where(r => filter.Keeps(r) && (query.Length == 0 || InstalledModSearch.Matches(r.Mod, query)))).ToList();
        ShownMods.Clear();
        foreach (var row in matches.Take(MaxShown))
        {
            ShownMods.Add(row);
        }

        var total = InstalledMods.Count;
        UpdateFilterOptions();
        OnPropertyChanged(nameof(StatusStripText));
        OnPropertyChanged(nameof(HasStatusStrip));
        UpdateSortOptions();
        if (ClearSelectionCommand is not null)
        {
            RaiseSelection();
        }
        ShownSummary = filter != InstalledModFilter.All
            ? matches.Count == 0
                ? query.Length == 0 ? filter.NoneText() : $"No mod in {filter.Label()} matches \"{query}\"."
                : matches.Count > MaxShown
                    ? string.Create(CultureInfo.CurrentCulture, $"Showing the first {MaxShown:N0} of {matches.Count:N0} mods {filter.Describe()}. Search to find the others.")
                    : string.Create(CultureInfo.CurrentCulture, $"Showing {matches.Count:N0} of {total:N0} installed mods: {filter.Describe()}.")
            : query.Length == 0
            ? total > MaxShown
                ? string.Create(CultureInfo.CurrentCulture, $"Showing the first {MaxShown:N0} of {total:N0} installed mods. Search to find the others.")
                : string.Empty
            : matches.Count == 0
                ? "No installed mod matches \"" + query + "\"."
                : matches.Count > MaxShown
                    ? string.Create(CultureInfo.CurrentCulture, $"Showing the first {MaxShown:N0} of {matches.Count:N0} matching mods. Refine the search to see the others.")
                    : string.Create(CultureInfo.CurrentCulture, $"Showing {matches.Count:N0} of {total:N0} installed mods.");
        OnPropertyChanged(nameof(CanSearch));
        OnPropertyChanged(nameof(CanFilter));
        RaiseLifecycleCommands();
    }

    /// <summary>
    /// Restores the shown game's filter and sort: from this run if it was shown before, else from the saved view, else
    /// All and Load order. A saved value that isn't one of today's names is ignored.
    /// </summary>
    private void LoadView()
    {
        _filter = InstalledModFilter.All;
        _sort = InstalledModSort.LoadOrder;
        if (_shownInstallationId is { } id)
        {
            if (_filterByGame.TryGetValue(id, out var filter))
            {
                _filter = filter;
                _sort = _sortByGame.GetValueOrDefault(id);
            }
            else if (_listViews?.Load(id) is { } saved)
            {
                _filter = Parse(saved.Filter, InstalledModFilter.All);
                _sort = Parse(saved.Sort, InstalledModSort.LoadOrder);
            }
        }

        OnPropertyChanged(nameof(Filter));
        OnPropertyChanged(nameof(Sort));
        OnPropertyChanged(nameof(HasSortNote));

        static T Parse<T>(string name, T fallback)
            where T : struct, Enum =>
            name.Length > 0 && char.IsLetter(name[0]) && Enum.TryParse<T>(name, ignoreCase: false, out var value) && Enum.IsDefined(value)
                ? value
                : fallback;
    }

    /// <summary>Keeps the shown game's filter and sort for this run and saves them for the next.</summary>
    private void RememberView()
    {
        if (_shownInstallationId is not { } id)
        {
            return;
        }

        _filterByGame[id] = _filter;
        _sortByGame[id] = _sort;
        _listViews?.Save(id, new ModListView(_filter.ToString(), _sort.ToString()));
    }

    /// <summary>Keeps the sort chips in step: Updates first appears only when a mod has an update, or while chosen.</summary>
    private void UpdateSortOptions()
    {
        var wanted = Enum.GetValues<InstalledModSort>()
            .Where(s => s != InstalledModSort.UpdatesFirst || s == _sort || InstalledMods.Any(r => r.HasUpdate))
            .ToList();
        if (!SortOptions.Select(o => o.Sort).SequenceEqual(wanted))
        {
            SortOptions.Clear();
            foreach (var s in wanted)
            {
                SortOptions.Add(new InstalledModSortOption(s, s.Label(), new RelayCommand(() => Sort = s)));
            }
        }

        foreach (var option in SortOptions)
        {
            option.IsSelected = option.Sort == _sort;
        }
    }

    /// <summary>Keeps the chips in step with the list: which appear, their counts and which is chosen.</summary>
    private void UpdateFilterOptions()
    {
        var wanted = Enum.GetValues<InstalledModFilter>()
            .Where(f => f is InstalledModFilter.All or InstalledModFilter.Enabled or InstalledModFilter.Disabled
                || f == _filter || InstalledMods.Any(r => f.Keeps(r)))
            .ToList();
        if (!FilterOptions.Select(o => o.Filter).SequenceEqual(wanted))
        {
            FilterOptions.Clear();
            foreach (var f in wanted)
            {
                FilterOptions.Add(new InstalledModFilterOption(f, f.Label(), new RelayCommand(() => Filter = f)));
            }
        }

        foreach (var option in FilterOptions)
        {
            option.Count = InstalledMods.Count(r => option.Filter.Keeps(r));
            option.IsSelected = option.Filter == _filter;
        }
    }

    private static string Describe(HistoryKind kind) => kind switch
    {
        HistoryKind.Install => "install",
        HistoryKind.Enable => "enable",
        HistoryKind.Disable => "disable",
        HistoryKind.Uninstall => "uninstall",
        HistoryKind.VanillaOn => "Vanilla Mode",
        HistoryKind.Switch => "version switch",
        HistoryKind.Profile => "profile switch",
        _ => "leaving Vanilla Mode",
    };

    private Task PlanOneAsync(LifecycleAction action, long versionId) =>
        PlanAsync(g => _lifecycle!.PlanAsync(g, action, [versionId], CancellationToken.None));

    private Task PlanSelectedAsync(LifecycleAction action) =>
        PlanAsync(g => _lifecycle!.PlanAsync(g, action, ShownMods.Where(m => m.IsSelected).Select(m => m.Mod.ModVersionId).ToList(), CancellationToken.None));

    /// <summary>Builds a plan and shows it. Nothing in the game folder changes until <see cref="ApplyPendingCommand"/>.</summary>
    public async Task PlanAsync(Func<LifecycleGame, Task<LifecyclePlan>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var game = CurrentGame();
        if (_context.IsBusy || _lifecycle is null || game is null)
        {
            return;
        }

        CancelPending();
        ResultLines.Clear();
        OnPropertyChanged(nameof(HasResults));
        _context.IsBusy = true;
        RaiseLifecycleCommands();
        try
        {
            ShowPending(await Task.Run(() => build(game)).ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or DeploymentRefusedException)
        {
            LifecycleStatus = ex.Message;
        }
        finally
        {
            _context.IsBusy = false;
            RaiseLifecycleCommands();
        }
    }

    private void ShowPending(LifecyclePlan plan)
    {
        _pending = plan;
        PendingTitle = plan.Title;
        PendingLines.Clear();
        PendingBlockers.Clear();
        foreach (var blocker in plan.Blockers)
        {
            PendingBlockers.Add(blocker);
        }

        foreach (var change in plan.Changes)
        {
            PendingLines.Add(change.Mod.Name + (change.Skip is { } skip ? " — skipped: " + skip : change.Refusal is { } refusal ? " — cannot: " + refusal : string.Empty));
            foreach (var step in change.Plan?.Steps ?? [])
            {
                PendingLines.Add("    " + (step.Action switch
                {
                    StepAction.Add => "Add  ",
                    StepAction.AddOwner => "Share  ",
                    StepAction.Remove => "Remove  ",
                    StepAction.RemoveOwner => "Keep (still used by another mod)  ",
                    _ => "Restore  ",
                }) + step.RelativePath);
            }

            if (change.Action == LifecycleAction.Uninstall && change.CanApply)
            {
                PendingLines.Add("    Remove registration");
            }

            foreach (var note in change.Notes)
            {
                PendingLines.Add("    " + note);
            }
        }

        foreach (var restore in plan.Restores)
        {
            PendingLines.Add(restore.ModName + (restore.WasEnabled ? " — register again and deploy from the library" : " — register again (disabled)"));
            if (restore.WasEnabled)
            {
                // Exactly these files are put back: each is matched by content in the library copy, or nothing is deployed.
                foreach (var file in restore.Files)
                {
                    PendingLines.Add("    Add  " + file.TargetRelativePath);
                }
            }
        }

        if (plan.VanillaAfter == true && plan.Changes.Count == 0)
        {
            PendingLines.Add("No mods are enabled. Vanilla Mode will just be switched on.");
        }

        LifecycleStatus = plan.CanApply ? "Review the plan, then apply it." : "This cannot be applied.";
        RaiseLifecycleCommands();
    }

    private async Task ApplyPendingAsync()
    {
        var plan = _pending;
        if (_context.IsBusy || _lifecycle is null || plan is null || !plan.CanApply)
        {
            return;
        }

        _context.IsBusy = true;
        RaiseLifecycleCommands();
        try
        {
            var result = await Task.Run(() => _lifecycle.ApplyAsync(plan, CancellationToken.None)).ConfigureAwait(true);
            _pending = null;
            ClearPending();
            ResultLines.Clear();
            foreach (var outcome in result.Outcomes)
            {
                var label = outcome.Succeeded ? "Done: " : outcome.NotAttempted ? "Not changed: " : "Failed: ";
                ResultLines.Add(label + outcome.ModName + " — " + outcome.Message);
            }

            // S06: a partial run says exactly what changed and what Undo will do ("3 of 5 changed; … Undo restores all 3.").
            LifecycleStatus = result.AllSucceeded
                ? plan.Title + ": done."
                : plan.Title + (result.Stopped ? ", stopped early: " : ", finished with problems: ") + result.Summary;
            _context.Log.Log(result.AllSucceeded ? LogLevel.Info : LogLevel.Warning, "lifecycle",
                LifecycleStatus + " " + string.Join("; ", result.Outcomes.Select(o => (o.Succeeded ? "ok " : "FAILED ") + o.ModName + ": " + o.Message)));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or DeploymentRefusedException)
        {
            _context.Log.Error("lifecycle", plan.Title + " was refused.", ex);
            LifecycleStatus = ex.Message;
            CancelPending();
        }
        finally
        {
            _context.IsBusy = false;
            OnPropertyChanged(nameof(HasResults));
            RefreshInstalled();
        }
    }

    private void CancelPending()
    {
        if (_pending is not null)
        {
            _lifecycle?.Discard(_pending);
            _pending = null;
            LifecycleStatus = string.Empty;
        }

        ClearPending();
    }

    private void ClearPending()
    {
        PendingLines.Clear();
        PendingBlockers.Clear();
        PendingTitle = string.Empty;
        RaiseLifecycleCommands();
    }

    private void CheckFiles()
    {
        var game = CurrentGame();
        if (_lifecycle is null || game is null)
        {
            return;
        }

        IntegrityLines.Clear();
        var checks = _lifecycle.CheckIntegrity(game);
        var bad = checks.Where(c => c.Health != FileHealth.Ok).ToList();
        foreach (var check in bad)
        {
            IntegrityLines.Add(string.Create(CultureInfo.CurrentCulture,
                $"{check.ModName}: {check.File.TargetRelativePath} is {(check.Health == FileHealth.Missing ? "missing" : "changed outside ObsidianMM")}"));
        }

        LifecycleStatus = bad.Count == 0
            ? string.Create(CultureInfo.CurrentCulture, $"Checked {checks.Count} file(s): all are exactly as installed.")
            : string.Create(CultureInfo.CurrentCulture, $"Checked {checks.Count} file(s): {bad.Count} need attention. Use Repair to review a fix.");
        OnPropertyChanged(nameof(HasIntegrityLines));
    }

    private void RaiseSelection()
    {
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionText));
        OnPropertyChanged(nameof(AllShownSelected));
    }

    private void RaiseLifecycleCommands()
    {
        if (EnableSelectedCommand is null)
        {
            return; // Still constructing.
        }

        OnPropertyChanged(nameof(HasPending));
        OnPropertyChanged(nameof(PendingConfirmation));
        OnPropertyChanged(nameof(CanApplyPending));
        OnPropertyChanged(nameof(HasPendingBlockers));
        RaiseSelection();
        UninstallRowCommand.NotifyCanExecuteChanged();
        CheckCompatibilityCommand.NotifyCanExecuteChanged();
        EnableSelectedCommand.NotifyCanExecuteChanged();
        DisableSelectedCommand.NotifyCanExecuteChanged();
        UninstallSelectedCommand.NotifyCanExecuteChanged();
        CheckFilesCommand.NotifyCanExecuteChanged();
        RepairAllCommand.NotifyCanExecuteChanged();
        VanillaCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        ApplyPendingCommand.NotifyCanExecuteChanged();
        CancelPendingCommand.NotifyCanExecuteChanged();
        CheckUpdatesCommand?.NotifyCanExecuteChanged();
    }

    // ---- Versions, pins, compatibility notes and updates (Phase 14) ----

    public IAsyncRelayCommand CheckUpdatesCommand { get; private set; } = null!;

    public bool UpdatesAvailable => _updates is not null;

    public bool AutomaticUpdateChecks
    {
        get => _updates?.AutomaticChecks == true;
        set
        {
            if (_updates is null || _updates.AutomaticChecks == value)
            {
                return;
            }

            _updates.AutomaticChecks = value;
            OnPropertyChanged();
        }
    }

    public string UpdateStatusText
    {
        get => _updateStatus;
        private set
        {
            if (SetProperty(ref _updateStatus, value))
            {
                OnPropertyChanged(nameof(HasUpdateStatus));
            }
        }
    }

    public bool HasUpdateStatus => UpdateStatusText.Length > 0;

    private void InitializeUpdates()
    {
        CheckUpdatesCommand = new AsyncRelayCommand(() => CheckForUpdatesAsync(automatic: false),
            () => _updates is not null && _context.ActiveGame.ActiveInstallation is not null && !_context.IsBusy);
    }

    /// <summary>Called at startup: checks only if automatic checks are on and the last check is a day old.</summary>
    public Task MaybeCheckAutomaticallyAsync() =>
        _updates is not null && UpdateRules.ShouldCheckAutomatically(_updates.AutomaticChecks, _updates.LastCheckedUtc, DateTimeOffset.UtcNow)
            ? CheckForUpdatesAsync(automatic: true)
            : Task.CompletedTask;

    public async Task CheckForUpdatesAsync(bool automatic)
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        if (_updates is null || installation is null)
        {
            return;
        }

        UpdateStatusText = "Checking Nexus Mods for updates…";
        try
        {
            var results = await Task.Run(() => _updates.CheckAsync(installation.Id, CancellationToken.None)).ConfigureAwait(true);
            _updateResults.Clear();
            foreach (var result in results)
            {
                _updateResults[result.Installed.ModVersionId] = result;
            }

            var available = results.Count(r => r.Status == UpdateStatus.UpdateAvailable);
            UpdateStatusText = results.Count == 0
                ? "No installed mods came from Nexus Mods, so there is nothing to check."
                : string.Create(CultureInfo.CurrentCulture, $"{available} update(s) available · checked {results.Count} mod(s){(automatic ? " automatically" : string.Empty)}.");
        }
        catch (NexusApiException ex)
        {
            UpdateStatusText = ex.Message;
        }
        catch (OperationCanceledException)
        {
            // BUG-030: the check passes no cancellation of its own, so this is a network time-out.
            UpdateStatusText = "Couldn't check for updates: Nexus Mods didn't respond in time. Try again later.";
        }

        RefreshInstalled();
    }

    private Dictionary<long, InstalledRowInfo> BuildRowInfos(long installationId, IReadOnlyList<InstalledMod> installed)
    {
        var infos = new Dictionary<long, InstalledRowInfo>();
        if (_updates is null)
        {
            foreach (var mod in installed.Where(m => _report?.For(m.ModVersionId) is not null))
            {
                infos[mod.ModVersionId] = new InstalledRowInfo(null, false, null, null, null, _report!.For(mod.ModVersionId));
            }

            return infos;
        }

        var currentBuild = _verification.Status?.CurrentFingerprint;
        var canChange = _verification.Status?.AllowsChanges == true;
        var linked = _updates.Linked(installationId).ToDictionary(l => l.ModVersionId);
        var compatibility = _updates.Compatibility(installationId, currentBuild).ToDictionary(c => c.ModVersionId);
        foreach (var mod in installed)
        {
            var enabledSibling = installed.FirstOrDefault(m => m.ModId == mod.ModId && m.ModVersionId != mod.ModVersionId && m.Enabled);
            string? compatText = null;
            if (mod.Enabled)
            {
                // The same rule as the compatibility check: only the latest note counts, on the build in use now.
                compatText = CompatibilityEvidence.Classify(compatibility.GetValueOrDefault(mod.ModVersionId), currentBuild) switch
                {
                    CompatibilityStanding.Confirmed => "You confirmed it works on this game build.",
                    CompatibilityStanding.Broken => "Marked as not working on this game build.",
                    CompatibilityStanding.Review => "Needs review on this game build.",
                    CompatibilityStanding.Earlier => "Confirmed on an earlier game build only. Check it again after the update.",
                    _ => "Not yet confirmed on this game build.",
                };
            }

            infos[mod.ModVersionId] = new InstalledRowInfo(
                compatText,
                mod.Enabled && canChange && CompatibilityEvidence.IsKnownBuild(currentBuild),
                _updateResults.GetValueOrDefault(mod.ModVersionId),
                !mod.Enabled && enabledSibling is not null ? enabledSibling.ModVersionId : null,
                linked.GetValueOrDefault(mod.ModVersionId),
                _report?.For(mod.ModVersionId),
                currentBuild,
                installationId);
        }

        return infos;
    }

    internal void TogglePin(InstalledModRow row)
    {
        _updates?.SetPinned(row.Mod.ModVersionId, !row.Mod.Pinned);
        LifecycleStatus = row.Mod.Pinned
            ? row.Name + " is no longer pinned."
            : row.Name + " is pinned: no updates are offered and it is not switched away from.";
        _updateResults.Remove(row.Mod.ModVersionId);
        RefreshInstalled();
    }

    internal void MarkWorks(InstalledModRow row)
    {
        if (_updates is not null && CurrentBuildFor(row) is { } target)
        {
            _updates.RecordWorks(row.Mod.ModVersionId, target.InstallationId, target.Build);
            LifecycleStatus = "Recorded: " + row.Name + " works on this game build.";
            RefreshInstalled();
        }
    }

    internal void MarkBroken(InstalledModRow row)
    {
        if (_updates is not null && CurrentBuildFor(row) is { } target)
        {
            _updates.RecordBroken(row.Mod.ModVersionId, target.InstallationId, target.Build);
            LifecycleStatus = "Recorded: " + row.Name + " doesn't work on this game build.";
            RefreshInstalled();
        }
    }

    /// <summary>
    /// A03a: an owner note counts for the build and installation that are current when it is recorded. The game build is
    /// read again now; the note is recorded only if it is known and is still the build and installation the row was shown
    /// for. Otherwise nothing is recorded, the list is reloaded for what is current, and the status says so.
    /// </summary>
    private (long InstallationId, string Build)? CurrentBuildFor(InstalledModRow row)
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        if (_updates is null || installation is null || !row.CanMarkWorks)
        {
            return null;
        }

        _verification.RefreshVerification();
        var fresh = _verification.Status;
        var game = CurrentGame();
        var currentRegistration = game is not null && _lifecycle is not null
            && _lifecycle.ListInstalled(game).Any(m => m.ModVersionId == row.Mod.ModVersionId && m.Enabled);
        if (_context.ActiveGame.ActiveInstallation == installation && currentRegistration
            && row.Info.ShownInstallationId == installation.Id
            && fresh is { AllowsChanges: true, CurrentFingerprint: { } build }
            && CompatibilityEvidence.IsKnownBuild(build)
            && string.Equals(build, row.Info.ShownBuild, StringComparison.Ordinal))
        {
            return (installation.Id, build);
        }

        LifecycleStatus = row.Info.ShownInstallationId != installation.Id
            ? "Nothing was recorded for " + row.Name + ": the game in use changed. The list now shows the current game."
            : !currentRegistration
                ? "Nothing was recorded for " + row.Name + ": this mod is no longer enabled or registered."
                : fresh?.CurrentFingerprint is { } now && CompatibilityEvidence.IsKnownBuild(now)
                ? "Nothing was recorded for " + row.Name + ": the game build changed since the list was shown. Check it in game on this build, then choose again."
                : "Nothing was recorded for " + row.Name + ": the current game build couldn't be read.";
        RefreshInstalled();
        return null;
    }

    internal Task SwitchToAsync(InstalledModRow row)
    {
        if (_lifecycle is null || row.Info.SwitchFromVersionId is not { } from)
        {
            return Task.CompletedTask;
        }

        return PlanAsync(g => _lifecycle.PlanSwitchAsync(g, from, row.Mod.ModVersionId, CancellationToken.None));
    }

    internal void GetUpdate(InstalledModRow row)
    {
        if (_updates is null || row.Info.Update is not { } update)
        {
            return;
        }

        var result = _updates.GetUpdate(update);
        LifecycleStatus = result.Outcome switch
        {
            EnqueueOutcome.Queued or EnqueueOutcome.AlreadyQueued =>
                result.Message + " When it has downloaded, check it in My Mods; it is added as a new, disabled version you can switch to. "
                + "(Without Nexus Mods Premium, use \"Mod Manager Download\" on the mod page instead.)",
            EnqueueOutcome.AlreadyDownloaded => result.Message + " Check it from the Downloads page.",
            _ => result.Message,
        };
    }

    internal void OpenPage(InstalledModRow row)
    {
        if (_updates is not null && _browser is not null && row.Info.Linked is { } linked)
        {
            _browser.Open(_updates.FilesPage(linked));
        }
    }
}
