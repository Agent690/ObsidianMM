using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Desktop.Nexus;
using ObsidianMM.Providers.Downloads;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Opens a web page in the user's browser. Abstracted for tests.</summary>
public interface IUrlOpener
{
    void Open(Uri uri);
}

public sealed record DownloadRow(string FileName, string State, string Detail);

/// <summary>
/// Nexus Mods page (Phase 12). Connecting is opt-in with the user's own personal API key; nothing is sent to Nexus Mods
/// before that. Downloads start only from a link the user clicked or pasted, and finished downloads go to My Mods to be
/// checked and installed through the normal preview and approval.
/// </summary>
public sealed class NexusViewModel : ObservableObject
{
    private readonly INexus _nexus;
    private readonly IDownloadJobStore _jobs;
    private readonly INxmProtocolRegistration? _protocol;
    private readonly IUrlOpener? _browser;
    private CancellationTokenSource? _cts;
    private string _apiKey = string.Empty;
    private string _linkInput = string.Empty;
    private string _statusText = string.Empty;
    private string _downloadText = string.Empty;
    private double _progress;
    private bool _isBusy;
    private bool _isDownloading;
    private NexusDownloadResult? _lastResult;
    private Uri? _fallback;

    public NexusViewModel(INexus nexus, IDownloadJobStore jobs, INxmProtocolRegistration? protocol = null, IUrlOpener? browser = null)
    {
        ArgumentNullException.ThrowIfNull(nexus);
        ArgumentNullException.ThrowIfNull(jobs);
        _nexus = nexus;
        _jobs = jobs;
        _protocol = protocol;
        _browser = browser;

        ConnectCommand = new AsyncRelayCommand(ConnectAsync, () => !IsBusy && !IsConnected && ApiKey.Length > 0);
        RecheckCommand = new AsyncRelayCommand(RecheckAsync, () => !IsBusy && IsConnected);
        DisconnectCommand = new RelayCommand(Disconnect, () => !IsBusy && IsConnected);
        DownloadLinkCommand = new AsyncRelayCommand(() => HandleLinkAsync(LinkInput), () => !IsBusy && LinkInput.Length > 0);
        CancelDownloadCommand = new RelayCommand(() => _cts?.Cancel(), () => IsDownloading);
        CheckInMyModsCommand = new RelayCommand(() => ArchiveReady?.Invoke(this, _lastResult!.LibraryPath), () => _lastResult is not null && !IsBusy);
        OpenInBrowserCommand = new RelayCommand(() => _browser?.Open(_fallback!), () => _fallback is not null && _browser is not null);
        Refresh();
    }

    /// <summary>Raised with the library path of a finished download when the user wants to check it in My Mods.</summary>
    public event EventHandler<string>? ArchiveReady;

    public IAsyncRelayCommand ConnectCommand { get; }

    public IAsyncRelayCommand RecheckCommand { get; }

    public IRelayCommand DisconnectCommand { get; }

    public IAsyncRelayCommand DownloadLinkCommand { get; }

    public IRelayCommand CancelDownloadCommand { get; }

    public IRelayCommand CheckInMyModsCommand { get; }

    public IRelayCommand OpenInBrowserCommand { get; }

    public ObservableCollection<DownloadRow> RecentDownloads { get; } = [];

    public bool HasRecentDownloads => RecentDownloads.Count > 0;

    public bool IsConnected => _nexus.IsConnected;

    public string AccountText => IsConnected
        ? "Connected as " + (_nexus.AccountSummary ?? "your Nexus Mods account") + ". The key is stored encrypted for your Windows user only."
        : "Not connected. Nothing is sent to Nexus Mods until you connect.";

    public string QuotaText => _nexus.RateLimit is { } rl
        ? string.Create(CultureInfo.CurrentCulture, $"Requests left: {rl.HourlyRemaining?.ToString(CultureInfo.CurrentCulture) ?? "?"} this hour, {rl.DailyRemaining?.ToString(CultureInfo.CurrentCulture) ?? "?"} today.")
        : string.Empty;

    public bool HasQuota => QuotaText.Length > 0;

    /// <summary>Set by the password box. Never displayed, logged or kept after connecting.</summary>
    public string ApiKey
    {
        get => _apiKey;
        set
        {
            if (SetProperty(ref _apiKey, value ?? string.Empty))
            {
                ConnectCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string LinkInput
    {
        get => _linkInput;
        set
        {
            if (SetProperty(ref _linkInput, value ?? string.Empty))
            {
                DownloadLinkCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (SetProperty(ref _statusText, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    public bool HasStatus => StatusText.Length > 0;

    public string DownloadText
    {
        get => _downloadText;
        private set
        {
            if (SetProperty(ref _downloadText, value))
            {
                OnPropertyChanged(nameof(HasDownloadText));
            }
        }
    }

    public bool HasDownloadText => DownloadText.Length > 0;

    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseCommands();
            }
        }
    }

    public bool IsDownloading
    {
        get => _isDownloading;
        private set
        {
            if (SetProperty(ref _isDownloading, value))
            {
                CancelDownloadCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool HasResult => _lastResult is not null;

    public bool HasFallback => _fallback is not null;

    // ── nxm:// handling ──

    public bool ProtocolAvailable => _protocol is not null;

    public bool HandlesProtocol
    {
        get => _protocol?.IsOurs() == true;
        set
        {
            if (_protocol is null || value == HandlesProtocol)
            {
                return;
            }

            try
            {
                if (value)
                {
                    _protocol.Register();
                }
                else
                {
                    _protocol.Unregister();
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                StatusText = "Windows did not allow changing the link handler: " + ex.Message;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(ProtocolText));
        }
    }

    public string ProtocolText
    {
        get
        {
            if (_protocol is null)
            {
                return string.Empty;
            }

            var current = _protocol.CurrentCommand();
            return current is null
                ? "No app handles \"Mod Manager Download\" links right now."
                : _protocol.IsOurs()
                    ? "ObsidianMM opens \"Mod Manager Download\" links."
                    : "Another app opens \"Mod Manager Download\" links now (" + Shorten(current) + "). Turning this on makes ObsidianMM open them instead; turning it off later does not restore the other app.";
        }
    }

    // ── Actions ──

    private async Task ConnectAsync()
    {
        IsBusy = true;
        StatusText = "Checking the key with Nexus Mods…";
        try
        {
            var user = await _nexus.ConnectAsync(ApiKey, CancellationToken.None).ConfigureAwait(true);
            StatusText = "Connected as " + user.Name + (user.IsPremium ? " (Premium)." : ". Downloads start from the \"Mod Manager Download\" button on the website.");
        }
        catch (Exception ex) when (ex is ArgumentException or NexusApiException)
        {
            StatusText = ex.Message;
        }
        finally
        {
            ApiKey = string.Empty; // Never kept in memory longer than needed.
            IsBusy = false;
            Refresh();
        }
    }

    private async Task RecheckAsync()
    {
        IsBusy = true;
        try
        {
            var user = await _nexus.RecheckAsync(CancellationToken.None).ConfigureAwait(true);
            StatusText = "The key still works (" + user.Name + ").";
        }
        catch (NexusApiException ex)
        {
            StatusText = ex.Message;
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    private void Disconnect()
    {
        _nexus.Disconnect();
        StatusText = "Disconnected. The key was removed from this PC. You can also revoke it on the Nexus Mods website.";
        Refresh();
    }

    /// <summary>Handles a pasted link or one passed in by Windows (nxm://). The text is untrusted and parsed strictly.</summary>
    public async Task HandleLinkAsync(string text)
    {
        _fallback = null;
        OnPropertyChanged(nameof(HasFallback));
        if (!NxmLink.TryParse(text, out var link, out var error))
        {
            DownloadText = error;
            return;
        }

        if (!IsConnected)
        {
            DownloadText = "Connect your Nexus Mods account first, then click \"Mod Manager Download\" again.";
            _fallback = NexusService.BrowserFallback(link!.GameDomain, link.ModId);
            OnPropertyChanged(nameof(HasFallback));
            RaiseCommands();
            return;
        }

        IsBusy = true;
        IsDownloading = true;
        _lastResult = null;
        OnPropertyChanged(nameof(HasResult));
        Progress = 0;
        DownloadText = "Downloading " + link!.Redacted + "…";
        _cts = new CancellationTokenSource();
        try
        {
            var progress = new Progress<long>(bytes => DownloadText = string.Create(CultureInfo.CurrentCulture, $"Downloading… {bytes / (1024.0 * 1024):0.0} MB"));
            _lastResult = await Task.Run(() => _nexus.DownloadAsync(link, progress, _cts.Token)).ConfigureAwait(true);
            DownloadText = "Downloaded " + _lastResult.FileName + " (" + _lastResult.ModName + "). Check it in My Mods before installing.";
            Progress = 100;
            LinkInput = string.Empty;
        }
        catch (OperationCanceledException)
        {
            DownloadText = "Download cancelled. Start it again to resume where it stopped.";
        }
        catch (Exception ex) when (ex is NexusApiException or DownloadException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            DownloadText = ex.Message;
            _fallback = NexusService.BrowserFallback(link.GameDomain, link.ModId);
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            IsDownloading = false;
            IsBusy = false;
            OnPropertyChanged(nameof(HasResult));
            OnPropertyChanged(nameof(HasFallback));
            Refresh();
        }
    }

    public void Refresh()
    {
        RecentDownloads.Clear();
        foreach (var job in _jobs.ListRecent(10))
        {
            RecentDownloads.Add(new DownloadRow(job.FileName.Length == 0 ? job.Source : job.FileName, job.State.ToString(),
                job.Error ?? (job.BytesTotal is { } total
                    ? string.Create(CultureInfo.CurrentCulture, $"{job.BytesDone / (1024.0 * 1024):0.0} of {total / (1024.0 * 1024):0.0} MB")
                    : string.Create(CultureInfo.CurrentCulture, $"{job.BytesDone / (1024.0 * 1024):0.0} MB"))));
        }

        OnPropertyChanged(nameof(HasRecentDownloads));
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(AccountText));
        OnPropertyChanged(nameof(QuotaText));
        OnPropertyChanged(nameof(HasQuota));
        OnPropertyChanged(nameof(HandlesProtocol));
        OnPropertyChanged(nameof(ProtocolText));
        RaiseCommands();
    }

    private void RaiseCommands()
    {
        ConnectCommand.NotifyCanExecuteChanged();
        RecheckCommand.NotifyCanExecuteChanged();
        DisconnectCommand.NotifyCanExecuteChanged();
        DownloadLinkCommand.NotifyCanExecuteChanged();
        CheckInMyModsCommand.NotifyCanExecuteChanged();
        OpenInBrowserCommand.NotifyCanExecuteChanged();
    }

    private static string Shorten(string value) => value.Length > 80 ? value[..80] + "…" : value;
}
