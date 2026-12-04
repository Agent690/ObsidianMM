using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core;
using ObsidianMM.Core.Tasks;
using ObsidianMM.Desktop.Navigation;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>
/// Application shell: navigation, game context bar, right rail, command palette and task panel.
/// </summary>
public sealed class ShellViewModel : ObservableObject
{
    /// <summary>Below this window width the right rail collapses automatically instead of clipping content.</summary>
    public const double RightRailCollapseWidth = 1200;

    /// <summary>Below this many units of room (after the interface size) the sidebar shows icons only.</summary>
    public const double SidebarCollapseWidth = 1100;

    private const double CondensedHeaderWidth = 650;

    public const double ExpandedSidebarWidth = 240;

    public const double CollapsedSidebarWidth = 72;

    private PageViewModel _currentPage;
    private bool _isRightRailOpen = true;
    private bool _isRightRailAutoCollapsed;
    private bool _isSidebarCollapsed;
    private bool _isHeaderCondensed;
    private bool _isProfileSwitcherOpen;
    private double _windowWidth;
    private bool _isGameSwitcherOpen;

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
            frameworks.CheckRequested += async (_, path) =>
            {
                NavigateTo(PageKey.MyMods);
                await myMods.Check.CheckAsync(path).ConfigureAwait(true);
            };
            frameworks.InstallRequested += async (_, _) =>
            {
                NavigateTo(PageKey.MyMods);
                await myMods.Check.CheckArchiveCommand.ExecuteAsync(null).ConfigureAwait(true);
            };
        }

        NavigateCommand = new RelayCommand<PageKey>(NavigateTo);
        ToggleRightRailCommand = new RelayCommand(ToggleRightRail);
        OpenGameSwitcherCommand = new RelayCommand(() =>
        {
            IsProfileSwitcherOpen = false;
            Tasks.IsOpen = false;
            IsGameSwitcherOpen = true;
        });
        OpenProfileSwitcherCommand = new RelayCommand(() =>
        {
            IsGameSwitcherOpen = false;
            Tasks.IsOpen = false;
            IsProfileSwitcherOpen = true;
        });
        CloseProfileSwitcherCommand = new RelayCommand(() => IsProfileSwitcherOpen = false);
        CloseDropDownsCommand = new RelayCommand(() =>
        {
            IsGameSwitcherOpen = false;
            IsProfileSwitcherOpen = false;
            Tasks.IsOpen = false;
        });
        SwitchProfileCommand = new AsyncRelayCommand<ProfileRow>(SwitchProfileAsync, CanSwitchProfileTo);
        ManageProfilesCommand = new RelayCommand(() =>
        {
            IsProfileSwitcherOpen = false;
            NavigateTo(PageKey.Profiles);
        });
        CloseGameSwitcherCommand = new RelayCommand(() => IsGameSwitcherOpen = false);
        SwitchGameCommand = new RelayCommand<InstalledGameItem>(SwitchGame, CanSwitchTo);
        ManageGamesCommand = new RelayCommand(() =>
        {
            IsGameSwitcherOpen = false;
            NavigateTo(PageKey.Games);
        });
        Games.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(GamesViewModel.ActiveGameName) or nameof(GamesViewModel.HasInstalled))
            {
                RefreshGameSwitch();
            }
        };
        MyMods.Context.BusyChanged += (_, _) =>
        {
            RefreshGameSwitch();
            RefreshProfileSwitch();
            RefreshStatusBar();
        };
        MyMods.Installed.InstalledMods.CollectionChanged += (_, _) => RefreshStatusBar();
        Tasks.Attach(Downloads, MyMods);
        Tasks.Tasks.CollectionChanged += (_, _) =>
        {
            RefreshStatusBar();
            OnPropertyChanged(nameof(TasksButtonText));
        };
        Tasks.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TaskCenterViewModel.IsOpen) && Tasks.IsOpen)
            {
                IsGameSwitcherOpen = false;
                IsProfileSwitcherOpen = false;
            }
        };
        if (Downloads is not null)
        {
            Downloads.Queue.CollectionChanged += (_, _) => RefreshStatusBar();
        }

        if (Profiles is not null)
        {
            Profiles.Profiles.CollectionChanged += (_, _) => RefreshProfileSwitch();
        }

        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(GameContextText) or nameof(ProfileText) or nameof(GameStatusText))
            {
                RefreshStatusBar();
                RefreshProfileSwitch();
                if (e.PropertyName == nameof(ProfileText))
                {
                    OnPropertyChanged(nameof(ActiveProfileText));
                }
            }
        };

        // A theme kept for one game follows that game (Settings → Appearance).
        Appearance.UseGame(Games.ActiveInstallation?.AdapterId, Games.ActiveGameName);
        Games.ActiveGameChanged += (_, _) => Appearance.UseGame(Games.ActiveInstallation?.AdapterId, Games.ActiveGameName);

        Palette = new CommandPaletteViewModel(BuildPaletteCommands(), GameSwitchPaletteCommands);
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

    /// <summary>Whether the game switcher under the top bar's game chip is open.</summary>
    public bool IsGameSwitcherOpen
    {
        get => _isGameSwitcherOpen;
        private set => SetProperty(ref _isGameSwitcherOpen, value);
    }

    /// <summary>True when another added game is on this PC and no change is being applied.</summary>
    public bool CanSwitchGame => !MyMods.Context.IsBusy && Games.Installed.Any(i => i.CanUse);

    /// <summary>One line under "Switch game" saying what choosing does, or why nothing can be chosen.</summary>
    public string GameSwitcherHint =>
        Games.Installed.Count == 0 ? "No games added yet. Add one on the Games page."
        : MyMods.Context.IsBusy ? $"Switching is paused while a change is being applied to {GameContextText}."
        : Games.Installed.Any(i => i.CanUse) ? "My Mods, Profiles, Backups, Diagnostics and Frameworks will show the game you choose."
        : Games.Installed.Count == 1 ? "Add another game on the Games page to switch between them."
        : "No other added game is on this PC right now. Its folder can be checked on the Games page.";

    public IRelayCommand OpenGameSwitcherCommand { get; }

    public IRelayCommand CloseGameSwitcherCommand { get; }

    /// <summary>Makes the given game the one every page works on, as Use on the Games page does.</summary>
    public IRelayCommand<InstalledGameItem> SwitchGameCommand { get; }

    public IRelayCommand ManageGamesCommand { get; }

    /// <summary>True when the window leaves less than <see cref="SidebarCollapseWidth"/> units of room: the sidebar shows icons only.</summary>
    public bool IsSidebarCollapsed
    {
        get => _isSidebarCollapsed;
        private set
        {
            if (SetProperty(ref _isSidebarCollapsed, value))
            {
                OnPropertyChanged(nameof(SidebarWidth));
            }
        }
    }

    /// <summary>Uses shorter visible labels when the scaled shell has little horizontal room.</summary>
    public bool IsHeaderCondensed
    {
        get => _isHeaderCondensed;
        private set => SetProperty(ref _isHeaderCondensed, value);
    }

    public double SidebarWidth => IsSidebarCollapsed ? CollapsedSidebarWidth : ExpandedSidebarWidth;

    // Status bar (Obsidian Glass V2, U02): every value comes from a view model; nothing is a sample.
    public string StatusReadyText => MyMods.Context.IsBusy ? "Applying a change…" : "Ready";

    public string StatusGameText => GameContextText;

    public string StatusProfileText => ProfileText;

    public string StatusModsText
    {
        get
        {
            var mods = MyMods.Installed.InstalledMods;
            if (mods.Count == 0)
            {
                return "No mods installed";
            }

            var enabled = mods.Count(m => m.IsEnabled);
            return string.Create(CultureInfo.CurrentCulture, $"{mods.Count} mod{(mods.Count == 1 ? string.Empty : "s")} · {enabled} enabled");
        }
    }

    public string StatusTasksText
    {
        get
        {
            var running = Tasks.Tasks.Count(t => t.State == TaskState.Running);
            return running == 0 ? "No tasks running" : string.Create(CultureInfo.CurrentCulture, $"{running} task{(running == 1 ? string.Empty : "s")} running");
        }
    }

    public string StatusDownloadsText
    {
        get
        {
            var running = Downloads?.Queue.Count(row => row.IsRunning) ?? 0;
            if (running > 0)
            {
                return string.Create(CultureInfo.CurrentCulture, $"{running} downloading");
            }

            return Downloads?.Queue.Any(row => row.Job.IsActive) == true ? "Downloads waiting" : "No downloads";
        }
    }

    public string StatusVerificationText => GameStatusText;

    /// <summary>The top bar's Tasks button: "Tasks", or "Tasks 2" while two tasks run.</summary>
    public string TasksButtonText => Tasks.ActiveCount == 0 ? "Tasks" : string.Create(CultureInfo.CurrentCulture, $"Tasks {Tasks.ActiveCount}");

    /// <summary>Whether the profile list under the top bar's Profile drop-down is open.</summary>
    public bool IsProfileSwitcherOpen
    {
        get => _isProfileSwitcherOpen;
        private set => SetProperty(ref _isProfileSwitcherOpen, value);
    }

    /// <summary>True when the game in use has another profile and no change is being applied.</summary>
    public bool CanSwitchProfile => !MyMods.Context.IsBusy && Profiles?.Profiles.Any(p => !p.IsActive) == true;

    public string ProfileSwitcherHint =>
        Profiles is null || Games.ActiveInstallation is null ? "Profiles appear here once a game is added. They are managed on the Profiles page."
        : MyMods.Context.IsBusy ? "Switching is paused while a change is being applied."
        : CanSwitchProfile ? "Choosing a profile shows its changes on My Mods first. Nothing changes until you apply them."
        : "There is only one profile. Create another on the Profiles page.";

    public IRelayCommand OpenProfileSwitcherCommand { get; }

    public IRelayCommand CloseProfileSwitcherCommand { get; }

    /// <summary>Prepares the switch to that profile, as with "Preview switch" on the Profiles page: a preview on My Mods.</summary>
    public IAsyncRelayCommand<ProfileRow> SwitchProfileCommand { get; }

    public IRelayCommand ManageProfilesCommand { get; }

    /// <summary>Escape: closes the Game or Profile drop-down, whichever is open, without changing anything.</summary>
    public IRelayCommand CloseDropDownsCommand { get; }

    /// <summary>The active profile's name for the top bar's Profile drop-down, or "None" without a game.</summary>
    public string ActiveProfileText => Profiles?.ActiveProfileName ?? "None";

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
        IsSidebarCollapsed = room > 0 && room < SidebarCollapseWidth;
        IsHeaderCondensed = room > 0 && room < CondensedHeaderWidth;
    }

    /// <summary>"Switch to …" for each other added game that can be chosen now; built each time the palette filters.</summary>
    private IEnumerable<PaletteCommand> GameSwitchPaletteCommands() =>
        Games.Installed.Where(CanSwitchTo).Select(item =>
            new PaletteCommand($"Switch to {item.Name}", "Games", "game change use choose switch", () => SwitchGame(item))).ToList();

    private bool CanSwitchTo(InstalledGameItem? item) => item is { CanUse: true } && !MyMods.Context.IsBusy;

    private void SwitchGame(InstalledGameItem? item)
    {
        if (!CanSwitchTo(item))
        {
            return;
        }

        item!.UseCommand.Execute(null);
        IsGameSwitcherOpen = false;
    }

    private bool CanSwitchProfileTo(ProfileRow? row) =>
        row is { IsActive: false } && !MyMods.Context.IsBusy && row.SwitchCommand.CanExecute(null);

    private async Task SwitchProfileAsync(ProfileRow? row)
    {
        if (!CanSwitchProfileTo(row))
        {
            return;
        }

        IsProfileSwitcherOpen = false;
        await row!.SwitchCommand.ExecuteAsync(null).ConfigureAwait(true);
    }

    private void RefreshProfileSwitch()
    {
        OnPropertyChanged(nameof(CanSwitchProfile));
        OnPropertyChanged(nameof(ProfileSwitcherHint));
        SwitchProfileCommand.NotifyCanExecuteChanged();
    }

    private void RefreshStatusBar()
    {
        OnPropertyChanged(nameof(StatusReadyText));
        OnPropertyChanged(nameof(StatusGameText));
        OnPropertyChanged(nameof(StatusProfileText));
        OnPropertyChanged(nameof(StatusModsText));
        OnPropertyChanged(nameof(StatusTasksText));
        OnPropertyChanged(nameof(StatusDownloadsText));
        OnPropertyChanged(nameof(StatusVerificationText));
    }

    private void RefreshGameSwitch()
    {
        OnPropertyChanged(nameof(CanSwitchGame));
        OnPropertyChanged(nameof(GameSwitcherHint));
        SwitchGameCommand.NotifyCanExecuteChanged();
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
                Appearance.SelectedSettingsSection = SettingsSection.Appearance;
                Appearance.SelectedTheme = option;
                NavigateTo(PageKey.Settings);
            });
        }
    }
}
