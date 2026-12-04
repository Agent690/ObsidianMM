using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Desktop.Controls;
using ObsidianMM.Providers.GitHub;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Placeholder until the implementation (tests first).</summary>
public sealed record FrameworkReleaseRow(FrameworkRelease Release, string Text, string? Note)
{
    public bool CanDownload => Release.CanDownload;
}

/// <summary>One framework the active game's profile knows, with what is installed and what needs it.</summary>
public sealed class FrameworkRow
{
    public FrameworkRow(FrameworkProfile framework, string status, string? compatibility, string dependents, bool installed, IUrlOpener? browser)
    {
        Framework = framework;
        StatusText = status;
        CompatibilityText = compatibility;
        DependentsText = dependents;
        IsInstalled = installed;
        var hasHomepage = Uri.TryCreate(framework.Homepage, UriKind.Absolute, out var homepage)
            && homepage.Scheme == Uri.UriSchemeHttps;
        OpenHomepageCommand = new RelayCommand(
            () =>
            {
                if (hasHomepage)
                {
                    browser?.Open(homepage!);
                }
            },
            () => browser is not null && hasHomepage);
    }

    public FrameworkProfile Framework { get; }

    public string Name => Framework.DisplayName;

    public string Layout => $"{Framework.ProxyTarget} and {Framework.FolderTarget}\\";

    public string Loads => Framework.Loads;

    public string VerifiedText => Framework.IsVerified
        ? "Verified by ObsidianMM for this game."
        : "Not verified on a recorded game build. Review the framework’s supported builds before installing.";

    public string StatusText { get; }

    public string? CompatibilityText { get; }

    public bool HasCompatibilityText => !string.IsNullOrEmpty(CompatibilityText);

    public string DependentsText { get; }

    public bool IsInstalled { get; }

    public IRelayCommand OpenHomepageCommand { get; }

    // Framework download: placeholders until the implementation (tests first).
    public IAsyncRelayCommand ShowReleasesCommand { get; } = new AsyncRelayCommand(() => Task.CompletedTask, () => false);

    public IAsyncRelayCommand DownloadCommand { get; } = new AsyncRelayCommand(() => Task.CompletedTask, () => false);

    public ObservableCollection<FrameworkReleaseRow> Releases { get; } = [];

    public FrameworkReleaseRow? SelectedRelease { get; set; }

    public bool HasReleases => false;

    public string DownloadStatus => string.Empty;
}

/// <summary>
/// Frameworks page (Phase 15): which frameworks the active game supports, whether the framework folder check has passed,
/// what is installed, and which mods need each framework. Installing, enabling and removing happen on My Mods through the
/// normal check, preview and approval, with a separate consent for code.
/// </summary>
public sealed class FrameworksViewModel : ObservableObject
{
    private readonly IActiveGame _activeGame;
    private readonly IModRepository _mods;
    private readonly MyModsViewModel _myMods;
    private readonly IUrlOpener? _browser;
    private readonly Func<string, GameProfile?> _findProfile;
    private string _folderCheckText = string.Empty;
    private bool _frameworksAllowed;
    private readonly IFrameworkReleases? _releases; // Placeholder until the implementation (tests first).

    public FrameworksViewModel(IActiveGame activeGame, IModRepository mods, MyModsViewModel myMods, Func<string, GameProfile?> findProfile, IUrlOpener? browser = null,
        IFrameworkReleases? releases = null)
    {
        _releases = releases;
        ArgumentNullException.ThrowIfNull(activeGame);
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(myMods);
        ArgumentNullException.ThrowIfNull(findProfile);
        _activeGame = activeGame;
        _mods = mods;
        _myMods = myMods;
        _findProfile = findProfile;
        _browser = browser;

        InstallFromArchiveCommand = new RelayCommand(() => InstallRequested?.Invoke(this, EventArgs.Empty), () => HasFrameworks);
        OpenMyModsCommand = new RelayCommand(() => ShowMyMods?.Invoke(this, EventArgs.Empty));

        myMods.Installed.InstalledRefreshed += (_, _) => Refresh();
        myMods.Verification.PropertyChanged += OnVerificationChanged;
        activeGame.ActiveGameChanged += (_, _) => Refresh();

        Refresh();
    }

    /// <summary>The user wants to install a framework or framework mod: My Mods opens its archive picker.</summary>
    public event EventHandler? InstallRequested;

    public event EventHandler? ShowMyMods;

    /// <summary>A framework archive was downloaded and verified: My Mods should check it (placeholder until the implementation).</summary>
    public event EventHandler<string>? CheckRequested;

    internal void RequestCheck(string path) => CheckRequested?.Invoke(this, path);

    public ObservableCollection<FrameworkRow> Frameworks { get; } = [];

    public bool HasFrameworks => Frameworks.Count > 0;

    public string FolderCheckText
    {
        get => _folderCheckText;
        private set => SetProperty(ref _folderCheckText, value);
    }

    public bool FrameworksAllowed
    {
        get => _frameworksAllowed;
        private set => SetProperty(ref _frameworksAllowed, value);
    }

    public StatusKind FolderCheckKind => FrameworksAllowed ? StatusKind.Success : HasFrameworks ? StatusKind.Warning : StatusKind.Neutral;

    public string FolderCheckLabel => FrameworksAllowed ? "Folder check passed" : HasFrameworks ? "Verification required" : "Frameworks unavailable";

    public IRelayCommand InstallFromArchiveCommand { get; }

    public IRelayCommand OpenMyModsCommand { get; }

    public void Refresh()
    {
        Frameworks.Clear();
        var installation = _activeGame.ActiveInstallation;
        var profile = installation is null ? null : _findProfile(installation.AdapterId);
        if (installation is null || profile is null || profile.Frameworks.Count == 0)
        {
            FrameworksAllowed = false;
            FolderCheckText = installation is null
                ? "Choose a game on the Games page first."
                : "ObsidianMM does not know any framework layouts for this game, so frameworks are not offered.";
            NotifyFrameworkAvailability();
            return;
        }

        var status = _myMods.Installed.CurrentVerification;
        FrameworksAllowed = status?.AllowsFrameworks == true;
        FolderCheckText = FrameworksAllowed
            ? "The framework folder check passed on this game build. My Mods checks each archive and requires separate consent before installing code."
            : status?.AllowsChanges == true
                ? "The game is verified, but the check did not cover the folder next to the game executable yet. Run the verification check on My Mods again to allow frameworks."
                : "Run the verification check on My Mods first. Until then, frameworks can only be previewed (dry run).";

        var files = _mods.GetInstalledFiles(installation.Id); // one read for all mods (S09)
        var installed = _mods.ListInstalled(installation.Id)
            .Select(m => (Mod: m, Role: DeployRoots.Role(profile, files.GetValueOrDefault(m.ModVersionId, []).Select(f => f.TargetRelativePath))))
            .ToList();
        foreach (var framework in profile.Frameworks)
        {
            var versions = installed.Where(x => x.Role.Provides?.Id == framework.Id).Select(x => x.Mod).ToList();
            var enabled = versions.FirstOrDefault(v => v.Enabled);
            var dependents = installed.Where(x => x.Role.Requires?.Id == framework.Id).Select(x => x.Mod).ToList();
            var state = enabled is not null
                ? $"Installed and enabled: {enabled.Name}{(enabled.VersionLabel is { } v ? " " + v : string.Empty)}."
                : versions.Count > 0
                    ? "Installed, but disabled. Mods that need it cannot be enabled."
                    : "Not installed.";
            var dependentsText = dependents.Count == 0
                ? "No installed mods need it."
                : $"{dependents.Count} installed mod(s) need it ({dependents.Count(d => d.Enabled)} enabled): {string.Join(", ", dependents.Take(5).Select(d => d.Name))}"
                    + (dependents.Count > 5 ? " …" : string.Empty);
            var compatibility = enabled is null
                ? null
                : _myMods.Installed.InstalledMods.FirstOrDefault(r => r.Mod.ModVersionId == enabled.ModVersionId)?.CompatibilityText;
            Frameworks.Add(new FrameworkRow(framework, state, compatibility, dependentsText, versions.Count > 0, _browser));
        }

        NotifyFrameworkAvailability();
    }

    private void NotifyFrameworkAvailability()
    {
        OnPropertyChanged(nameof(HasFrameworks));
        OnPropertyChanged(nameof(FolderCheckKind));
        OnPropertyChanged(nameof(FolderCheckLabel));
        InstallFromArchiveCommand.NotifyCanExecuteChanged();
    }

    private void OnVerificationChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VerificationPanelViewModel.VerificationStatusText))
        {
            Refresh();
        }
    }
}
