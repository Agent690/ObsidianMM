using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Text;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Updates;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.ViewModels;

public sealed record ArchiveFileRow(string Path, string Size, string Risk);

/// <summary>
/// The archive check on My Mods (its own view model since S06). The archive is unpacked into a private temporary folder
/// under all safety limits, scanned, classified for the game in use and reported, and then deleted. Nothing is installed
/// and no game folder is touched; the install preview builds on the checked archive.
/// </summary>
public sealed class ArchiveCheckViewModel : ObservableObject
{
    public const int MaxRowsShown = 300;
    public const string ArchiveFilter = "Mod archives (*.zip;*.7z;*.rar;*.pak)|*.zip;*.7z;*.rar;*.pak|All files (*.*)|*.*";

    private readonly MyModsContext _context;
    private readonly IArchiveStager _stager;
    private readonly IFilePicker _picker;
    private readonly IPackageClassifier _classifier;
    private readonly ConflictScanner? _conflicts;
    private readonly Action _checkStarting;
    private string _kindText = string.Empty;
    private string _statusText = string.Empty;
    private string _notice = string.Empty;
    private ClassificationStatus? _classificationStatus;
    private CancellationTokenSource? _cts;
    private string? _checkedPath;
    private StagingResult? _checkedStaging;
    private bool _hasReport;
    private string _reportTitle = string.Empty;
    private string _summary = string.Empty;
    private string _scanText = string.Empty;
    private ScanVerdict? _scanVerdict;
    private string _errorText = string.Empty;
    private string _codeWarning = string.Empty;

    /// <param name="checkStarting">Called before a new check, so an install preview of the previous archive is dropped.</param>
    internal ArchiveCheckViewModel(
        MyModsContext context, IArchiveStager stager, IFilePicker picker, IPackageClassifier classifier, ConflictScanner? conflicts, Action checkStarting)
    {
        _context = context;
        _stager = stager;
        _picker = picker;
        _classifier = classifier;
        _conflicts = conflicts;
        _checkStarting = checkStarting;
        CheckArchiveCommand = new AsyncRelayCommand(PickAndCheckAsync, () => !_context.IsBusy);
        _context.BusyChanged += (_, _) => CheckArchiveCommand.NotifyCanExecuteChanged();
    }

    /// <summary>The archive last checked successfully (the install preview installs from it), or null.</summary>
    public string? CheckedPath => _checkedPath;

    public IAsyncRelayCommand CheckArchiveCommand { get; }

    public ObservableCollection<ArchiveFileRow> Files { get; } = [];

    public ObservableCollection<ExcludedEntry> Excluded { get; } = [];

    /// <summary>"→ b1\Content\Paks\~mods\X_P.pak" lines: where each file would be installed.</summary>
    public ObservableCollection<string> Targets { get; } = [];

    public ObservableCollection<string> Options { get; } = [];

    public ObservableCollection<string> Notes { get; } = [];

    public ObservableCollection<string> ConflictLines { get; } = [];

    public string KindText
    {
        get => _kindText;
        private set => SetProperty(ref _kindText, value);
    }

    /// <summary>
    /// Says on the page that an archive sent from another page was not checked because My Mods was busy (CQA-02). It stays
    /// until the next check starts, so it is still there when the running action finishes.
    /// </summary>
    public string Notice
    {
        get => _notice;
        private set
        {
            if (SetProperty(ref _notice, value))
            {
                OnPropertyChanged(nameof(HasNotice));
            }
        }
    }

    public bool HasNotice => Notice.Length > 0;

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public ClassificationStatus? ClassificationStatus
    {
        get => _classificationStatus;
        private set
        {
            if (SetProperty(ref _classificationStatus, value))
            {
                OnPropertyChanged(nameof(HasClassification));
            }
        }
    }

    public bool HasClassification => ClassificationStatus is not null;

    public bool HasTargets => Targets.Count > 0;

    public bool HasOptions => Options.Count > 0;

    public bool HasNotes => Notes.Count > 0;

    public bool HasConflicts => ConflictLines.Count > 0;

    public string ConflictNote => ConflictScanner.InternalConflictsNote;

    /// <summary>Stops a check that is running (the page's Cancel button).</summary>
    internal void CancelRunning() => _cts?.Cancel();

    public bool HasReport
    {
        get => _hasReport;
        private set => SetProperty(ref _hasReport, value);
    }

    public string ReportTitle
    {
        get => _reportTitle;
        private set => SetProperty(ref _reportTitle, value);
    }

    public string Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    public string ScanText
    {
        get => _scanText;
        private set => SetProperty(ref _scanText, value);
    }

    public ScanVerdict? Verdict
    {
        get => _scanVerdict;
        private set => SetProperty(ref _scanVerdict, value);
    }

    public string ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => ErrorText.Length > 0;

    public string CodeWarning
    {
        get => _codeWarning;
        private set
        {
            if (SetProperty(ref _codeWarning, value))
            {
                OnPropertyChanged(nameof(HasCodeWarning));
            }
        }
    }

    public bool HasCodeWarning => CodeWarning.Length > 0;

    public bool HasExcluded => Excluded.Count > 0;

    public bool HasFiles => Files.Count > 0;

    public bool IsTruncated { get; private set; }

    private async Task PickAndCheckAsync()
    {
        var path = _picker.PickFile("Choose a mod archive to check", ArchiveFilter);
        if (!string.IsNullOrWhiteSpace(path))
        {
            await CheckAsync(path).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Checks an archive. Refused (returns false, nothing changes) while another My Mods action is running: the Downloads
    /// and Nexus pages call this directly, past the page's own command guard, and two runs at once would share one
    /// cancellation source and one busy flag (a second check could clear the flag of an install that is still running).
    /// </summary>
    public async Task<bool> CheckAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (_context.IsBusy)
        {
            Notice = $"{Path.GetFileName(path)} wasn't checked because something else is running in My Mods. It's kept: check it again from the Downloads page when this finishes.";
            _context.Log?.Info("mods", $"{Path.GetFileName(path)} was not checked because another action is running in My Mods. Check it again when that finishes.");
            return false;
        }

        Notice = string.Empty;

        _checkStarting();
        _checkedPath = null;
        _checkedStaging = null;
        Reset();
        _context.IsBusy = true;
        ReportTitle = Path.GetFileName(path);
        Summary = "Checking…";
        _cts = new CancellationTokenSource();

        try
        {
            var token = _cts.Token;
            var result = await Task.Run(() => _stager.StageAsync(path, token), token).ConfigureAwait(true);
            try
            {
                ShowResult(result);
                ShowClassification(result);
                _checkedPath = path;
                _checkedStaging = result;
            }
            finally
            {
                // This page only inspects; the temporary copy is never kept.
                _stager.Discard(result);
            }
        }
        catch (ArchiveRejectedException ex)
        {
            Summary = ex.StagingInUse ? "This archive was refused. ObsidianMM will try to remove the temporary files at startup once they are no longer in use."
                : "This archive was refused. Nothing from it was kept.";
            ErrorText = ex.Message + (ex.Entry is null ? string.Empty : $" (entry: {ex.Entry})");
        }
        catch (OperationCanceledException)
        {
            Summary = "Check cancelled. Nothing was kept.";
        }
        catch (IOException ex)
        {
            Summary = "The archive could not be checked.";
            ErrorText = ex.Message;
        }
        catch (UnauthorizedAccessException ex)
        {
            Summary = "The archive could not be read.";
            ErrorText = ex.Message;
        }
        finally
        {
            HasReport = true;
            _context.IsBusy = false;
            _cts.Dispose();
            _cts = null;
        }

        return true;
    }

    private void ShowResult(StagingResult result)
    {
        var summary = string.Create(CultureInfo.CurrentCulture,
            $"{FormatName(result.Format)} · {result.Files.Count:N0} files · {ByteSize.Format(result.TotalBytes)} unpacked");
        if (result.Excluded.Count > 0)
        {
            summary += string.Create(CultureInfo.CurrentCulture, $" · {result.Excluded.Count:N0} blocked");
        }

        Summary = summary;

        Verdict = result.Scan.Verdict;
        ScanText = result.Scan.Verdict switch
        {
            ScanVerdict.NoThreatsDetected => "Microsoft Defender: no threats detected. This does not prove the mod is safe.",
            ScanVerdict.Unavailable => "Not scanned: Microsoft Defender is not available on this PC. Review this mod carefully.",
            ScanVerdict.Failed => "Scan did not complete: " + result.Scan.Detail,
            _ => "Not scanned: " + result.Scan.Detail,
        };

        if (result.ContainsGameLoadedCode)
        {
            CodeWarning = "Contains code the game can run (DLL, ASI or Lua). Installation requires a supported framework layout, the framework folder check, and your separate consent. A recognised layout does not establish the publisher.";
        }

        foreach (var file in result.Files.Take(MaxRowsShown))
        {
            Files.Add(new ArchiveFileRow(file.RelativePath, ByteSize.Format(file.SizeBytes), file.Risk switch
            {
                FileRisk.GameLoadedCode => "Code",
                _ => "Data",
            }));
        }

        IsTruncated = result.Files.Count > MaxRowsShown;
        OnPropertyChanged(nameof(IsTruncated));

        foreach (var excluded in result.Excluded)
        {
            Excluded.Add(excluded);
        }

        OnPropertyChanged(nameof(HasExcluded));
        OnPropertyChanged(nameof(HasFiles));
    }

    /// <summary>
    /// The game in use changed: the checked archive's file list is classified again for the new game, so the report never
    /// shows another game's name or target paths. The temporary copy is already gone; classification only needs the list.
    /// </summary>
    internal void ReclassifyForActiveGame()
    {
        if (_checkedStaging is not { } staging || _context.IsBusy)
        {
            return;
        }

        Targets.Clear();
        Options.Clear();
        Notes.Clear();
        ConflictLines.Clear();
        ShowClassification(staging);
    }

    private void ShowClassification(StagingResult staging)
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        if ((installation is null ? null : GameProfiles.Find(installation.AdapterId)) is not { } profile)
        {
            ShowClassificationWithoutGame(staging);
            return;
        }

        var c = _classifier.Classify(staging, profile);
        KindText = KindName(c);

        StatusText = c.Status switch
        {
            Core.Classification.ClassificationStatus.Ready => $"Recognised for {profile.DisplayName}.",
            Core.Classification.ClassificationStatus.NeedsChoice => c.VariantsAreExclusive
                ? "This archive offers alternatives. Choose one in the install preview."
                : "This archive has several parts. Choose which to install in the install preview.",
            Core.Classification.ClassificationStatus.Unsupported => "Recognised, but not supported yet. It will not be installed.",
            _ => "Not recognised. Nothing will be installed, and nothing is guessed.",
        };

        foreach (var file in c.Files.Take(MaxRowsShown))
        {
            Targets.Add("→ " + file.TargetRelativePath);
        }

        foreach (var variant in c.Variants)
        {
            Options.Add(string.Create(CultureInfo.CurrentCulture, $"{variant.Name} · {variant.Files.Count} file(s)"));
        }

        foreach (var note in c.Problems.Concat(c.Requirements.Select(r => $"Requires {r.Name}: {r.Reason}")).Concat(c.Warnings))
        {
            Notes.Add(note);
        }

        if (_conflicts is not null && installation is not null)
        {
            var files = c.Files.Count > 0 ? c.Files : c.Variants.SelectMany(v => v.Files).ToList();
            var found = _conflicts.Scan(new InstallationTarget(installation.Id, installation.RootPath), DeployRoots.For(profile, files.Select(f => f.TargetRelativePath)), files);
            foreach (var conflict in found)
            {
                ConflictLines.Add((conflict.Blocks ? "Blocks install: " : "Shared: ") + conflict.TargetRelativePath + " — " + conflict.Detail);
            }
        }

        ClassificationStatus = c.Status;
        RaiseClassificationLists();
    }

    /// <summary>
    /// No game chosen yet: the archive is checked against every supported game, and the report says which ones it fits.
    /// Target paths differ per game, so none are shown until a game is chosen.
    /// </summary>
    private void ShowClassificationWithoutGame(StagingResult staging)
    {
        var results = GameProfiles.All.Select(p => (Profile: p, Result: _classifier.Classify(staging, p))).ToList();
        var fitting = results.Where(r => r.Result.Status is Core.Classification.ClassificationStatus.Ready or Core.Classification.ClassificationStatus.NeedsChoice).ToList();
        var shown = fitting.Count > 0 ? fitting[0].Result : results[0].Result;

        KindText = KindName(shown);
        StatusText = fitting.Count > 0
            ? "Fits " + string.Join(", ", fitting.Select(r => r.Profile.DisplayName)) + ". Choose the game on the Games page to see exactly where its files would go."
            : "Not recognised for any supported game. Nothing will be installed, and nothing is guessed.";
        foreach (var variant in shown.Variants)
        {
            Options.Add(string.Create(CultureInfo.CurrentCulture, $"{variant.Name} · {variant.Files.Count} file(s)"));
        }

        foreach (var note in shown.Problems)
        {
            Notes.Add(note);
        }

        ClassificationStatus = shown.Status;
        RaiseClassificationLists();
    }

    private static string KindName(ClassificationResult c) => c.Kind switch
    {
        PackageKind.PakMod => "PAK mod",
        PackageKind.IoStoreMod => "IoStore mod (.pak + .utoc + .ucas)",
        PackageKind.ScriptMod => "Script mod (UE4SS)",
        PackageKind.CSharpMod => "C# mod (CSharpLoader)",
        PackageKind.Framework => c.CanInstall ? "Unverified framework code" : "Framework or native code",
        _ => "Unrecognised layout",
    };

    private void RaiseClassificationLists()
    {
        OnPropertyChanged(nameof(HasTargets));
        OnPropertyChanged(nameof(HasOptions));
        OnPropertyChanged(nameof(HasNotes));
        OnPropertyChanged(nameof(HasConflicts));
    }

    private void Reset()
    {
        Files.Clear();
        Excluded.Clear();
        ErrorText = string.Empty;
        CodeWarning = string.Empty;
        ScanText = string.Empty;
        Verdict = null;
        Targets.Clear();
        Options.Clear();
        Notes.Clear();
        ConflictLines.Clear();
        KindText = string.Empty;
        StatusText = string.Empty;
        ClassificationStatus = null;
        RaiseClassificationLists();
        IsTruncated = false;
        OnPropertyChanged(nameof(IsTruncated));
        OnPropertyChanged(nameof(HasExcluded));
        OnPropertyChanged(nameof(HasFiles));
    }

    private static string FormatName(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => "ZIP archive",
        ArchiveFormat.SevenZip => "7-Zip archive",
        ArchiveFormat.Rar => "RAR archive",
        _ => "Single .pak file",
    };
}
