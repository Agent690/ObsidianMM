using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using ObsidianMM.Core;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Text;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Controls;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Launching the game and opening folders, abstracted so view models stay testable.</summary>
public interface IShellActions
{
    /// <summary>Starts the game; returns an error message, or null when it was started.</summary>
    string? LaunchGame(KnownInstallation installation, GameProfile profile);

    void OpenFolder(string path);

    void CopyText(string text);
}

public sealed class FindingRow
{
    public FindingRow(DoctorFinding finding, DiagnosticsViewModel owner)
    {
        Finding = finding;
        ActCommand = new RelayCommand(() => owner.Act(finding), () => finding.Action != FindingAction.None);
    }

    public DoctorFinding Finding { get; }

    public string Severity => Finding.Severity switch
    {
        FindingSeverity.Blocker => "Blocks launch",
        FindingSeverity.Warning => "Warning",
        _ => "Note",
    };

    public bool IsBlocker => Finding.Severity == FindingSeverity.Blocker;

    public bool IsWarning => Finding.Severity == FindingSeverity.Warning;

    public StatusKind Kind => IsBlocker ? StatusKind.Error : IsWarning ? StatusKind.Warning : StatusKind.Neutral;

    public string Title => Finding.Title;

    public string Explanation => Finding.Explanation;

    public IReadOnlyList<string> Evidence => Finding.Evidence;

    public bool HasEvidence => Finding.Evidence.Count > 0;

    public string? ActionText => Finding.ActionText;

    public bool HasActionText => !string.IsNullOrEmpty(Finding.ActionText);

    public string ActLabel => Finding.Action switch
    {
        FindingAction.CheckFiles => "Check files",
        FindingAction.RunVerification => "Open the verification check",
        FindingAction.OpenProfiles => "Open Profiles",
        FindingAction.OpenDownloads => "Open Downloads",
        FindingAction.OpenBackups => "Open Backups",
        FindingAction.OpenFrameworks => "Open Frameworks",
        _ => "Open My Mods",
    };

    public bool CanAct => Finding.Action != FindingAction.None;

    public IRelayCommand ActCommand { get; }
}

public sealed record FindingGroup(string Label, StatusKind Kind, IReadOnlyList<FindingRow> Rows);

public sealed record StorageRow(string Name, string Size, string Explanation);

/// <summary>
/// Diagnostics page (Phase 17): Mod Doctor findings with evidence and actions (no score), pre-launch checks and launch,
/// the storage manager, the redacted local log and a redacted report for sharing by hand. Nothing is sent anywhere.
/// </summary>
public sealed class DiagnosticsViewModel : ObservableObject
{
    private readonly IActiveGame _activeGame;
    private readonly MyModsViewModel _myMods;
    private readonly IModDoctor _doctor;
    private readonly IGameRunningProbe _probe;
    private readonly IShellActions _shell;
    private readonly IStorageManager _storage;
    private readonly IAppLog _log;
    private readonly ISaveFilePicker _savePicker;
    private readonly Func<string, GameProfile?> _findProfile;
    private readonly ISaveBackups? _saves;
    private readonly Func<long, RecoveryReport>? _recover;
    private DoctorReport? _report;
    private StorageReport? _storageReport;
    private string _summary = "Not checked yet.";
    private string _launchStatus = string.Empty;
    private string _storageStatus = string.Empty;
    private string _logText = string.Empty;
    private string _exportStatus = string.Empty;
    private bool _reviewingCleanup;
    private bool _busy;

    public DiagnosticsViewModel(IActiveGame activeGame, MyModsViewModel myMods, IModDoctor doctor, IGameRunningProbe probe, IShellActions shell,
        IStorageManager storage, IAppLog log, ISaveFilePicker savePicker, Func<string, GameProfile?> findProfile, ISaveBackups? saves = null,
        string? startupText = null, Func<long, RecoveryReport>? recover = null)
    {
        _activeGame = activeGame ?? throw new ArgumentNullException(nameof(activeGame));
        _myMods = myMods ?? throw new ArgumentNullException(nameof(myMods));
        _doctor = doctor ?? throw new ArgumentNullException(nameof(doctor));
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _savePicker = savePicker ?? throw new ArgumentNullException(nameof(savePicker));
        _findProfile = findProfile ?? throw new ArgumentNullException(nameof(findProfile));
        _saves = saves;
        _recover = recover;
        StartupText = startupText ?? string.Empty;

        RunChecksCommand = new AsyncRelayCommand(RunChecksAsync, () => HasGame && !_busy);
        LaunchCommand = new AsyncRelayCommand(CheckAndLaunchAsync, () => HasGame && !_busy);
        RetryRecoveryCommand = new AsyncRelayCommand(RetryRecoveryAsync, () => _recover is not null && HasGame && !_busy);
        MeasureStorageCommand = new AsyncRelayCommand(MeasureStorageAsync, () => !_busy);
        ReviewCleanupCommand = new RelayCommand(() => ReviewingCleanup = true, () => _storageReport is { UnusedArchives.Count: > 0 });
        CancelCleanupCommand = new RelayCommand(() => ReviewingCleanup = false);
        RemoveUnusedCommand = new AsyncRelayCommand(RemoveUnusedAsync, () => _reviewingCleanup && !_busy);
        RefreshLogCommand = new RelayCommand(RefreshLog);
        OpenLogFolderCommand = new RelayCommand(() => _shell.OpenFolder(_log.Folder), () => _log.Folder.Length > 0);
        ExportReportCommand = new AsyncRelayCommand(ExportReportAsync, () => !_busy);

        activeGame.ActiveGameChanged += (_, _) =>
        {
            _report = null;
            Findings.Clear();
            OnPropertyChanged(nameof(FindingGroups));
            OnPropertyChanged(nameof(DoctorTitle));
            Summary = "Not checked yet.";
            RaiseCommands();
        };

        RefreshLog();
    }

    /// <summary>A finding's action needs another page.</summary>
    public event EventHandler<PageKey>? NavigateRequested;

    public ObservableCollection<FindingRow> Findings { get; } = [];

    public IReadOnlyList<FindingGroup> FindingGroups => Findings.OrderBy(row => row.Finding.Severity)
        .GroupBy(row => row.Finding.Severity)
        .Select(group => new FindingGroup(group.First().Severity, group.First().Kind, group.ToList()))
        .ToList();

    public ObservableCollection<string> LaunchLines { get; } = [];

    /// <summary>Original Glass kit (13_Diagnostics.png): the Mod Doctor heading carries the real number of findings.</summary>
    public string DoctorTitle => Findings.Count switch
    {
        0 => "Mod Doctor",
        1 => "Mod Doctor · 1 finding",
        _ => string.Create(CultureInfo.CurrentCulture, $"Mod Doctor · {Findings.Count:N0} findings"),
    };

    public ObservableCollection<StorageRow> StorageRows { get; } = [];

    public ObservableCollection<string> UnusedLines { get; } = [];

    public bool HasGame => _activeGame.ActiveInstallation is not null;

    public string StartupText { get; private set; }

    public string Summary
    {
        get => _summary;
        private set
        {
            // Every change of the report also sets the summary, so HasReport is announced here.
            SetProperty(ref _summary, value);
            OnPropertyChanged(nameof(HasReport));
        }
    }

    /// <summary>True once Mod Doctor has run for the active game and its findings are current.</summary>
    public bool HasReport => _report is not null;

    public string LaunchStatus
    {
        get => _launchStatus;
        private set
        {
            if (SetProperty(ref _launchStatus, value))
            {
                OnPropertyChanged(nameof(HasLaunchStatus));
            }
        }
    }

    /// <summary>The status line takes space only once there is something to say (BUG-023).</summary>
    public bool HasLaunchStatus => !string.IsNullOrEmpty(_launchStatus);

    public string StorageStatus
    {
        get => _storageStatus;
        private set => SetProperty(ref _storageStatus, value);
    }

    public string LogText
    {
        get => _logText;
        private set => SetProperty(ref _logText, value);
    }

    public string ExportStatus
    {
        get => _exportStatus;
        private set => SetProperty(ref _exportStatus, value);
    }

    public bool ReviewingCleanup
    {
        get => _reviewingCleanup;
        private set
        {
            if (SetProperty(ref _reviewingCleanup, value))
            {
                RemoveUnusedCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool HasStorage => StorageRows.Count > 0;

    public bool HasLaunchLines => LaunchLines.Count > 0;

    public string RemoveText => _storageReport is null
        ? string.Empty
        : string.Create(CultureInfo.CurrentCulture, $"Remove these {_storageReport.UnusedArchives.Count} archive(s) and free {ByteSize.Format(_storageReport.UnusedBytes)}");

    public bool BackupBeforeLaunch
    {
        get => _saves?.BackupBeforeLaunch == true;
        set
        {
            if (_saves is not null && _saves.BackupBeforeLaunch != value)
            {
                _saves.BackupBeforeLaunch = value;
                OnPropertyChanged();
            }
        }
    }

    public bool CanBackUpSaves => _saves is not null;

    public IAsyncRelayCommand RunChecksCommand { get; }

    public IAsyncRelayCommand LaunchCommand { get; }

    public IAsyncRelayCommand RetryRecoveryCommand { get; }

    public IAsyncRelayCommand MeasureStorageCommand { get; }

    public IRelayCommand ReviewCleanupCommand { get; }

    public IRelayCommand CancelCleanupCommand { get; }

    public IAsyncRelayCommand RemoveUnusedCommand { get; }

    public IRelayCommand RefreshLogCommand { get; }

    public IRelayCommand OpenLogFolderCommand { get; }

    public IAsyncRelayCommand ExportReportCommand { get; }

    private async Task RetryRecoveryAsync()
    {
        if (_recover is null || _activeGame.ActiveInstallation is not { } installation)
        {
            return;
        }

        SetBusy(true);
        try
        {
            var report = await Task.Run(() => _recover(installation.Id)).ConfigureAwait(true);
            StartupText = report.NeedsAttention ? string.Join(" ", report.Problems)
                : report.RolledBack + report.RolledForward > 0
                    ? $"Recovery finished for this game. {report.RolledBack} change(s) undone, {report.RolledForward} finalized."
                    : "No pending deployment recovery was found for this game.";
            _report = null;
            Findings.Clear();
            OnPropertyChanged(nameof(FindingGroups));
            OnPropertyChanged(nameof(DoctorTitle));
            Summary = "Run checks to refresh the findings for this game.";
        }
        catch (Exception ex) when (ex is SqliteException or DatabaseDamagedException)
        {
            _log.Error("recovery", "The recovery retry encountered a database error.", ex);
            StartupText = "Recovery could not be retried because the database had an error. Your backups were kept. Recovery may still be pending.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DeploymentRefusedException)
        {
            StartupText = "Recovery could not be retried. " + ex.Message;
        }
        finally
        {
            OnPropertyChanged(nameof(StartupText));
            SetBusy(false);
        }
    }

    // ───────────────────────────── Mod Doctor ─────────────────────────────

    public async Task RunChecksAsync()
    {
        if (_myMods.Installed.CurrentLifecycleGame is not { } game || _activeGame.ActiveInstallation is not { } installation)
        {
            return;
        }

        SetBusy(true);
        try
        {
            var report = await _doctor.ExamineAsync(game, installation, _myMods.Installed.CurrentVerification, CancellationToken.None).ConfigureAwait(true);
            ShowReport(report);
            _log.Info("doctor", Summary + " " + string.Join("; ", report.Findings.Select(f => $"{f.Severity}: {f.Title}")));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ShowReport(DoctorReport report)
    {
        _report = report;
        Findings.Clear();
        foreach (var finding in report.Findings)
        {
            Findings.Add(new FindingRow(finding, this));
        }

        OnPropertyChanged(nameof(FindingGroups));
        OnPropertyChanged(nameof(DoctorTitle));
        var blockers = report.Findings.Count(f => f.Severity == FindingSeverity.Blocker);
        var warnings = report.Findings.Count(f => f.Severity == FindingSeverity.Warning);
        var notes = report.Findings.Count - blockers - warnings;
        Summary = string.Create(CultureInfo.CurrentCulture, $"Checked {report.CheckedUtc.ToLocalTime():t}: ")
            + (blockers == 0 ? "nothing blocks launching" : $"{blockers} problem(s) block launching")
            + string.Create(CultureInfo.CurrentCulture, $", {warnings} warning(s), {notes} note(s).");
    }

    internal void Act(DoctorFinding finding)
    {
        switch (finding.Action)
        {
            case FindingAction.CheckFiles:
                NavigateRequested?.Invoke(this, PageKey.MyMods);
                _myMods.Installed.CheckFilesCommand.Execute(null);
                break;
            case FindingAction.RunVerification:
                NavigateRequested?.Invoke(this, PageKey.MyMods);
                if (_myMods.Verification.PreviewVerificationCommand.CanExecute(null))
                {
                    _myMods.Verification.PreviewVerificationCommand.Execute(null);
                }

                break;
            case FindingAction.OpenProfiles:
                NavigateRequested?.Invoke(this, PageKey.Profiles);
                break;
            case FindingAction.OpenDownloads:
                NavigateRequested?.Invoke(this, PageKey.Downloads);
                break;
            case FindingAction.OpenBackups:
                NavigateRequested?.Invoke(this, PageKey.Backups);
                break;
            case FindingAction.OpenFrameworks:
                NavigateRequested?.Invoke(this, PageKey.Frameworks);
                break;
            case FindingAction.OpenMyMods:
                NavigateRequested?.Invoke(this, PageKey.MyMods);
                break;
            default:
                break;
        }
    }

    // ───────────────────────────── Pre-launch checks and launch ─────────────────────────────

    private async Task CheckAndLaunchAsync()
    {
        var installation = _activeGame.ActiveInstallation;
        if (installation is null || _findProfile(installation.AdapterId) is not { } profile)
        {
            return;
        }

        LaunchLines.Clear();
        await RunChecksAsync().ConfigureAwait(true);
        if (_report is not { } report)
        {
            return;
        }

        var result = PreLaunch.Evaluate(report, _probe.IsRunning(installation.RootPath));
        foreach (var blocker in result.Blockers)
        {
            LaunchLines.Add("Blocked: " + blocker);
        }

        foreach (var warning in result.Warnings)
        {
            LaunchLines.Add("Warning: " + warning);
        }

        OnPropertyChanged(nameof(HasLaunchLines));
        if (!result.CanLaunch)
        {
            LaunchStatus = "Not launched. Fix what blocks launching (see the findings below), then try again.";
            _log.Warn("launch", LaunchStatus + " " + string.Join("; ", result.Blockers));
            return;
        }

        SetBusy(true);
        try
        {
            if (BackupBeforeLaunch && _saves is not null && _saves.Roots(installation).Any(r => r.Exists))
            {
                try
                {
                    var snapshot = await _saves.CreateAsync(installation, "Before launch", SnapshotKind.BeforeLaunch, CancellationToken.None).ConfigureAwait(true);
                    LaunchLines.Add(string.Create(CultureInfo.CurrentCulture, $"Saves backed up first: {snapshot.FileCount} file(s), verified."));
                    if (ReferenceEquals(_report, report))
                    {
                        var findings = report.Findings
                            .Where(f => f is not { Id: ModDoctor.SaveBackupFindingId, Severity: FindingSeverity.Info })
                            .ToList();
                        if (findings.Count != report.Findings.Count)
                        {
                            ShowReport(report with { Findings = findings });
                        }
                    }
                }
                catch (SaveBackupException ex)
                {
                    LaunchStatus = "Not launched, because the saves could not be backed up first: " + ex.Message + " Turn off \"Back up saves before launch\" to launch anyway.";
                    _log.Warn("launch", LaunchStatus);
                    return;
                }
            }

            var error = _shell.LaunchGame(installation, profile);
            LaunchStatus = error ?? (result.Warnings.Count == 0
                ? "Checks passed. The game is starting."
                : "Checks passed with warnings. The game is starting.");
            _log.Write(error is null ? LogLevel.Info : LogLevel.Error, "launch", LaunchStatus);
        }
        finally
        {
            OnPropertyChanged(nameof(HasLaunchLines));
            SetBusy(false);
        }
    }

    // ───────────────────────────── Storage ─────────────────────────────

    private async Task MeasureStorageAsync()
    {
        SetBusy(true);
        try
        {
            _storageReport = await _storage.MeasureAsync(CancellationToken.None).ConfigureAwait(true);
            StorageRows.Clear();
            foreach (var category in _storageReport.Categories)
            {
                StorageRows.Add(new StorageRow(category.Name, ByteSize.Format(category.Bytes) + string.Create(CultureInfo.CurrentCulture, $" · {category.Files} file(s)"), category.Explanation));
            }

            UnusedLines.Clear();
            foreach (var archive in _storageReport.UnusedArchives)
            {
                UnusedLines.Add(string.Create(CultureInfo.CurrentCulture, $"{archive.OriginalFileName} · {ByteSize.Format(archive.SizeBytes)} · added {archive.ImportedUtc.ToLocalTime():d}"));
            }

            StorageStatus = string.Create(CultureInfo.CurrentCulture, $"ObsidianMM uses {ByteSize.Format(_storageReport.TotalBytes)}. ")
                + (_storageReport.UnusedArchives.Count == 0
                    ? "Every archive in the library is still used."
                    : string.Create(CultureInfo.CurrentCulture, $"{_storageReport.UnusedArchives.Count} archive(s) ({ByteSize.Format(_storageReport.UnusedBytes)}) are no longer used by any installed mod."));
            ReviewingCleanup = false;
            OnPropertyChanged(nameof(HasStorage));
            OnPropertyChanged(nameof(RemoveText));
        }
        finally
        {
            SetBusy(false);
            ReviewCleanupCommand.NotifyCanExecuteChanged();
        }
    }

    private async Task RemoveUnusedAsync()
    {
        if (_storageReport is null)
        {
            return;
        }

        SetBusy(true);
        try
        {
            var result = await _storage.RemoveUnusedAsync(_storageReport.UnusedArchives.Select(a => a.Id).ToList(), CancellationToken.None).ConfigureAwait(true);
            StorageStatus = string.Create(CultureInfo.CurrentCulture, $"Removed {result.Removed} unused archive(s) and freed {ByteSize.Format(result.FreedBytes)}.")
                + (result.Skipped.Count == 0 ? string.Empty : " Kept: " + string.Join(" ", result.Skipped));
        }
        finally
        {
            SetBusy(false);
        }

        var status = StorageStatus;
        await MeasureStorageAsync().ConfigureAwait(true);
        StorageStatus = status;
    }

    // ───────────────────────────── Logs and report ─────────────────────────────

    private void RefreshLog() => LogText = string.Join(Environment.NewLine, _log.ReadRecent(200));

    private async Task ExportReportAsync()
    {
        var path = _savePicker.PickSaveFile("Save diagnostics report", "Text file (*.txt)|*.txt",
            string.Create(CultureInfo.InvariantCulture, $"ObsidianMM-diagnostics-{DateTime.Now:yyyyMMdd-HHmm}.txt"));
        if (path is null)
        {
            return;
        }

        if (_report is null && HasGame)
        {
            await RunChecksAsync().ConfigureAwait(true);
        }

        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"{AppInfo.FullName} {AppInfo.Version} diagnostics report");
        text.AppendLine(CultureInfo.InvariantCulture, $"Created: {DateTimeOffset.UtcNow:O}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Windows: {Environment.OSVersion.VersionString}, {(Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")}");
        text.AppendLine("This report was made on this PC and is not sent anywhere. Personal data (user name, PC name, Steam ID, keys, signed links) is removed.");
        text.AppendLine();
        if (_activeGame.ActiveInstallation is { } installation)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"Game: {installation.AdapterId}, build {installation.BuildId ?? "unknown"}, found by {installation.Source}, at {installation.RootPath}");
            text.AppendLine(CultureInfo.InvariantCulture, $"Verification: {_myMods.Installed.CurrentVerification?.State.ToString() ?? "unknown"} — {_myMods.Installed.CurrentVerification?.Message}");
            text.AppendLine("Installed mods:");
            foreach (var row in _myMods.Installed.InstalledMods)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"  {(row.Mod.Enabled ? "on " : "off")} {row.Name} ({row.Mod.FileCount} file(s), archive {row.Mod.ArchiveSha256[..12]})");
            }

            text.AppendLine();
        }

        if (_report is not null)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"Mod Doctor ({Summary}):");
            foreach (var finding in _report.Findings)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"  [{finding.Severity}] {finding.Title}");
                foreach (var evidence in finding.Evidence)
                {
                    text.AppendLine("      " + evidence);
                }
            }

            text.AppendLine();
        }

        if (StartupText.Length > 0)
        {
            text.AppendLine("Startup: " + StartupText);
            text.AppendLine();
        }

        text.AppendLine("Recent log:");
        foreach (var line in _log.ReadRecent(500))
        {
            text.AppendLine(line);
        }

        try
        {
            File.WriteAllText(path, LogRedactor.Redact(text.ToString(), RedactionContext.Current()), new UTF8Encoding(false));
            ExportStatus = $"Saved the redacted report to {LogRedactor.Redact(path, RedactionContext.Current())}. Read it before sharing it.";
            _log.Info("diagnostics", "Exported a diagnostics report.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ExportStatus = "The report could not be saved: " + ex.Message;
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        RaiseCommands();
    }

    private void RaiseCommands()
    {
        OnPropertyChanged(nameof(HasGame));
        RunChecksCommand.NotifyCanExecuteChanged();
        LaunchCommand.NotifyCanExecuteChanged();
        RetryRecoveryCommand.NotifyCanExecuteChanged();
        MeasureStorageCommand.NotifyCanExecuteChanged();
        RemoveUnusedCommand.NotifyCanExecuteChanged();
        ExportReportCommand.NotifyCanExecuteChanged();
    }
}
