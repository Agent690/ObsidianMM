using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Text;
using ObsidianMM.Desktop.Controls;
using ObsidianMM.Providers.Downloads;
using ObsidianMM.Providers.GitHub;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>One release in a framework's download list.</summary>
public sealed record FrameworkReleaseRow(FrameworkRelease Release, string Text, string? Note)
{
    public bool CanDownload => Release.CanDownload;

    public bool HasNote => !string.IsNullOrEmpty(Note);
}

/// <summary>One framework the active game's profile knows, with what is installed and what needs it.</summary>
public sealed class FrameworkRow : ObservableObject
{
    private readonly IFrameworkReleases? _releases;
    private readonly IReadOnlyCollection<string> _installedArchives;
    private readonly Action<string>? _checkDownloaded;
    private FrameworkReleaseRow? _selectedRelease;
    private string _downloadStatus = string.Empty;
    private bool _isBusy;

    public FrameworkRow(FrameworkProfile framework, string status, string? compatibility, string dependents, bool installed, IUrlOpener? browser,
        IFrameworkReleases? releases = null, IReadOnlyCollection<string>? installedArchives = null, Action<string>? checkDownloaded = null)
    {
        Framework = framework;
        StatusText = status;
        CompatibilityText = compatibility;
        DependentsText = dependents;
        IsInstalled = installed;
        _releases = releases;
        _installedArchives = installedArchives ?? [];
        _checkDownloaded = checkDownloaded;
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
        ShowReleasesCommand = new AsyncRelayCommand(LoadReleasesAsync, () => CanUseReleases && !_isBusy);
        DownloadCommand = new AsyncRelayCommand(DownloadAsync, () => CanUseReleases && !_isBusy && _selectedRelease is { CanDownload: true });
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

    /// <summary>The installed copy's name, when one is installed (enabled first).</summary>
    public string? InstalledName { get; init; }

    /// <summary>
    /// What a download does, under the release list: it is only checked and added to the library, and the installed copy
    /// stays until a change is approved in My Mods (owner's build 14 screenshot: WukongUE4SS installed, UE4SS v4 offered).
    /// </summary>
    public string ReleasesNote => IsInstalled
        ? $"You already have {InstalledName ?? Name}. A download is only checked and added to your library; your installed copy stays until you review and approve a change in My Mods."
        : "A download is only checked and added to your library. Nothing is installed until you review and approve it in My Mods.";

    public IRelayCommand OpenHomepageCommand { get; }

    // ---- Download from the framework's official GitHub releases (stable only, verified by GitHub's SHA-256). ----

    /// <summary>Reads the stable releases from the framework's official GitHub repository.</summary>
    public IAsyncRelayCommand ShowReleasesCommand { get; }

    /// <summary>Downloads the chosen release, checks its SHA-256, then hands it to My Mods' check. Installs nothing.</summary>
    public IAsyncRelayCommand DownloadCommand { get; }

    public ObservableCollection<FrameworkReleaseRow> Releases { get; } = [];

    public bool HasReleases => Releases.Count > 0;

    public FrameworkReleaseRow? SelectedRelease
    {
        get => _selectedRelease;
        set
        {
            if (SetProperty(ref _selectedRelease, value))
            {
                DownloadCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string DownloadStatus
    {
        get => _downloadStatus;
        private set
        {
            if (SetProperty(ref _downloadStatus, value))
            {
                OnPropertyChanged(nameof(HasDownloadStatus));
            }
        }
    }

    public bool HasDownloadStatus => _downloadStatus.Length > 0;

    /// <summary>BUG-030: these commands pass no cancellation of their own, so any cancellation is a network time-out.</summary>
    private const string TimedOut = "GitHub didn't respond in time. Nothing was downloaded or changed. Try again later.";

    private bool CanUseReleases => _releases is not null && Framework.ReleaseRepository is not null;

    private async Task LoadReleasesAsync()
    {
        SetBusy(true);
        DownloadStatus = "Reading the stable releases from GitHub…";
        Releases.Clear();
        try
        {
            var list = await _releases!.ListAsync(Framework, CancellationToken.None).ConfigureAwait(true);
            foreach (var release in list)
            {
                Releases.Add(new FrameworkReleaseRow(release, Describe(release), NoteFor(release)));
            }

            SelectedRelease = Releases.FirstOrDefault(r => r.CanDownload);
            DownloadStatus = Releases.Count == 0 ? "No stable release with a file for this framework was found on GitHub." : string.Empty;
        }
        catch (Exception ex) when (ex is FrameworkReleaseException or HttpRequestException or IOException or OperationCanceledException)
        {
            SelectedRelease = null;
            DownloadStatus = ex is OperationCanceledException ? TimedOut : ex.Message;
        }
        finally
        {
            OnPropertyChanged(nameof(HasReleases));
            SetBusy(false);
        }
    }

    private async Task DownloadAsync()
    {
        var release = _selectedRelease!.Release;
        SetBusy(true);
        var finished = false;
        var progress = new Progress<long>(bytes =>
        {
            if (!finished)
            {
                DownloadStatus = $"Downloading {release.AssetName}: {ByteSize.FormatProgress(bytes)} of {ByteSize.Format(release.Size)}…";
            }
        });
        DownloadStatus = $"Downloading {release.AssetName}…";
        try
        {
            var path = await _releases!.DownloadAsync(Framework, release, progress, CancellationToken.None).ConfigureAwait(true);
            finished = true;
            DownloadStatus = $"Downloaded {release.AssetName} and checked its SHA-256. My Mods checks it next; nothing is installed until you approve.";
            _checkDownloaded?.Invoke(path);
        }
        catch (Exception ex) when (ex is DownloadException or FrameworkReleaseException or HttpRequestException or IOException or UnauthorizedAccessException
            or OperationCanceledException)
        {
            finished = true;
            DownloadStatus = ex is OperationCanceledException ? TimedOut : ex.Message;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private static string Describe(FrameworkRelease release) =>
        $"{release.Tag} · {release.Published.ToString("d MMM yyyy", CultureInfo.InvariantCulture)} · {release.AssetName} · {ByteSize.Format(release.Size)}";

    private string? NoteFor(FrameworkRelease release) =>
        _installedArchives.Contains(release.AssetName, StringComparer.OrdinalIgnoreCase) ? "Installed."
        : !release.CanDownload ? "GitHub publishes no SHA-256 for this file, so it can't be downloaded here."
        : null;

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        ShowReleasesCommand.NotifyCanExecuteChanged();
        DownloadCommand.NotifyCanExecuteChanged();
    }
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
    private readonly IFrameworkReleases? _releases;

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

    /// <summary>A framework archive was downloaded and matched GitHub's SHA-256: My Mods checks it next (the shell opens it).</summary>
    public event EventHandler<string>? CheckRequested;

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
            Frameworks.Add(new FrameworkRow(framework, state, compatibility, dependentsText, versions.Count > 0, _browser,
                _releases, versions.Select(v => v.OriginalFileName).ToList(), path => CheckRequested?.Invoke(this, path))
            {
                InstalledName = (enabled ?? versions.FirstOrDefault())?.Name,
            });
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
