using System.ComponentModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Desktop.Platform;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Opens a web page in the user's browser. Abstracted for tests.</summary>
public interface IUrlOpener
{
    void Open(Uri uri);
}

/// <summary>
/// Nexus Mods page (Phase 12). Connecting is opt-in with the user's own personal API key; nothing is sent to Nexus Mods
/// before that. Downloads start only from a link the user clicked or pasted and run in the download queue (Phase 13);
/// finished downloads are checked and installed from My Mods through the normal preview and approval.
/// </summary>
public sealed class NexusViewModel : ObservableObject
{
    private static readonly Uri NexusHome = new("https://www.nexusmods.com/");

    private readonly INexus _nexus;
    private readonly IDownloadQueue _queue;
    private readonly INxmProtocolRegistration? _protocol;
    private readonly IUrlOpener? _browser;
    private string _apiKey = string.Empty;
    private string _linkInput = string.Empty;
    private string _statusText = string.Empty;
    private string _downloadText = string.Empty;
    private bool _isBusy;
    private string? _readyPath;
    private Uri? _fallback;
    private NxmLink? _externalLink;

    public NexusViewModel(INexus nexus, IDownloadQueue queue, INxmProtocolRegistration? protocol = null, IUrlOpener? browser = null)
    {
        ArgumentNullException.ThrowIfNull(nexus);
        ArgumentNullException.ThrowIfNull(queue);
        _nexus = nexus;
        _queue = queue;
        _protocol = protocol;
        _browser = browser;

        ConnectCommand = new AsyncRelayCommand(ConnectAsync, () => !IsBusy && !IsConnected && ApiKey.Length > 0);
        RecheckCommand = new AsyncRelayCommand(RecheckAsync, () => !IsBusy && IsConnected);
        DisconnectCommand = new RelayCommand(Disconnect, () => !IsBusy && IsConnected);
        DownloadLinkCommand = new AsyncRelayCommand(() => HandleLinkAsync(LinkInput), () => !IsBusy && LinkInput.Length > 0);
        ConfirmExternalLinkCommand = new RelayCommand(ConfirmExternalLink, () => HasExternalLink && IsConnected && !IsBusy);
        DismissExternalLinkCommand = new RelayCommand(() => SetExternalLink(null));
        // The queue reports from its worker thread; update the page on the thread that created it.
        var context = SynchronizationContext.Current;
        _queue.Completed += (_, done) =>
        {
            var text = "Downloaded " + done.FileName + " (" + done.ModName + "). Find it on the Downloads page.";
            if (context is null)
            {
                DownloadText = text;
            }
            else
            {
                context.Post(_ => DownloadText = text, null);
            }
        };
        OpenDownloadsCommand = new RelayCommand(() => ShowDownloads?.Invoke(this, EventArgs.Empty));
        CheckInMyModsCommand = new RelayCommand(() => ArchiveReady?.Invoke(this, _readyPath!), () => _readyPath is not null && !IsBusy);
        OpenInBrowserCommand = new RelayCommand(() => OpenInBrowser(_fallback), () => HasFallback);
        BrowseNexusCommand = new RelayCommand(() => OpenInBrowser(NexusHome), () => CanBrowseNexus);
        Refresh();
    }

    /// <summary>Raised with the library path of a downloaded file when the user wants to check it in My Mods.</summary>
    public event EventHandler<string>? ArchiveReady;

    /// <summary>Raised when the user wants to see the download queue.</summary>
    public event EventHandler? ShowDownloads;

    public IAsyncRelayCommand ConnectCommand { get; }

    public IAsyncRelayCommand RecheckCommand { get; }

    public IRelayCommand DisconnectCommand { get; }

    public IAsyncRelayCommand DownloadLinkCommand { get; }

    public IRelayCommand ConfirmExternalLinkCommand { get; }

    public IRelayCommand DismissExternalLinkCommand { get; }

    public bool HasExternalLink => _externalLink is not null;

    public string ExternalLinkText => _externalLink is { } link
        ? "A browser or another app opened this link. Review the download before adding it: " + link.Redacted
        : string.Empty;

    public IRelayCommand OpenDownloadsCommand { get; }

    public IRelayCommand CheckInMyModsCommand { get; }

    public IRelayCommand OpenInBrowserCommand { get; }

    public IRelayCommand BrowseNexusCommand { get; }

    public bool CanBrowseNexus => _browser is not null;

    public bool IsConnected => _nexus.IsConnected;

    public string AccountStateText => IsConnected ? "Personal key saved" : "No personal key saved";

    public string AccountText => IsConnected
        ? _nexus.AccountSummary is { Length: > 0 } account
            ? "Last checked account: " + account + ". Use Check saved key to confirm it still works."
            : "Account details are unavailable. Use Check saved key to check the account."
        : "Account details are unavailable. Nothing is sent to the Nexus Mods API until you check a key.";

    public string QuotaText => _nexus.RateLimit is { } rl
        ? string.Create(CultureInfo.CurrentCulture, $"Requests left: {rl.HourlyRemaining?.ToString(CultureInfo.CurrentCulture) ?? "?"} this hour, {rl.DailyRemaining?.ToString(CultureInfo.CurrentCulture) ?? "?"} today.")
        : string.Empty;

    public bool HasQuota => IsConnected && QuotaText.Length > 0;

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

    public bool HasResult => _readyPath is not null;

    public bool HasFallback => _fallback is not null && CanBrowseNexus;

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
                    : "Another app opens \"Mod Manager Download\" links now (" + Shorten(current) + "). Turning this on makes ObsidianMM open them instead; turning it off restores the previous association if ObsidianMM still handles the links.";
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
        SetExternalLink(null);
        _nexus.Disconnect();
        StatusText = "Disconnected. The key was removed from this PC. You can also revoke it on the Nexus Mods website.";
        Refresh();
    }

    /// <summary>Stages a link delivered by Windows for a separate in-app confirmation.</summary>
    public void ReceiveExternalLink(string text)
    {
        if (HasExternalLink)
        {
            return; // Preserve what the user is currently reviewing.
        }

        if (!NxmLink.TryParse(text, out var link, out _))
        {
            DownloadText = "The external link is not a valid Nexus Mods download link.";
            return;
        }

        SetExternalLink(link);
    }

    private void SetExternalLink(NxmLink? link)
    {
        _externalLink = link;
        OnPropertyChanged(nameof(HasExternalLink));
        OnPropertyChanged(nameof(ExternalLinkText));
        ConfirmExternalLinkCommand.NotifyCanExecuteChanged();
    }

    private void ConfirmExternalLink()
    {
        if (_externalLink is not { } link || !IsConnected || IsBusy)
        {
            return;
        }

        SetExternalLink(null);
        QueueLink(link, clearInput: false);
    }

    /// <summary>Submits a link explicitly entered on the Nexus Mods page.</summary>
    public Task HandleLinkAsync(string text)
    {
        if (!NxmLink.TryParse(text, out var link, out var error))
        {
            _fallback = null;
            _readyPath = null;
            DownloadText = error;
            RefreshLinkActions();
        }
        else
        {
            QueueLink(link!, clearInput: true);
        }

        return Task.CompletedTask;
    }

    private void QueueLink(NxmLink link, bool clearInput)
    {
        _fallback = NexusService.BrowserFallback(link.GameDomain, link.ModId);
        _readyPath = null;
        if (!IsConnected)
        {
            DownloadText = "To use the queue, configure a personal key and get a fresh Mod Manager Download link. You can also download manually in your browser.";
        }
        else
        {
            var result = _queue.Enqueue(link);
            DownloadText = result.Message;
            _readyPath = result.LibraryPath;
            if (clearInput && result.Outcome == EnqueueOutcome.Queued)
            {
                LinkInput = string.Empty;
            }
        }

        RefreshLinkActions();
    }

    private void RefreshLinkActions()
    {
        OnPropertyChanged(nameof(HasResult));
        OnPropertyChanged(nameof(HasFallback));
        RaiseCommands();
    }

    private void OpenInBrowser(Uri? address)
    {
        if (address is null || _browser is null)
        {
            return;
        }

        try
        {
            _browser.Open(address);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            DownloadText = "Couldn't open your browser. You can visit www.nexusmods.com directly.";
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(AccountText));
        OnPropertyChanged(nameof(AccountStateText));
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
        ConfirmExternalLinkCommand.NotifyCanExecuteChanged();
        CheckInMyModsCommand.NotifyCanExecuteChanged();
        OpenInBrowserCommand.NotifyCanExecuteChanged();
    }

    private static string Shorten(string value) => value.Length > 80 ? value[..80] + "…" : value;
}
