using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>
/// The game verification panel on My Mods (Phase 11; its own view model since S06). Until the active game passes the
/// check on its current build, every install and lifecycle change is a dry run. The check itself only runs after the
/// owner has seen exactly what it does and ticked approval.
/// </summary>
public sealed class VerificationPanelViewModel : ObservableObject
{
    private readonly MyModsContext _context;
    private readonly IGameVerification? _verification;
    private readonly Action _installedChanged;
    private readonly Action<long, string>? _buildObserved;
    private VerificationStatus? _verificationStatus;
    private VerificationPreview? _verificationPreview;
    private bool _verificationApproved;
    private string _verificationResult = string.Empty;

    /// <param name="installedChanged">Called after a check, so the installed-mods list shows what is allowed now.</param>
    /// <param name="buildObserved">
    /// Called with the installation and its fingerprint whenever a known game build was read. Compatibility notes from
    /// other builds stop counting there, and only there.
    /// </param>
    internal VerificationPanelViewModel(MyModsContext context, IGameVerification? verification, Action installedChanged, Action<long, string>? buildObserved = null)
    {
        _context = context;
        _verification = verification;
        _installedChanged = installedChanged;
        _buildObserved = buildObserved;
        PreviewVerificationCommand = new RelayCommand(PreviewVerification, () => VerificationAvailable && !_context.IsBusy);
        RunVerificationCommand = new AsyncRelayCommand(RunVerificationAsync,
            () => _verificationPreview is { CanRun: true } && VerificationApproved && !_context.IsBusy);
        ConfirmLoadCommand = new RelayCommand(ConfirmLoad, () => CanConfirmLoad && !_context.IsBusy);
        RevokeVerificationCommand = new RelayCommand(Revoke, () => IsVerifiedByCheck && !_context.IsBusy);
        _context.BusyChanged += (_, _) => RaiseVerificationCommands();
        RefreshVerification();
    }

    /// <summary>The active game's verification status (null when there is none or it could not be read).</summary>
    public VerificationStatus? Status => _verificationStatus;

    public ObservableCollection<string> VerificationLines { get; } = [];

    public ObservableCollection<string> VerificationBlockers { get; } = [];

    public ObservableCollection<string> VerificationSteps { get; } = [];

    public IRelayCommand PreviewVerificationCommand { get; }

    public IAsyncRelayCommand RunVerificationCommand { get; }

    public IRelayCommand ConfirmLoadCommand { get; }

    public IRelayCommand RevokeVerificationCommand { get; }

    public bool VerificationAvailable => _verification is not null && _context.ActiveGame.ActiveInstallation is not null;

    public string VerificationStatusText => _verificationStatus?.Message ?? string.Empty;

    /// <summary>True while installs are dry runs because the check has not passed on this build.</summary>
    public bool NeedsVerification => _verificationStatus is { AllowsChanges: false };

    public bool IsVerifiedByCheck => _verificationStatus?.State == VerificationState.Verified;

    public bool CanConfirmLoad => IsVerifiedByCheck && _verificationStatus?.Record?.LoadConfirmedUtc is null;

    public bool HasVerificationPreview => _verificationPreview is not null;

    public bool HasVerificationBlockers => VerificationBlockers.Count > 0;

    public bool HasVerificationSteps => VerificationSteps.Count > 0;

    public bool VerificationApproved
    {
        get => _verificationApproved;
        set
        {
            if (SetProperty(ref _verificationApproved, value))
            {
                RunVerificationCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string VerificationResult
    {
        get => _verificationResult;
        private set
        {
            if (SetProperty(ref _verificationResult, value))
            {
                OnPropertyChanged(nameof(HasVerificationResult));
            }
        }
    }

    public bool HasVerificationResult => VerificationResult.Length > 0;

    /// <summary>
    /// The profile installs and lifecycle changes use: verified only if the bundled profile is, or if this installation
    /// passed the check on its current build.
    /// </summary>
    public GameProfile ResolveProfile(KnownInstallation installation)
    {
        if (_verification is not null)
        {
            try
            {
                return _verification.GetStatus(installation).EffectiveProfile;
            }
            catch (InvalidOperationException)
            {
                // No verification record for this adapter: use the unverified bundled profile (dry runs only).
            }
        }

        // A game this build does not know is shown as missing on the Games page and is never the game in use, so this only
        // fails if that rule is broken. Never fall back to another game's rules.
        return GameProfiles.Find(installation.AdapterId)
            ?? throw new InvalidOperationException($"This build of ObsidianMM does not support the game \"{installation.AdapterId}\".");
    }

    // Explicit observations use the same installation and nonblank fingerprint guard, including the pre-launch check.
    internal void ObserveKnownBuild(KnownInstallation installation, string? build)
    {
        if (_context.ActiveGame.ActiveInstallation == installation && CompatibilityEvidence.IsKnownBuild(build))
        {
            _buildObserved?.Invoke(installation.Id, build);
        }
    }

    public void RefreshVerification()
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        _verificationStatus = null;
        if (_verification is not null && installation is not null)
        {
            try
            {
                _verificationStatus = _verification.GetStatus(installation);
                ObserveKnownBuild(installation, _verificationStatus.CurrentFingerprint);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                _verificationStatus = null;
                VerificationResult = ex.Message;
            }
        }

        OnPropertyChanged(nameof(VerificationAvailable));
        OnPropertyChanged(nameof(VerificationStatusText));
        OnPropertyChanged(nameof(NeedsVerification));
        OnPropertyChanged(nameof(IsVerifiedByCheck));
        OnPropertyChanged(nameof(CanConfirmLoad));
        RaiseVerificationCommands();
    }

    private void PreviewVerification()
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        if (_verification is null || installation is null)
        {
            return;
        }

        VerificationLines.Clear();
        VerificationBlockers.Clear();
        VerificationSteps.Clear();
        VerificationResult = string.Empty;
        VerificationApproved = false;
        _verificationPreview = _verification.Preview(installation);
        foreach (var line in _verificationPreview.Lines)
        {
            VerificationLines.Add(line);
        }

        foreach (var blocker in _verificationPreview.Blockers)
        {
            VerificationBlockers.Add(blocker);
        }

        OnPropertyChanged(nameof(HasVerificationPreview));
        OnPropertyChanged(nameof(HasVerificationBlockers));
        OnPropertyChanged(nameof(HasVerificationSteps));
        RaiseVerificationCommands();
    }

    private async Task RunVerificationAsync()
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        if (_verification is null || installation is null || _verificationPreview is not { CanRun: true } || !VerificationApproved)
        {
            return;
        }

        _context.IsBusy = true;
        try
        {
            var report = await Task.Run(() => _verification.RunAsync(installation, CancellationToken.None)).ConfigureAwait(true);
            VerificationSteps.Clear();
            foreach (var step in report.Steps)
            {
                VerificationSteps.Add((step.Passed ? "Passed: " : "Failed: ") + step.Name + " — " + step.Detail);
            }

            VerificationResult = report.Passed
                ? "Verification passed. Mod installs are now enabled for this game build. Install one mod, launch the game, and confirm below that it worked."
                : "Verification did not pass. Nothing was recorded, and installs stay dry runs.";
            _context.Log.Log(report.Passed ? LogLevel.Info : LogLevel.Warning, "verification",
                VerificationResult + " " + string.Join("; ", report.Steps.Select(s => (s.Passed ? "passed " : "FAILED ") + s.Name + ": " + s.Detail)));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _context.Log.Error("verification", "The verification check could not run.", ex);
            VerificationResult = ex.Message;
        }
        finally
        {
            _verificationPreview = null;
            VerificationApproved = false;
            VerificationLines.Clear();
            VerificationBlockers.Clear();
            OnPropertyChanged(nameof(HasVerificationPreview));
            OnPropertyChanged(nameof(HasVerificationBlockers));
            OnPropertyChanged(nameof(HasVerificationSteps));
            _context.IsBusy = false;
            RefreshVerification();
            _installedChanged();
        }
    }

    private void ConfirmLoad()
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        if (_verification is null || installation is null)
        {
            return;
        }

        try
        {
            _verification.ConfirmLoad(installation);
            VerificationResult = "Thanks. Recorded that a mod loaded in game on this build.";
        }
        catch (InvalidOperationException ex)
        {
            VerificationResult = ex.Message;
        }

        RefreshVerification();
    }

    private void Revoke()
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        if (_verification is null || installation is null)
        {
            return;
        }

        _verification.Revoke(installation);
        VerificationResult = "Verification removed. Installs are dry runs again until the check passes.";
        RefreshVerification();
    }

    /// <summary>Another game was chosen: a preview or results for the old game are dropped.</summary>
    internal void ClearPerGameState()
    {
        _verificationPreview = null;
        VerificationApproved = false;
        VerificationLines.Clear();
        VerificationBlockers.Clear();
        VerificationSteps.Clear();
        VerificationResult = string.Empty;
        OnPropertyChanged(nameof(HasVerificationPreview));
        OnPropertyChanged(nameof(HasVerificationBlockers));
        OnPropertyChanged(nameof(HasVerificationSteps));
        RaiseVerificationCommands();
    }

    internal void RaiseVerificationCommands()
    {
        PreviewVerificationCommand.NotifyCanExecuteChanged();
        RunVerificationCommand.NotifyCanExecuteChanged();
        ConfirmLoadCommand.NotifyCanExecuteChanged();
        RevokeVerificationCommand.NotifyCanExecuteChanged();
    }
}
