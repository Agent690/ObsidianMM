using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Deployment;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Asks for a file name to save to. Abstracted so view models stay testable.</summary>
public interface ISaveFilePicker
{
    string? PickSaveFile(string title, string filter, string suggestedName);
}

public sealed class ProfileRow
{
    public ProfileRow(ModProfile profile, ProfilesViewModel owner)
    {
        Profile = profile;
        SwitchCommand = new AsyncRelayCommand(() => owner.SwitchToAsync(profile.Id), () => !profile.IsActive && owner.CanChangeLaunchState);
        DeleteCommand = new RelayCommand(() => owner.RequestDelete(this), () => !profile.IsActive);
        ExportCommand = new RelayCommand(() => owner.Export(this));
    }

    public ModProfile Profile { get; }

    public string Name => Profile.Name;

    public string ModCountText => string.Create(CultureInfo.CurrentCulture, $"{Profile.EnabledCount} of {Profile.ModCount} mod(s) enabled");

    public string Details => ModCountText
        + (IsTest ? " · Test profile" : string.Empty)
        + (IsActive ? " · Active profile" : string.Empty);

    public bool IsActive => Profile.IsActive;

    public bool IsTest => Profile.IsTest;

    public IAsyncRelayCommand SwitchCommand { get; }

    public IRelayCommand DeleteCommand { get; }

    public IRelayCommand ExportCommand { get; }
}

public sealed record ModChoice(long ModId, string Name)
{
    public override string ToString() => Name;
}

public sealed class RelationRow(ModRelation relation, string text, ProfilesViewModel owner)
{
    public ModRelation Relation { get; } = relation;

    public string Text { get; } = text;

    public IRelayCommand RemoveCommand { get; } = new RelayCommand(() => owner.RemoveRelation(relation), () => owner.CanChangeLaunchState);
}

/// <summary>
/// Profiles page (Phase 16): several setups per game, test profiles, Last Known Good, declared relationships between mods,
/// and profile metadata export/import. Every change to the game folder is a previewed plan on My Mods.
/// </summary>
public sealed class ProfilesViewModel : ObservableObject
{
    private readonly IActiveGame _activeGame;
    private readonly IProfileStore _profiles;
    private readonly IModRelationStore _relations;
    private readonly IProfileTransfer _transfer;
    private readonly IModLifecycle _lifecycle;
    private readonly IModRepository _mods;
    private readonly MyModsViewModel _myMods;
    private readonly IFilePicker _openPicker;
    private readonly ISaveFilePicker _savePicker;
    private string _newName = string.Empty;
    private string _status = string.Empty;
    private string _lastKnownGoodText = string.Empty;
    private string _returnText = string.Empty;
    private long? _returnProfileId;
    private string? _activeProfileName;
    private ProfileRow? _pendingDelete;
    private ModChoice? _relationFrom;
    private ModChoice? _relationTo;
    private bool _relationConflicts;

    public ProfilesViewModel(IActiveGame activeGame, IProfileStore profiles, IModRelationStore relations, IProfileTransfer transfer, IModLifecycle lifecycle,
        IModRepository mods, MyModsViewModel myMods, IFilePicker openPicker, ISaveFilePicker savePicker)
    {
        ArgumentNullException.ThrowIfNull(activeGame);
        ArgumentNullException.ThrowIfNull(myMods);
        _activeGame = activeGame;
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _relations = relations ?? throw new ArgumentNullException(nameof(relations));
        _transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));
        _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
        _mods = mods ?? throw new ArgumentNullException(nameof(mods));
        _myMods = myMods;
        _openPicker = openPicker ?? throw new ArgumentNullException(nameof(openPicker));
        _savePicker = savePicker ?? throw new ArgumentNullException(nameof(savePicker));

        ConfirmDeleteCommand = new RelayCommand(Delete, () => HasPendingDelete);
        CancelDeleteCommand = new RelayCommand(ClearDelete);
        CreateCommand = new RelayCommand(() => Create(isTest: false), () => HasGame);
        CreateTestCommand = new RelayCommand(() => Create(isTest: true), () => HasGame);
        ReturnCommand = new AsyncRelayCommand(() => SwitchToAsync(_returnProfileId!.Value), () => _returnProfileId is not null && CanChangeLaunchState);
        MarkGoodCommand = new RelayCommand(MarkLastKnownGood, () => HasGame);
        RestoreGoodCommand = new AsyncRelayCommand(RestoreLastKnownGoodAsync, () => HasGame && CanChangeLaunchState);
        ImportCommand = new RelayCommand(Import, () => HasGame);
        AddRelationCommand = new RelayCommand(AddRelation, () => _relationFrom is not null && _relationTo is not null && CanChangeLaunchState);

        myMods.Context.BusyChanged += (_, _) => RaiseLaunchStateCommands();
        myMods.Installed.InstalledRefreshed += (_, _) => Refresh();
        activeGame.ActiveGameChanged += (_, _) => Refresh();

        Refresh();
    }

    /// <summary>A plan was prepared on My Mods; the shell shows it there.</summary>
    public event EventHandler? ShowMyMods;

    public ObservableCollection<ProfileRow> Profiles { get; } = [];

    /// <summary>Original Glass look: the Profiles heading carries the real number of profiles.</summary>
    public string ProfilesTitle => Profiles.Count == 0
        ? "Profiles"
        : string.Create(CultureInfo.CurrentCulture, $"Profiles · {Profiles.Count:N0}");

    public ObservableCollection<RelationRow> Relations { get; } = [];

    public ObservableCollection<ModChoice> ModChoices { get; } = [];

    public ObservableCollection<string> ImportLines { get; } = [];

    public bool HasGame => _activeGame.ActiveInstallation is not null;

    internal bool CanChangeLaunchState => !_myMods.Context.IsBusy;

    public bool HasRelations => Relations.Count > 0;

    public bool HasImportLines => ImportLines.Count > 0;

    public string NewName
    {
        get => _newName;
        set => SetProperty(ref _newName, value);
    }

    public string StatusText
    {
        get => _status;
        private set
        {
            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    public bool HasStatus => StatusText.Length > 0;

    public string LastKnownGoodText
    {
        get => _lastKnownGoodText;
        private set => SetProperty(ref _lastKnownGoodText, value);
    }

    public string ReturnText
    {
        get => _returnText;
        private set => SetProperty(ref _returnText, value);
    }

    public bool InTestProfile => _returnProfileId is not null;

    /// <summary>Name of the active profile of the active game, or null without a game.</summary>
    public string? ActiveProfileName
    {
        get => _activeProfileName;
        private set => SetProperty(ref _activeProfileName, value);
    }

    public ModChoice? RelationFrom
    {
        get => _relationFrom;
        set
        {
            if (SetProperty(ref _relationFrom, value))
            {
                AddRelationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public ModChoice? RelationTo
    {
        get => _relationTo;
        set
        {
            if (SetProperty(ref _relationTo, value))
            {
                AddRelationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>False: "needs"; true: "conflicts with".</summary>
    public bool RelationConflicts
    {
        get => _relationConflicts;
        set
        {
            if (SetProperty(ref _relationConflicts, value))
            {
                OnPropertyChanged(nameof(RelationNeeds));
            }
        }
    }

    public bool RelationNeeds
    {
        get => !_relationConflicts;
        set => RelationConflicts = !value;
    }

    public bool HasPendingDelete => _pendingDelete is not null;

    public string DeletePrompt => _pendingDelete is { } row
        ? $"Delete the profile “{row.Name}”? Its mod choices and load order will be lost. Installed mods stay installed."
        : string.Empty;

    public IRelayCommand ConfirmDeleteCommand { get; }

    public IRelayCommand CancelDeleteCommand { get; }

    public IRelayCommand CreateCommand { get; }

    public IRelayCommand CreateTestCommand { get; }

    public IAsyncRelayCommand ReturnCommand { get; }

    public IRelayCommand MarkGoodCommand { get; }

    public IAsyncRelayCommand RestoreGoodCommand { get; }

    public IRelayCommand ImportCommand { get; }

    public IRelayCommand AddRelationCommand { get; }

    public void Refresh()
    {
        ClearDelete();
        Profiles.Clear();
        Relations.Clear();
        ModChoices.Clear();
        _returnProfileId = null;
        ReturnText = string.Empty;
        var installation = _activeGame.ActiveInstallation;
        if (installation is not null)
        {
            var all = _profiles.List(installation.Id);
            foreach (var profile in all)
            {
                Profiles.Add(new ProfileRow(profile, this));
            }

            var active = all.Single(p => p.IsActive);
            ActiveProfileName = active.Name + (active.IsTest ? " (test)" : string.Empty);
            if (active.IsTest && active.ReturnProfileId is { } back && all.FirstOrDefault(p => p.Id == back) is { } returnTo)
            {
                _returnProfileId = back;
                ReturnText = $"You are trying out the test profile \"{active.Name}\". Go back to \"{returnTo.Name}\" when you are done.";
            }

            var installed = _mods.ListInstalled(installation.Id).Where(m => m.Name != GameVerificationService.ProbeModName).ToList();
            var names = installed.GroupBy(m => m.ModId).ToDictionary(g => g.Key, g => g.First().Name);
            foreach (var (id, name) in names.OrderBy(kv => kv.Value, StringComparer.CurrentCultureIgnoreCase))
            {
                ModChoices.Add(new ModChoice(id, name));
            }

            foreach (var relation in _relations.List(installation.Id))
            {
                var from = names.GetValueOrDefault(relation.ModId, "(not installed)");
                var to = names.GetValueOrDefault(relation.OtherModId, "(not installed)");
                Relations.Add(new RelationRow(relation, relation.Kind == ModRelationKind.Requires ? $"{from} needs {to}" : $"{from} conflicts with {to}", this));
            }

            LastKnownGoodText = _profiles.GetLastKnownGood(installation.Id) is { } good
                ? string.Create(CultureInfo.CurrentCulture,
                    $"Last Known Good: \"{good.Label}\", confirmed {good.ConfirmedUtc.ToLocalTime():g}, {good.Mods.Count(m => m.Enabled)} mod(s) enabled.")
                : "No Last Known Good setup yet. When everything works in game, mark it here so you can always go back to it.";
        }
        else
        {
            ActiveProfileName = null;
            LastKnownGoodText = "Choose a game on the Games page first.";
        }

        OnPropertyChanged(nameof(HasGame));
        OnPropertyChanged(nameof(ProfilesTitle));
        OnPropertyChanged(nameof(InTestProfile));
        OnPropertyChanged(nameof(HasRelations));
        CreateCommand.NotifyCanExecuteChanged();
        CreateTestCommand.NotifyCanExecuteChanged();
        ReturnCommand.NotifyCanExecuteChanged();
        MarkGoodCommand.NotifyCanExecuteChanged();
        RestoreGoodCommand.NotifyCanExecuteChanged();
        ImportCommand.NotifyCanExecuteChanged();
    }

    private void RaiseLaunchStateCommands()
    {
        AddRelationCommand.NotifyCanExecuteChanged();
        ReturnCommand.NotifyCanExecuteChanged();
        RestoreGoodCommand.NotifyCanExecuteChanged();
        foreach (var row in Profiles)
        {
            row.SwitchCommand.NotifyCanExecuteChanged();
        }

        foreach (var row in Relations)
        {
            row.RemoveCommand.NotifyCanExecuteChanged();
        }
    }

    // ───────────────────────────── Profiles ─────────────────────────────

    private void Create(bool isTest)
    {
        var installation = _activeGame.ActiveInstallation;
        if (installation is null)
        {
            return;
        }

        var name = NewName.Trim().Length > 0 ? NewName : (isTest ? "Test" : "New profile");
        try
        {
            var created = _profiles.Create(installation.Id, name, isTest, copyActive: true);
            NewName = string.Empty;
            StatusText = $"Created \"{created.Name}\" as a copy of the current setup. Nothing in the game changed. Switch to it to try it.";
        }
        catch (InvalidOperationException ex)
        {
            StatusText = ex.Message;
        }

        Refresh();
    }

    internal async Task SwitchToAsync(long profileId)
    {
        if (!CanChangeLaunchState)
        {
            return;
        }

        await _myMods.Installed.PlanAsync(g => _lifecycle.PlanProfileSwitchAsync(g, profileId, CancellationToken.None)).ConfigureAwait(true);
        StatusText = "The switch is shown on My Mods: review it and apply it there.";
        ShowMyMods?.Invoke(this, EventArgs.Empty);
    }

    internal void RequestDelete(ProfileRow row)
    {
        if (!row.IsActive && Profiles.Contains(row))
        {
            SetPendingDelete(row);
        }
    }

    private void ClearDelete() => SetPendingDelete(null);

    private void SetPendingDelete(ProfileRow? row)
    {
        if (SetProperty(ref _pendingDelete, row, nameof(HasPendingDelete)))
        {
            OnPropertyChanged(nameof(DeletePrompt));
            ConfirmDeleteCommand.NotifyCanExecuteChanged();
        }
    }

    private void Delete()
    {
        if (_pendingDelete is not { } row || row.Profile.InstallationId != _activeGame.ActiveInstallation?.Id)
        {
            return;
        }

        ClearDelete();
        try
        {
            _profiles.Delete(row.Profile.Id);
            StatusText = $"Deleted the profile \"{row.Name}\". Its mods stay installed.";
        }
        catch (InvalidOperationException)
        {
            StatusText = "Couldn't delete the profile. It may be active or already gone. Check the profile list and try again.";
        }

        Refresh();
    }

    // ───────────────────────────── Last Known Good ─────────────────────────────

    private void MarkLastKnownGood()
    {
        var installation = _activeGame.ActiveInstallation;
        if (installation is null)
        {
            return;
        }

        var active = _profiles.GetActive(installation.Id);
        var point = _profiles.MarkLastKnownGood(installation.Id, active.Name);
        StatusText = string.Create(CultureInfo.CurrentCulture,
            $"Marked as Last Known Good: {point.Mods.Count(m => m.Enabled)} enabled mod(s) in \"{active.Name}\". You confirmed this works in game.");
        Refresh();
    }

    private async Task RestoreLastKnownGoodAsync()
    {
        if (!CanChangeLaunchState)
        {
            return;
        }

        await _myMods.Installed.PlanAsync(g => _lifecycle.PlanLastKnownGoodAsync(g, CancellationToken.None)).ConfigureAwait(true);
        ShowMyMods?.Invoke(this, EventArgs.Empty);
    }

    // ───────────────────────────── Relationships ─────────────────────────────

    private void AddRelation()
    {
        var installation = _activeGame.ActiveInstallation;
        if (!CanChangeLaunchState || installation is null || _relationFrom is null || _relationTo is null)
        {
            return;
        }

        try
        {
            _relations.Add(installation.Id, _relationFrom.ModId, _relationTo.ModId, RelationConflicts ? ModRelationKind.Incompatible : ModRelationKind.Requires);
            StatusText = RelationConflicts
                ? $"Recorded: {_relationFrom.Name} conflicts with {_relationTo.Name}. They will not be enabled together."
                : $"Recorded: {_relationFrom.Name} needs {_relationTo.Name}. It is enabled after it and disabled before it.";
        }
        catch (InvalidOperationException ex)
        {
            StatusText = ex.Message;
        }

        Refresh();
    }

    internal void RemoveRelation(ModRelation relation)
    {
        if (CanChangeLaunchState && _activeGame.ActiveInstallation is { } installation)
        {
            _relations.Remove(installation.Id, relation.ModId, relation.OtherModId, relation.Kind);
            StatusText = "Removed the relationship.";
            Refresh();
        }
    }

    // ───────────────────────────── Export and import ─────────────────────────────

    internal void Export(ProfileRow row)
    {
        var installation = _activeGame.ActiveInstallation;
        if (installation is null)
        {
            return;
        }

        var safeName = new string(row.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        var path = _savePicker.PickSaveFile("Export profile", "ObsidianMM profile (*.json)|*.json", safeName + ".obsidianmm-profile.json");
        if (path is null)
        {
            return;
        }

        try
        {
            File.WriteAllText(path, _transfer.Export(installation.Id, installation.AdapterId, row.Profile.Id), new UTF8Encoding(false));
            StatusText = $"Exported \"{row.Name}\" to {path}. It lists mods and versions only: no archives, no files from your PC.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ProfileManifestException)
        {
            StatusText = "Export failed: " + ex.Message;
        }
    }

    private void Import()
    {
        var installation = _activeGame.ActiveInstallation;
        var path = _openPicker.PickFile("Import profile", "ObsidianMM profile (*.json)|*.json");
        if (installation is null || path is null)
        {
            return;
        }

        ImportLines.Clear();
        try
        {
            var info = new FileInfo(path);
            if (info.Length > ProfileManifests.MaxBytes)
            {
                throw new ProfileManifestException("The file is too large for a profile (over 1 MB).");
            }

            var result = _transfer.Import(installation.Id, installation.AdapterId, File.ReadAllText(path));
            StatusText = string.Create(CultureInfo.CurrentCulture,
                $"Imported as \"{result.Profile.Name}\": {result.Matched} mod(s) found here, {result.Missing.Count} missing. The active profile and game files are unchanged. Switch to the new profile to preview its mod changes.");
            foreach (var missing in result.Missing)
            {
                ImportLines.Add($"Missing: {missing.Name}{(missing.VersionLabel is { } v ? " " + v : string.Empty)}{(missing.NexusPage is { } page ? " — " + page : string.Empty)}");
            }

            foreach (var note in result.Notes)
            {
                ImportLines.Add(note);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ProfileManifestException or InvalidOperationException)
        {
            StatusText = "Not imported: " + ex.Message;
        }

        OnPropertyChanged(nameof(HasImportLines));
        Refresh();
    }
}
