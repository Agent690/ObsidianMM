using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Games;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>The game the user is working with: the first confirmed install whose folder is present.</summary>
public interface IActiveGame
{
    KnownInstallation? ActiveInstallation { get; }
}

/// <summary>Asks the user for a folder. Abstracted so view models stay testable.</summary>
public interface IFolderPicker
{
    string? PickFolder(string title);
}

public sealed class InstalledGameItem(GamesViewModel owner, KnownInstallation installation, InstallationStatus status, IReadOnlyList<string> problems, string? newRoot)
{
    public KnownInstallation Installation { get; } = installation;

    public string Name => GameProfiles.Find(Installation.AdapterId)?.DisplayName ?? Installation.AdapterId;

    public string RootPath => Installation.RootPath;

    public string SourceText => $"Added from {Installation.Source}" + (Installation.BuildId is null ? string.Empty : $" · build {Installation.BuildId}");

    public InstallationStatus Status { get; } = status;

    public string StatusText => Status switch
    {
        InstallationStatus.Present => "Found",
        InstallationStatus.Moved => "Moved",
        _ => "Missing",
    };

    public string Details => Status switch
    {
        InstallationStatus.Moved => $"The folder is gone, but the game was found at {NewRootPath}. Confirm to update the path.",
        InstallationStatus.Missing => string.Join(" ", problems),
        _ => "Required game files are present. Compatibility has not been verified yet.",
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

    public string SourcesText =>
        "Found by " + string.Join(" and ", Candidate.Sources) + (Candidate.BuildId is null ? string.Empty : $" · build {Candidate.BuildId}");

    public string ProblemsText => string.Join(" ", Candidate.Validation.Problems);

    public IRelayCommand AddCommand { get; } = new RelayCommand(() => owner.Add(candidate));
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
    private bool _isScanning;
    private string _statusMessage = string.Empty;
    private string _lastScanText = "Not scanned yet. Scanning only reads Steam and Epic launcher files for supported games.";
    private string? _suggestedRoot;

    public GamesViewModel(IGameRepository repository, GameScanner scanner, IFolderPicker folderPicker, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(scanner);
        ArgumentNullException.ThrowIfNull(folderPicker);
        _repository = repository;
        _scanner = scanner;
        _folderPicker = folderPicker;
        _time = time ?? TimeProvider.System;

        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning);
        AddFolderCommand = new RelayCommand(AddFolder, () => !IsScanning);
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

    public IReadOnlyList<GameProfile> SupportedGames => GameProfiles.All;

    public string SupportedGamesText =>
        "Supported for detection: " + string.Join(", ", GameProfiles.All.Select(p => p.DisplayName))
        + ". Detection only; no game is verified for mod installation yet.";

    public bool HasInstalled => Installed.Count > 0;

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

    /// <summary>The first game whose folder is present; shown in the shell's game context bar.</summary>
    public string? ActiveGameName => Installed.FirstOrDefault(i => i.Status == InstallationStatus.Present)?.Name;

    public KnownInstallation? ActiveInstallation => Installed.FirstOrDefault(i => i.Status == InstallationStatus.Present)?.Installation;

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

        _repository.UpdateRoot(installationId, validation.RootPath);
        RefreshInstalled();
        StatusMessage = $"Updated the folder for {profile.DisplayName}.";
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
        // One supported game today; with more games the user picks which one first.
        var candidate = GameScanner.ValidateManual(GameProfiles.BlackMythWukong, folder);
        if (candidate.Validation.IsValid)
        {
            Add(candidate);
            return;
        }

        SetSuggestion(candidate.Validation.SuggestedRoot);
        StatusMessage = "That folder is not a Black Myth: Wukong install. " + string.Join(" ", candidate.Validation.Problems)
            + (candidate.Validation.SuggestedRoot is null ? string.Empty : " It looks like a folder inside the game.");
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
        foreach (var check in result.Known)
        {
            Installed.Add(new InstalledGameItem(this, check.Installation, check.Status, check.Problems, check.NewRootPath));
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
        foreach (var installation in _repository.ListInstallations())
        {
            var profile = GameProfiles.Find(installation.AdapterId);
            var validation = profile is null
                ? new InstallValidation(false, installation.RootPath, ["This game is no longer supported by this build."], null)
                : InstallValidator.Validate(profile, installation.RootPath);
            Installed.Add(new InstalledGameItem(this, installation,
                validation.IsValid ? InstallationStatus.Present : InstallationStatus.Missing, validation.Problems, null));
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
        OnPropertyChanged(nameof(HasWarnings));
        OnPropertyChanged(nameof(ActiveGameName));
    }
}
