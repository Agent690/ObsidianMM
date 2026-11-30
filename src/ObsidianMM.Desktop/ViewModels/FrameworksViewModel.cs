using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;

namespace ObsidianMM.Desktop.ViewModels;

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
        OpenHomepageCommand = new RelayCommand(
            () => browser?.Open(new Uri(framework.Homepage!)),
            () => browser is not null && framework.Homepage is not null);
    }

    public FrameworkProfile Framework { get; }

    public string Name => Framework.DisplayName;

    public string Layout => $"{Framework.ProxyTarget} and {Framework.FolderTarget}\\";

    public string Loads => Framework.Loads;

    public string VerifiedText => Framework.IsVerified
        ? "Verified by ObsidianMM for this game."
        : "Not verified by ObsidianMM on a recorded game build. After installing, start the game once and confirm on My Mods that it works.";

    public string StatusText { get; }

    public string? CompatibilityText { get; }

    public bool HasCompatibilityText => !string.IsNullOrEmpty(CompatibilityText);

    public string DependentsText { get; }

    public bool IsInstalled { get; }

    public IRelayCommand OpenHomepageCommand { get; }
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

    public FrameworksViewModel(IActiveGame activeGame, IModRepository mods, MyModsViewModel myMods, Func<string, GameProfile?> findProfile, IUrlOpener? browser = null)
    {
        ArgumentNullException.ThrowIfNull(activeGame);
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(myMods);
        ArgumentNullException.ThrowIfNull(findProfile);
        _activeGame = activeGame;
        _mods = mods;
        _myMods = myMods;
        _findProfile = findProfile;
        _browser = browser;

        InstallFromArchiveCommand = new RelayCommand(() => InstallRequested?.Invoke(this, EventArgs.Empty), () => _activeGame.ActiveInstallation is not null);
        OpenMyModsCommand = new RelayCommand(() => ShowMyMods?.Invoke(this, EventArgs.Empty));

        myMods.InstalledRefreshed += (_, _) => Refresh();
        myMods.PropertyChanged += OnMyModsChanged;
        if (activeGame is INotifyPropertyChanged notify)
        {
            notify.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is "ActiveGameName" or nameof(IActiveGame.ActiveInstallation))
                {
                    Refresh();
                }
            };
        }

        Refresh();
    }

    /// <summary>The user wants to install a framework or framework mod: My Mods opens its archive picker.</summary>
    public event EventHandler? InstallRequested;

    public event EventHandler? ShowMyMods;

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
            OnPropertyChanged(nameof(HasFrameworks));
            InstallFromArchiveCommand.NotifyCanExecuteChanged();
            return;
        }

        var status = _myMods.CurrentVerification;
        FrameworksAllowed = status?.AllowsFrameworks == true;
        FolderCheckText = FrameworksAllowed
            ? "The framework folder check passed on this game build. Frameworks and their mods can be installed on My Mods, each with your separate consent."
            : status?.AllowsChanges == true
                ? "The game is verified, but the check did not cover the folder next to the game executable yet. Run the verification check on My Mods again to allow frameworks."
                : "Run the verification check on My Mods first. Until then, frameworks can only be previewed (dry run).";

        var installed = _mods.ListInstalled(installation.Id)
            .Select(m => (Mod: m, Role: DeployRoots.Role(profile, _mods.GetFiles(m.ModVersionId).Select(f => f.TargetRelativePath))))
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
                : _myMods.InstalledMods.FirstOrDefault(r => r.Mod.ModVersionId == enabled.ModVersionId)?.CompatibilityText;
            Frameworks.Add(new FrameworkRow(framework, state, compatibility, dependentsText, versions.Count > 0, _browser));
        }

        OnPropertyChanged(nameof(HasFrameworks));
        InstallFromArchiveCommand.NotifyCanExecuteChanged();
    }

    private void OnMyModsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MyModsViewModel.VerificationStatusText))
        {
            Refresh();
        }
    }
}
