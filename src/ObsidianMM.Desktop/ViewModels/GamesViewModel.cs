using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Games;
using ObsidianMM.Desktop.Controls;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Asks the user for a folder. Abstracted so view models stay testable.</summary>
public interface IFolderPicker
{
    string? PickFolder(string title);
}

public sealed class InstalledGameItem(GamesViewModel owner, KnownInstallation installation, InstallationStatus status, IReadOnlyList<string> problems, string? newRoot,
    bool isActive = false, bool canChoose = false)
{
    public KnownInstallation Installation { get; } = installation;

    /// <summary>The game every page works on (My Mods, Profiles, Backups, Diagnostics, Frameworks).</summary>
    public bool IsActive { get; } = isActive;

    /// <summary>Shown when more than one game is added and this one is present but not in use.</summary>
    public bool CanUse { get; } = canChoose && !isActive && status == InstallationStatus.Present;

    public IRelayCommand UseCommand { get; } = new RelayCommand(() => owner.Use(installation.Id), () => canChoose && !isActive && status == InstallationStatus.Present);

    public bool ShowActiveChip => IsActive;

    public bool CanOpenFolder => Status == InstallationStatus.Present && owner.CanUsePathActions;

    public IRelayCommand OpenFolderCommand { get; } = new RelayCommand(
        () => owner.OpenGameFolder(installation.AdapterId, installation.RootPath),
        () => status == InstallationStatus.Present && owner.CanUsePathActions);

    public string Name => GameProfiles.Find(Installation.AdapterId)?.DisplayName ?? Installation.AdapterId;

    public string RootPath => Installation.RootPath;

    /// <summary>For the card's cover tile (no game art ships).</summary>
    public string Initials => GameInitials.Of(Name);

    public string SourceText => $"Added from {Installation.Source}" + (Installation.BuildId is null ? string.Empty : $" · build {Installation.BuildId}");

    public InstallationStatus Status { get; } = status;

    public string StatusText => Status switch
    {
        InstallationStatus.Present => "Folder found",
        InstallationStatus.Moved => "Moved",
        _ => "Missing",
    };

    public StatusKind StatusKind => Status switch
    {
        InstallationStatus.Moved => StatusKind.Warning,
        InstallationStatus.Missing => StatusKind.Error,
        _ => StatusKind.Neutral,
    };

    public string Details => Status switch
    {
        InstallationStatus.Moved => "The previous folder is missing. Confirm the new folder before updating the path.",
        InstallationStatus.Missing => string.Join(" ", problems),
        _ => "Required game files were found.",
    };

    public string? NewRootPath { get; } = newRoot;

    public bool CanConfirmMove => Status == InstallationStatus.Moved && NewRootPath is not null;

    public IRelayCommand ConfirmMoveCommand { get; } = new RelayCommand(() => owner.ConfirmMove(installation.Id, newRoot!), () => status == InstallationStatus.Moved && newRoot is not null);
}

public sealed class CandidateItem(GamesViewModel owner, GameCandidate candidate)
{
    public GameCandidate Candidate { get; } = candidate;

    public string Name => GameProfiles.Find(Candidate.AdapterId)?.DisplayName ?? Candidate.AdapterId;

    public string RootPath => Candidate.RootPath;

    /// <summary>For the card's cover tile (no game art ships).</summary>
    public string Initials => GameInitials.Of(Name);

    public string SourcesText =>
        "Found by " + string.Join(" and ", Candidate.Sources) + (Candidate.BuildId is null ? string.Empty : $" · build {Candidate.BuildId}");

    public string ProblemsText => string.Join(" ", Candidate.Validation.Problems);

    public IRelayCommand AddCommand { get; } = new RelayCommand(() => owner.Add(candidate));

    public bool CanOpenFolder => Candidate.Validation.IsValid && owner.CanUsePathActions;

    public IRelayCommand OpenFolderCommand { get; } = new RelayCommand(
        () => owner.OpenGameFolder(candidate.AdapterId, candidate.RootPath),
        () => candidate.Validation.IsValid && owner.CanUsePathActions);
}

/// <summary>
/// Games page: targeted scan of Steam and Epic, manual folder selection, and explicit confirmation.
/// Scans are read-only; nothing is stored until the user adds or confirms a game.
/// </summary>
public sealed class GamesViewModel : ObservableObject, IActiveGame
{
    private readonly IGameRepository _repository;
    private readonly GameScanner _scanner;
    private readonly IFolderPicker _folderPicker;
    private readonly TimeProvider _time;
    private readonly IActiveGameStore? _activeStore;
    private readonly IShellActions? _shell;
    private long? _chosenId;
    private bool _isScanning;
    private string _statusMessage = string.Empty;
    private string _lastScanText = "Not scanned yet. Scanning only reads Steam and Epic launcher files for supported games.";
    private string? _suggestedRoot;

    public GamesViewModel(IGameRepository repository, GameScanner scanner, IFolderPicker folderPicker, TimeProvider? time = null,
        IActiveGameStore? activeStore = null, IShellActions? shell = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(scanner);
        ArgumentNullException.ThrowIfNull(folderPicker);
        _repository = repository;
        _scanner = scanner;
        _folderPicker = folderPicker;
        _time = time ?? TimeProvider.System;
        _activeStore = activeStore;
        _shell = shell;
        _chosenId = activeStore?.ActiveInstallationId;

        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning);
        AddFolderCommand = new RelayCommand(AddFolder, () => !IsScanning);
        CopyPathCommand = new RelayCommand<string>(CopyPath, path => CanUsePathActions && !string.IsNullOrWhiteSpace(path));
        UseSuggestionCommand = new RelayCommand(UseSuggestion, () => _suggestedRoot is not null);

        RefreshInstalled();
    }

    public ObservableCollection<InstalledGameItem> Installed { get; } = [];

    public ObservableCollection<CandidateItem> Found { get; } = [];

    public ObservableCollection<CandidateItem> Rejected { get; } = [];

    public ObservableCollection<string> Warnings { get; } = [];

    public IAsyncRelayCommand ScanCommand { get; }

    public IRelayCommand AddFolderCommand { get; }

    public IRelayCommand UseSuggestionCommand { get; }

    public IRelayCommand<string> CopyPathCommand { get; }

    internal bool CanUsePathActions => _shell is not null;

    public IReadOnlyList<GameProfile> SupportedGames => GameProfiles.All;

    public string SupportedGamesText =>
        "Supported for detection: " + string.Join(", ", GameProfiles.All.Select(p => p.DisplayName))
        + ". Detection only; no game is verified for mod installation yet.";

    public bool HasInstalled => Installed.Count > 0;

    // Design V2 section headings with their counts ("Your games · 2"), or just the name when the section is empty.
    public string YourGamesTitle => Titled("Your games", Installed.Count);

    public string FoundTitle => Titled("Found on this PC", Found.Count);

    public string RejectedTitle => Titled("Found but not usable", Rejected.Count);

    private static string Titled(string name, int count) =>
        count == 0 ? name : string.Create(CultureInfo.CurrentCulture, $"{name} · {count:N0}");

    public bool HasFound => Found.Count > 0;

    public bool HasRejected => Rejected.Count > 0;

    public bool HasWarnings => Warnings.Count > 0;

    public bool HasSuggestion => _suggestedRoot is not null;

    public string SuggestionText => _suggestedRoot is null ? string.Empty : $"Use {_suggestedRoot} instead";

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (SetProperty(ref _isScanning, value))
            {
                ScanCommand.NotifyCanExecuteChanged();
                AddFolderCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string LastScanText
    {
        get => _lastScanText;
        private set => SetProperty(ref _lastScanText, value);
    }

    /// <summary>The chosen game if its folder is present, otherwise the first present game; shown in the shell's game context bar.</summary>
    public string? ActiveGameName => ActiveItem?.Name;

    public KnownInstallation? ActiveInstallation => ActiveItem?.Installation;

    /// <inheritdoc/>
    public event EventHandler? ActiveGameChanged;

    private InstalledGameItem? ActiveItem => Installed.FirstOrDefault(i => i.IsActive);

    /// <summary>Makes another added game the one every page works on. Remembered across restarts.</summary>
    internal void Use(long installationId)
    {
        _chosenId = installationId;
        if (_activeStore is not null)
        {
            _activeStore.ActiveInstallationId = installationId;
        }

        RefreshInstalled();
        StatusMessage = $"Now working on {ActiveGameName}. My Mods, Profiles, Backups, Diagnostics and Frameworks show this game.";
    }

    public async Task ScanAsync()
    {
        IsScanning = true;
        StatusMessage = "Scanning…";
        try
        {
            var known = _repository.ListInstallations();
            var result = await Task.Run(() => _scanner.Scan(GameProfiles.All, known)).ConfigureAwait(true);
            _repository.RecordCandidates(result.NewCandidates.Concat(result.InvalidCandidates));
            Apply(result);

            LastScanText = string.Create(CultureInfo.CurrentCulture, $"Last scan {_time.GetLocalNow():t}.");
            StatusMessage = result.NewCandidates.Count switch
            {
                0 when result.Known.Count == 0 => "No supported games were found. You can add a game folder manually.",
                0 => "No new games found.",
                1 => "Found 1 game. Check the folder and add it if it is correct.",
                var n => $"Found {n} possible installs. Add the one you play.",
            };

            if (result.AmbiguousAdapters.Count > 0)
            {
                StatusMessage += " More than one install was found, so nothing was chosen for you.";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            StatusMessage = $"Scan failed: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }

    public void Add(GameCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var profile = GameProfiles.Find(candidate.AdapterId);
        if (profile is null)
        {
            StatusMessage = "This game is not supported.";
            return;
        }

        // Re-check right before storing: the folder may have changed since the scan.
        var validation = InstallValidator.Validate(profile, candidate.RootPath);
        if (!validation.IsValid)
        {
            StatusMessage = "The folder changed and is no longer valid: " + string.Join(" ", validation.Problems);
            return;
        }

        if (OtherInstallationAt(validation.RootPath, exceptId: null) is { } existing)
        {
            StatusMessage = $"This game folder is already added, as {existing.RootPath}. Nothing was changed.";
            return;
        }

        try
        {
            _repository.AddInstallation(profile, validation.RootPath, candidate.Sources.Count > 0 ? candidate.Sources[0] : DetectionSource.Manual, candidate.BuildId);
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        RemoveFound(validation.RootPath);
        RefreshInstalled();
        StatusMessage = $"Added {profile.DisplayName}.";
    }

    public void ConfirmMove(long installationId, string newRoot)
    {
        var item = Installed.FirstOrDefault(i => i.Installation.Id == installationId);
        var profile = item is null ? null : GameProfiles.Find(item.Installation.AdapterId);
        if (profile is null)
        {
            return;
        }

        var validation = InstallValidator.Validate(profile, newRoot);
        if (!validation.IsValid)
        {
            StatusMessage = "The new folder is not valid any more: " + string.Join(" ", validation.Problems);
            return;
        }

        if (OtherInstallationAt(validation.RootPath, installationId) is { } other)
        {
            StatusMessage = $"That folder is already added, as {other.RootPath}. The folder for {profile.DisplayName} was not changed.";
            return;
        }

        _repository.UpdateRoot(installationId, validation.RootPath);
        RefreshInstalled();
        StatusMessage = $"Updated the folder for {profile.DisplayName}.";
    }

    /// <summary>
    /// Another stored installation that is the same folder on disk, whatever the spelling (BUG-040): two installations
    /// of one folder would each have their own lock and file ownership, and could undo each other's changes.
    /// </summary>
    private KnownInstallation? OtherInstallationAt(string root, long? exceptId) =>
        _repository.ListInstallations().FirstOrDefault(i => i.Id != exceptId && FolderIdentity.IsSameFolder(i.RootPath, root));

    internal void OpenGameFolder(string adapterId, string path)
    {
        if (_shell is null || GameProfiles.Find(adapterId) is not { } profile)
        {
            return;
        }

        try
        {
            var validation = InstallValidator.Validate(profile, path);
            if (!validation.IsValid)
            {
                StatusMessage = "The game folder is no longer available. Scan for games to refresh the library.";
                return;
            }

            _shell.OpenFolder(validation.RootPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            StatusMessage = "Couldn't open the game folder. Check that the drive is available and try again.";
        }
    }

    private void CopyPath(string? path)
    {
        if (_shell is null || string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            _shell.CopyText(path);
            StatusMessage = "Game folder path copied.";
        }
        catch (ExternalException)
        {
            StatusMessage = "Couldn't copy the path. Try again when the clipboard is available.";
        }
    }

    private void AddFolder()
    {
        SetSuggestion(null);
        var folder = _folderPicker.PickFolder("Choose the game's install folder");
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        AddManual(folder);
    }

    public void AddManual(string folder)
    {
        // Every supported game is tried; their required files never overlap, so at most one can match.
        var candidates = GameProfiles.All.Select(p => GameScanner.ValidateManual(p, folder)).ToList();
        if (candidates.FirstOrDefault(c => c.Validation.IsValid) is { } valid)
        {
            Add(valid);
            return;
        }

        var inside = candidates.FirstOrDefault(c => c.Validation.SuggestedRoot is not null);
        SetSuggestion(inside?.Validation.SuggestedRoot);
        StatusMessage = inside is not null
            ? $"That folder is inside a {GameProfiles.Find(inside.AdapterId)?.DisplayName} install, not its main folder. "
                + string.Join(" ", inside.Validation.Problems) + " It looks like a folder inside the game."
            : "That folder is not an install of a supported game (" + string.Join(", ", GameProfiles.All.Select(p => p.DisplayName)) + "). "
                + "Choose the folder that contains the game's project folder, for example the one with b1 (Black Myth: Wukong) or SB (Stellar Blade).";
    }

    private void UseSuggestion()
    {
        var root = _suggestedRoot;
        SetSuggestion(null);
        if (root is not null)
        {
            AddManual(root);
        }
    }

    private void SetSuggestion(string? root)
    {
        _suggestedRoot = root;
        OnPropertyChanged(nameof(HasSuggestion));
        OnPropertyChanged(nameof(SuggestionText));
        UseSuggestionCommand.NotifyCanExecuteChanged();
    }

    private void Apply(ScanResult result)
    {
        Installed.Clear();
        var present = result.Known.Where(k => k.Status == InstallationStatus.Present).Select(k => k.Installation.Id).ToList();
        long? active = _chosenId is { } chosen && present.Contains(chosen) ? chosen : present.Count > 0 ? present[0] : null;
        foreach (var check in result.Known)
        {
            Installed.Add(new InstalledGameItem(this, check.Installation, check.Status, check.Problems, check.NewRootPath,
                check.Installation.Id == active, result.Known.Count > 1));
        }

        Found.Clear();
        foreach (var c in result.NewCandidates)
        {
            Found.Add(new CandidateItem(this, c));
        }

        Rejected.Clear();
        foreach (var c in result.InvalidCandidates)
        {
            Rejected.Add(new CandidateItem(this, c));
        }

        Warnings.Clear();
        foreach (var w in result.Warnings.Distinct())
        {
            Warnings.Add(w);
        }

        RaiseListsChanged();
    }

    private void RefreshInstalled()
    {
        Installed.Clear();
        var rows = _repository.ListInstallations().Select(installation =>
        {
            var profile = GameProfiles.Find(installation.AdapterId);
            var validation = profile is null
                ? new InstallValidation(false, installation.RootPath, ["This game is no longer supported by this build."], null)
                : InstallValidator.Validate(profile, installation.RootPath);
            return (installation, validation);
        }).ToList();

        // The chosen game if it is still added and present; otherwise the first present one.
        var present = rows.Where(r => r.validation.IsValid).Select(r => r.installation.Id).ToList();
        long? active = _chosenId is { } chosen && present.Contains(chosen) ? chosen : present.Count > 0 ? present[0] : null;
        var canChoose = rows.Count > 1;
        foreach (var (installation, validation) in rows)
        {
            Installed.Add(new InstalledGameItem(this, installation,
                validation.IsValid ? InstallationStatus.Present : InstallationStatus.Missing, validation.Problems, null,
                installation.Id == active, canChoose));
        }

        RaiseListsChanged();
    }

    private void RemoveFound(string root)
    {
        foreach (var item in Found.Where(f => string.Equals(Path.TrimEndingDirectorySeparator(f.RootPath), root, StringComparison.OrdinalIgnoreCase)).ToList())
        {
            Found.Remove(item);
        }

        RaiseListsChanged();
    }

    private void RaiseListsChanged()
    {
        OnPropertyChanged(nameof(HasInstalled));
        OnPropertyChanged(nameof(HasFound));
        OnPropertyChanged(nameof(HasRejected));
        OnPropertyChanged(nameof(YourGamesTitle));
        OnPropertyChanged(nameof(FoundTitle));
        OnPropertyChanged(nameof(RejectedTitle));
        OnPropertyChanged(nameof(HasWarnings));
        OnPropertyChanged(nameof(ActiveGameName));
        OnPropertyChanged(nameof(ActiveInstallation));
        ActiveGameChanged?.Invoke(this, EventArgs.Empty);
    }
}
