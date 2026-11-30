using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Archives;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Asks the user for a file. Abstracted so view models stay testable.</summary>
public interface IFilePicker
{
    string? PickFile(string title, string filter);
}

public sealed record ArchiveFileRow(string Path, string Size, string Risk);

/// <summary>
/// My Mods page. Until installation exists (Phase 09–10) it offers one honest tool: check a mod archive.
/// The archive is unpacked into a private temporary folder under all safety limits, scanned, reported,
/// and then deleted. Nothing is installed and no game folder is touched.
/// </summary>
public sealed class MyModsViewModel : ObservableObject
{
    public const int MaxRowsShown = 300;
    public const string ArchiveFilter = "Mod archives (*.zip;*.7z;*.rar;*.pak)|*.zip;*.7z;*.rar;*.pak|All files (*.*)|*.*";

    private readonly IArchiveStager _stager;
    private readonly IFilePicker _picker;
    private CancellationTokenSource? _cts;
    private bool _isBusy;
    private bool _hasReport;
    private string _reportTitle = string.Empty;
    private string _summary = string.Empty;
    private string _scanText = string.Empty;
    private ScanVerdict? _scanVerdict;
    private string _errorText = string.Empty;
    private string _codeWarning = string.Empty;

    public MyModsViewModel(IArchiveStager stager, IFilePicker picker)
    {
        ArgumentNullException.ThrowIfNull(stager);
        ArgumentNullException.ThrowIfNull(picker);
        _stager = stager;
        _picker = picker;

        CheckArchiveCommand = new AsyncRelayCommand(PickAndCheckAsync, () => !IsBusy);
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsBusy);
    }

    public IAsyncRelayCommand CheckArchiveCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public ObservableCollection<ArchiveFileRow> Files { get; } = [];

    public ObservableCollection<ExcludedEntry> Excluded { get; } = [];

    public string Explanation =>
        "Mod installation is not available yet. You can check an archive: ObsidianMM unpacks it into a private temporary folder "
        + "with safety limits, scans it with Microsoft Defender, shows what is inside, and then deletes the temporary copy. "
        + "Your archive and your game are not changed.";

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                CheckArchiveCommand.NotifyCanExecuteChanged();
                CancelCommand.NotifyCanExecuteChanged();
            }
        }
    }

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

    public async Task CheckAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Reset();
        IsBusy = true;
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
            }
            finally
            {
                // This page only inspects; the temporary copy is never kept.
                _stager.Discard(result);
            }
        }
        catch (ArchiveRejectedException ex)
        {
            Summary = "This archive was refused. Nothing from it was kept.";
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
            IsBusy = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    private void ShowResult(StagingResult result)
    {
        var summary = string.Create(CultureInfo.CurrentCulture,
            $"{FormatName(result.Format)} · {result.Files.Count:N0} files · {FormatSize(result.TotalBytes)} unpacked");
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
            CodeWarning = "Contains code the game can run (DLL, ASI or Lua). These need a supported framework and your explicit approval before they can ever be installed.";
        }

        foreach (var file in result.Files.Take(MaxRowsShown))
        {
            Files.Add(new ArchiveFileRow(file.RelativePath, FormatSize(file.SizeBytes), file.Risk switch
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

    private void Reset()
    {
        Files.Clear();
        Excluded.Clear();
        ErrorText = string.Empty;
        CodeWarning = string.Empty;
        ScanText = string.Empty;
        Verdict = null;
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

    internal static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes} B"),
        < 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1024.0:0.#} KB"),
        < 1024L * 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024):0.#} MB"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024 * 1024):0.##} GB"),
    };
}
