using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core;
using ObsidianMM.Desktop.Navigation;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>
/// Application shell: navigation, game context bar, right rail, command palette and task panel.
/// </summary>
public sealed class ShellViewModel : ObservableObject
{
    /// <summary>Below this window width the right rail collapses automatically instead of clipping content.</summary>
    public const double RightRailCollapseWidth = 1200;

    private PageViewModel _currentPage;
    private bool _isRightRailOpen = true;
    private bool _isRightRailAutoCollapsed;
    private double _windowWidth;

    public ShellViewModel(TaskCenterViewModel tasks, AppearanceViewModel appearance, GamesViewModel games, MyModsViewModel myMods, NexusViewModel? nexus = null, DownloadsViewModel? downloads = null,
        FrameworksViewModel? frameworks = null, ProfilesViewModel? profiles = null, BackupsViewModel? backups = null, DiagnosticsViewModel? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(appearance);
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(myMods);
        Tasks = tasks;
        MyMods = myMods;
        Appearance = appearance;
        Appearance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppearanceViewModel.UiScale))
            {
                UpdateRightRailCollapse();
            }
        };
        Games = games;
        Games.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(GamesViewModel.ActiveGameName))
            {
                OnPropertyChanged(nameof(GameContextText));
            }
        };

        Overview = new OverviewViewModel(myMods.Context.ActiveGame, myMods, NavigateTo, backups, diagnostics,
            () => profiles?.ActiveProfileName);
        Overview.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(OverviewViewModel.StatusText) or "" or null)
            {
                OnPropertyChanged(nameof(GameStatusText));
            }
        };

        Pages = new ObservableCollection<PageViewModel>(PageCatalog.All.Select(p =>
            new PageViewModel(p, p.Key switch
            {
                PageKey.Overview => Overview,
                PageKey.Settings => appearance,
                PageKey.Games => games,
                PageKey.MyMods => myMods,
                PageKey.NexusMods => nexus,
                PageKey.Downloads => downloads,
                PageKey.Frameworks => frameworks,
                PageKey.Profiles => profiles,
                PageKey.Backups => backups,
                PageKey.Diagnostics => diagnostics,
                _ => null,
            })));
        _currentPage = Pages[0];
        Nexus = nexus;
        Downloads = downloads;

        // A downloaded or found archive goes to My Mods for the normal check, preview and approval.
        async void CheckInMyMods(object? sender, string path)
        {
            NavigateTo(PageKey.MyMods);
            await myMods.Check.CheckAsync(path).ConfigureAwait(true);
        }

        if (nexus is not null)
        {
            nexus.ArchiveReady += CheckInMyMods;
            nexus.ShowDownloads += (_, _) => NavigateTo(PageKey.Downloads);
        }

        if (downloads is not null)
        {
            downloads.ArchiveReady += CheckInMyMods;
        }

        if (diagnostics is not null)
        {
            Diagnostics = diagnostics;
            diagnostics.NavigateRequested += (_, page) => NavigateTo(page);
        }

        if (profiles is not null)
        {
            Profiles = profiles;
            profiles.ShowMyMods += (_, _) => NavigateTo(PageKey.MyMods);
            profiles.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ProfilesViewModel.ActiveProfileName))
                {
                    OnPropertyChanged(nameof(ProfileText));
                    Overview.Refresh();
                }
            };
        }

        if (frameworks is not null)
        {
            Frameworks = frameworks;
            frameworks.ShowMyMods += (_, _) => NavigateTo(PageKey.MyMods);
            frameworks.InstallRequested += async (_, _) =>
            {
                NavigateTo(PageKey.MyMods);
                await myMods.Check.CheckArchiveCommand.ExecuteAsync(null).ConfigureAwait(true);
            };
        }

        NavigateCommand = new RelayCommand<PageKey>(NavigateTo);
        ToggleRightRailCommand = new RelayCommand(ToggleRightRail);

        Palette = new CommandPaletteViewModel(BuildPaletteCommands());
    }

    public string AppName => AppInfo.Name;

    public string Version => $"v{AppInfo.Version}";

    public ObservableCollection<PageViewModel> Pages { get; }

    public CommandPaletteViewModel Palette { get; }

    public TaskCenterViewModel Tasks { get; }

    public AppearanceViewModel Appearance { get; }

    public GamesViewModel Games { get; }

    public MyModsViewModel MyMods { get; }

    public NexusViewModel? Nexus { get; }

    public DownloadsViewModel? Downloads { get; }

    public FrameworksViewModel? Frameworks { get; }

    public ProfilesViewModel? Profiles { get; }

    public DiagnosticsViewModel? Diagnostics { get; }

    /// <summary>The Overview page; its next steps are also the right panel's quick actions.</summary>
    public OverviewViewModel Overview { get; }

    public IRelayCommand<PageKey> NavigateCommand { get; }

    public IRelayCommand ToggleRightRailCommand { get; }

    // Quick game switch: placeholders until the implementation (tests first).
    public bool IsGameSwitcherOpen { get; private set; }

    public bool CanSwitchGame => false;

    public string GameSwitcherHint => string.Empty;

    public IRelayCommand OpenGameSwitcherCommand { get; } = new RelayCommand(() => { });

    public IRelayCommand CloseGameSwitcherCommand { get; } = new RelayCommand(() => { });

    public IRelayCommand<InstalledGameItem> SwitchGameCommand { get; } = new RelayCommand<InstalledGameItem>(_ => { });

    public IRelayCommand ManageGamesCommand { get; } = new RelayCommand(() => { });

    // Game context stays visible on every page (DESIGN_SYSTEM.md). Values are honest until detection exists.
    public string GameContextText => Games.ActiveGameName ?? "No game selected";

    /// <summary>The active profile of the active game ("Profile: Default"), or "No profile" without a game.</summary>
    public string ProfileText => Profiles?.ActiveProfileName is { } name ? "Profile: " + name : "No profile";

    /// <summary>Whether the active game is verified on this PC, from the Overview page.</summary>
    public string GameStatusText => Overview.StatusText;

    /// <summary>Right-panel diagnostics line; startup recovery results appear here.</summary>
    public string DiagnosticsText { get; set; } = "No interrupted changes found at startup. Use Check files on My Mods to compare installed mods with the game folder.";

    public bool DiagnosticsNeedAttention
    {
        get => Overview.RecoveryNeedsAttention;
        set => Overview.RecoveryNeedsAttention = value;
    }

    public PageViewModel CurrentPage
    {
        get => _currentPage;
        set
        {
            // A list control can briefly push null while it rebuilds its selection; keep the current page.
            if (value is not null)
            {
                SetProperty(ref _currentPage, value);
            }
        }
    }

    /// <summary>User preference for showing the right rail.</summary>
    public bool IsRightRailOpen
    {
        get => _isRightRailOpen;
        set
        {
            if (SetProperty(ref _isRightRailOpen, value))
            {
                OnPropertyChanged(nameof(IsRightRailVisible));
            }
        }
    }

    public bool IsRightRailAutoCollapsed
    {
        get => _isRightRailAutoCollapsed;
        private set
        {
            if (SetProperty(ref _isRightRailAutoCollapsed, value))
            {
                OnPropertyChanged(nameof(IsRightRailVisible));
            }
        }
    }

    public bool IsRightRailVisible => IsRightRailOpen && !IsRightRailAutoCollapsed;

    public void NavigateTo(PageKey key) =>
        CurrentPage = Pages.First(p => p.Key == key);

    public void ToggleRightRail()
    {
        if (IsRightRailAutoCollapsed)
        {
            // The window is too narrow; toggling the preference would have no visible effect.
            return;
        }

        IsRightRailOpen = !IsRightRailOpen;
    }

    /// <summary>
    /// Records the window's width. The right rail collapses when the room left after the interface size is applied
    /// is narrower than <see cref="RightRailCollapseWidth"/>.
    /// </summary>
    public void UpdateWindowWidth(double width)
    {
        _windowWidth = width;
        UpdateRightRailCollapse();
    }

    private void UpdateRightRailCollapse()
    {
        var room = _windowWidth / (Appearance.UiScale / 100.0);
        IsRightRailAutoCollapsed = room > 0 && room < RightRailCollapseWidth;
    }

    private IEnumerable<PaletteCommand> BuildPaletteCommands()
    {
        foreach (var page in Pages)
        {
            var key = page.Key;
            yield return new PaletteCommand($"Go to {page.Title}", "Navigate", page.Summary, () => NavigateTo(key));
        }

        yield return new PaletteCommand("Show or hide right panel", "View", "rail tasks sidebar", ToggleRightRail);
        yield return new PaletteCommand("Check a mod archive", "Mods", "zip 7z rar pak inspect scan defender", () =>
        {
            NavigateTo(PageKey.MyMods);
            MyMods.Check.CheckArchiveCommand.Execute(null);
        });
        yield return new PaletteCommand("Scan for games", "Games", "detect steam epic find", () =>
        {
            NavigateTo(PageKey.Games);
            Games.ScanCommand.Execute(null);
        });

        // Theme commands preview only; the Settings page shows Apply/Cancel so nothing is saved silently.
        foreach (var theme in Appearance.Themes)
        {
            var option = theme;
            yield return new PaletteCommand($"Preview theme: {theme.Name}", "Theme", "appearance colour color palette", () =>
            {
                Appearance.SelectedTheme = option;
                NavigateTo(PageKey.Settings);
            });
        }
    }
}
