using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Deployment;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>
/// Verification check (Phase 11). Until the active game passes it on its current build, every install and lifecycle
/// change is a dry run. The check itself only runs after the owner has seen exactly what it does and ticked approval.
/// </summary>
public sealed partial class MyModsViewModel
{
    private readonly IGameVerification? _verification;
    private VerificationStatus? _verificationStatus;
    private VerificationPreview? _verificationPreview;
    private bool _verificationApproved;
    private string _verificationResult = string.Empty;

    public ObservableCollection<string> VerificationLines { get; } = [];

    public ObservableCollection<string> VerificationBlockers { get; } = [];

    public ObservableCollection<string> VerificationSteps { get; } = [];

    public IRelayCommand PreviewVerificationCommand { get; private set; } = null!;

    public IAsyncRelayCommand RunVerificationCommand { get; private set; } = null!;

    public IRelayCommand ConfirmLoadCommand { get; private set; } = null!;

    public IRelayCommand RevokeVerificationCommand { get; private set; } = null!;

    public bool VerificationAvailable => _verification is not null && _activeGame.ActiveInstallation is not null;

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

    private void InitializeVerification()
    {
        PreviewVerificationCommand = new RelayCommand(PreviewVerification, () => VerificationAvailable && !IsBusy);
        RunVerificationCommand = new AsyncRelayCommand(RunVerificationAsync,
            () => _verificationPreview is { CanRun: true } && VerificationApproved && !IsBusy);
        ConfirmLoadCommand = new RelayCommand(ConfirmLoad, () => CanConfirmLoad && !IsBusy);
        RevokeVerificationCommand = new RelayCommand(Revoke, () => IsVerifiedByCheck && !IsBusy);
        RefreshVerification();
    }

    /// <summary>
    /// The profile installs and lifecycle changes use: verified only if the bundled profile is, or if this installation
    /// passed the check on its current build.
    /// </summary>
    private GameProfile ResolveProfile(KnownInstallation installation)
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

    public void RefreshVerification()
    {
        var installation = _activeGame.ActiveInstallation;
        _verificationStatus = null;
        if (_verification is not null && installation is not null)
        {
            try
            {
                _verificationStatus = _verification.GetStatus(installation);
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
        var installation = _activeGame.ActiveInstallation;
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
        var installation = _activeGame.ActiveInstallation;
        if (_verification is null || installation is null || _verificationPreview is not { CanRun: true } || !VerificationApproved)
        {
            return;
        }

        IsBusy = true;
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
            _log.Log(report.Passed ? LogLevel.Info : LogLevel.Warning, "verification",
                VerificationResult + " " + string.Join("; ", report.Steps.Select(s => (s.Passed ? "passed " : "FAILED ") + s.Name + ": " + s.Detail)));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _log.Error("verification", "The verification check could not run.", ex);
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
            IsBusy = false;
            RefreshVerification();
            RefreshInstalled();
        }
    }

    private void ConfirmLoad()
    {
        var installation = _activeGame.ActiveInstallation;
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
        var installation = _activeGame.ActiveInstallation;
        if (_verification is null || installation is null)
        {
            return;
        }

        _verification.Revoke(installation);
        VerificationResult = "Verification removed. Installs are dry runs again until the check passes.";
        RefreshVerification();
    }

    private void RaiseVerificationCommands()
    {
        if (PreviewVerificationCommand is null)
        {
            return; // Still constructing.
        }

        PreviewVerificationCommand.NotifyCanExecuteChanged();
        RunVerificationCommand.NotifyCanExecuteChanged();
        ConfirmLoadCommand.NotifyCanExecuteChanged();
        RevokeVerificationCommand.NotifyCanExecuteChanged();
    }
}
