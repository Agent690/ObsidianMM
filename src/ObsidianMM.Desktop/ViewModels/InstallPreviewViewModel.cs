using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Installation;
using ObsidianMM.Deployment;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>A selectable option ("Option A") or file in the install preview.</summary>
public sealed class InstallChoice(string id, string label, bool isSelected, Action<InstallChoice> changed) : ObservableObject
{
    private bool _isSelected = isSelected;

    public string Id { get; } = id;

    public string Label { get; } = label;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                changed(this);
            }
        }
    }
}

/// <summary>
/// Install preview and approval on My Mods (Phase 09; its own view model since S06). Shows the exact plan, what blocks it
/// and what needs review; the Install button is the user's approval of exactly that plan. Smart Auto installs without the
/// click only when the policy says so. For games whose support is not verified yet this is a dry run only.
/// </summary>
public sealed class InstallPreviewViewModel : ObservableObject
{
    private readonly MyModsContext _context;
    private readonly IInstallService? _installer;
    private readonly IInstallSettingsStore? _installSettings;
    private readonly VerificationPanelViewModel _verification;
    private readonly Func<string?> _checkedPath;
    private readonly Action _installedChanged;
    private CancellationTokenSource? _cts;
    private InstallSession? _session;
    private InstallPreview? _preview;
    private bool _codeConsent;
    private bool _suppressRefresh;
    private string _decisionText = string.Empty;
    private string _installResultText = string.Empty;
    private bool _hasPreview;
    private InstallSettings _settings = InstallSettings.Default;
    private bool _smartAutoRule;

    /// <param name="checkedPath">The archive the page last checked, which the preview installs from.</param>
    /// <param name="installedChanged">Called after an install, so the installed-mods list shows it.</param>
    private readonly ICompatibilityChecker? _compatibility;
    private string? _installCompatibility;

    internal InstallPreviewViewModel(
        MyModsContext context,
        IInstallService? installer,
        IInstallSettingsStore? installSettings,
        VerificationPanelViewModel verification,
        Func<string?> checkedPath,
        Action installedChanged,
        ICompatibilityChecker? compatibility = null)
    {
        _compatibility = compatibility;
        _context = context;
        _installer = installer;
        _installSettings = installSettings;
        _verification = verification;
        _checkedPath = checkedPath;
        _installedChanged = installedChanged;
        PreviewInstallCommand = new AsyncRelayCommand(PreviewInstallAsync, () => CanPreviewInstall);
        InstallCommand = new AsyncRelayCommand(InstallAsync, () => _preview is { IsDryRunOnly: false } && !_context.IsBusy && (!CodeConsentRequired || _codeConsent));
        DiscardPreviewCommand = new RelayCommand(DiscardPreview, () => _session is not null && !_context.IsBusy);
        if (_installSettings is not null)
        {
            _settings = _installSettings.Load();
            LoadRule();
        }

        _context.BusyChanged += (_, _) => RaiseInstallCommands();
    }

    public IAsyncRelayCommand PreviewInstallCommand { get; }

    public IAsyncRelayCommand InstallCommand { get; }

    public IRelayCommand DiscardPreviewCommand { get; }

    public ObservableCollection<InstallChoice> VariantChoices { get; } = [];

    public ObservableCollection<InstallChoice> FileChoices { get; } = [];

    public ObservableCollection<string> PlanLines { get; } = [];

    public ObservableCollection<string> Blockers { get; } = [];

    public ObservableCollection<string> ReviewItems { get; } = [];

    public bool InstallAvailable => _installer is not null;

    public bool CanPreviewInstall => _installer is not null && _checkedPath() is not null && _context.ActiveGame.ActiveInstallation is not null && !_context.IsBusy;

    public bool HasPreview
    {
        get => _hasPreview;
        private set => SetProperty(ref _hasPreview, value);
    }

    public bool HasVariantChoices => VariantChoices.Count > 0;

    public bool ShowFileChoices => _settings.Mode == InstallMode.AdvancedManual && FileChoices.Count > 0;

    public bool HasBlockers => Blockers.Count > 0;

    /// <summary>U05: what the install changes, what was checked and what is backed up first.</summary>
    public SafetyConfirmation? Confirmation
    {
        get
        {
            if (_preview is null)
            {
                return null;
            }

            var confirmation = SafetyConfirmation.ForInstall(
                _preview.RegistersOnly ? $"Add the new version: {_preview.Session.OriginalFileName}" : $"Install {_preview.Session.OriginalFileName}",
                _preview.Plan,
                _preview.RegistersOnly,
                _preview.Decision.Blockers,
                _preview.IsDryRunOnly);
            return confirmation with { Compatibility = _installCompatibility };
        }
    }

    // What the compatibility check knows about this archive: a framework is compared with the versions confirmed on this build.
    private string? InstallCompatibility(InstallPreview preview)
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        if (_compatibility is null || installation is null)
        {
            return null;
        }

        var targets = preview.Plan?.Steps.Select(s => s.RelativePath).ToList() ?? preview.Files.Select(f => f.TargetRelativePath).ToList();
        var game = new LifecycleGame(installation.Id, installation.RootPath, _verification.ResolveProfile(installation));
        try
        {
            return _compatibility.ForNewFiles(game, targets, _verification.Status)?.Text
                ?? "New on this PC: not confirmed on this game build until you check it in game.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return "The compatibility check could not finish: " + ex.Message;
        }
    }

    public bool HasReviewItems => ReviewItems.Count > 0;

    public bool IsDryRunOnly => _preview?.IsDryRunOnly ?? true;

    /// <summary>The Install button is only shown for a preview that can actually run.</summary>
    public bool CanInstall => HasPreview && !IsDryRunOnly;

    /// <summary>The package adds code the game runs (a framework or framework mod), so a separate consent is needed.</summary>
    public bool CodeConsentRequired => _preview is { IsDryRunOnly: false, Decision.RequiresCodeConsent: true };

    /// <summary>"I understand this adds code the game runs, and I trust its source." Reset for every new preview.</summary>
    public bool CodeConsent
    {
        get => _codeConsent;
        set
        {
            if (SetProperty(ref _codeConsent, value))
            {
                InstallCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool HasPlanLines => PlanLines.Count > 0;

    public string DecisionText
    {
        get => _decisionText;
        private set => SetProperty(ref _decisionText, value);
    }

    public string InstallResultText
    {
        get => _installResultText;
        private set
        {
            if (SetProperty(ref _installResultText, value))
            {
                OnPropertyChanged(nameof(HasInstallResult));
            }
        }
    }

    public bool HasInstallResult => InstallResultText.Length > 0;

    public string InstallButtonText => _preview?.Decision.RequiresConfirmation == true && _preview.Decision.ReviewItems.Count > 0
        ? "I have reviewed this — install"
        : "Install";

    // ── Install settings (stored in the database; changing them voids any approval) ──

    public bool IsSafeInstall
    {
        get => _settings.Mode == InstallMode.SafeInstall;
        set => SetMode(value, InstallMode.SafeInstall);
    }

    public bool IsSmartAuto
    {
        get => _settings.Mode == InstallMode.SmartAuto;
        set => SetMode(value, InstallMode.SmartAuto);
    }

    public bool IsAdvancedManual
    {
        get => _settings.Mode == InstallMode.AdvancedManual;
        set => SetMode(value, InstallMode.AdvancedManual);
    }

    public bool IsBalancedSecurity
    {
        get => _settings.Security == SecurityProfile.Balanced;
        set => SetSecurity(value, SecurityProfile.Balanced);
    }

    public bool IsMaximumSecurity
    {
        get => _settings.Security == SecurityProfile.Maximum;
        set => SetSecurity(value, SecurityProfile.Maximum);
    }

    /// <summary>The scoped Smart Auto rule for the active game: PAK and IoStore mods only, revocable at any time.</summary>
    public bool SmartAutoRuleEnabled
    {
        get => _smartAutoRule;
        set
        {
            var installation = _context.ActiveGame.ActiveInstallation;
            if (_installSettings is null || installation is null || _smartAutoRule == value)
            {
                return;
            }

            if (value)
            {
                _installSettings.EnableSmartAuto(installation.Id, InstallPolicy.AutomatablePackageKinds);
            }
            else
            {
                _installSettings.RevokeSmartAuto(installation.Id);
            }

            _smartAutoRule = value;
            OnPropertyChanged();
            RefreshPreview();
        }
    }

    public string ModeExplanation => _settings.Mode switch
    {
        InstallMode.SmartAuto => "Smart Auto: recognised PAK/IoStore mods with a clean scan and nothing to review install without a click, but only for games where you turned the rule on below. Everything else still asks.",
        InstallMode.AdvancedManual => "Advanced Manual: like Safe Install, and you may leave individual files out. Safety checks still apply.",
        _ => "Safe Install: every install shows the exact plan and waits for your click.",
    };

    private void LoadRule()
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        _smartAutoRule = _installSettings is not null && installation is not null
            && InstallPolicy.RuleCovers(_installSettings.GetRule(installation.Id), _settings with { Mode = InstallMode.SmartAuto }, PackageKind.PakMod);
        OnPropertyChanged(nameof(SmartAutoRuleEnabled));
    }

    private void SetMode(bool value, InstallMode mode)
    {
        if (value && _settings.Mode != mode)
        {
            SaveSettings(_settings with { Mode = mode });
        }
    }

    private void SetSecurity(bool value, SecurityProfile security)
    {
        if (value && _settings.Security != security)
        {
            SaveSettings(_settings with { Security = security });
        }
    }

    private void SaveSettings(InstallSettings settings)
    {
        _settings = settings;
        _installSettings?.Save(settings);
        OnPropertyChanged(nameof(IsSafeInstall));
        OnPropertyChanged(nameof(IsSmartAuto));
        OnPropertyChanged(nameof(IsAdvancedManual));
        OnPropertyChanged(nameof(IsBalancedSecurity));
        OnPropertyChanged(nameof(IsMaximumSecurity));
        OnPropertyChanged(nameof(ModeExplanation));
        OnPropertyChanged(nameof(ShowFileChoices));
        LoadRule();
        RefreshPreview();
    }

    /// <summary>Stops a preview that is being prepared (the page's Cancel button).</summary>
    internal void CancelRunning() => _cts?.Cancel();

    internal void RaiseInstallCommands()
    {
        OnPropertyChanged(nameof(CanInstall));
        OnPropertyChanged(nameof(HasPlanLines));
        OnPropertyChanged(nameof(CanPreviewInstall));
        PreviewInstallCommand.NotifyCanExecuteChanged();
        InstallCommand.NotifyCanExecuteChanged();
        DiscardPreviewCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Imports the checked archive into the library, stages it from there and shows the exact plan.</summary>
    public async Task PreviewInstallAsync()
    {
        var installation = _context.ActiveGame.ActiveInstallation;
        var path = _checkedPath();
        if (_installer is null || path is null || installation is null)
        {
            return;
        }

        DiscardPreview();
        var profile = _verification.ResolveProfile(installation);
        var game = new InstallTargetGame(installation.Id, installation.RootPath, installation.BuildId, profile)
        {
            FrameworksAllowed = _verification.Status?.AllowsFrameworks == true,
        };
        _context.IsBusy = true;
        DecisionText = "Preparing the install preview…";
        _cts = new CancellationTokenSource();
        try
        {
            var token = _cts.Token;
            _session = await Task.Run(() => _installer.PrepareAsync(path, game, token), token).ConfigureAwait(true);

            _suppressRefresh = true;
            var exclusive = _session.Classification.VariantsAreExclusive;
            foreach (var variant in _session.Classification.Variants)
            {
                VariantChoices.Add(new InstallChoice(variant.Id,
                    string.Create(CultureInfo.CurrentCulture, $"{variant.Name} · {variant.Files.Count} file(s)"),
                    false, choice => OnVariantChanged(choice, exclusive)));
            }

            _suppressRefresh = false;
            OnPropertyChanged(nameof(HasVariantChoices));
            HasPreview = true;
            RefreshPreview();

            if (_preview?.Decision.AutoApproved == true)
            {
                await InstallCoreAsync(automatic: true).ConfigureAwait(true);
            }
        }
        catch (ArchiveRejectedException ex)
        {
            DecisionText = "The archive was refused. Nothing was installed.";
            InstallResultText = ex.Message;
        }
        catch (OperationCanceledException)
        {
            DecisionText = "Preview cancelled. Nothing was installed.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or DeploymentRefusedException)
        {
            DecisionText = "The install preview could not be prepared.";
            InstallResultText = ex.Message;
        }
        finally
        {
            _context.IsBusy = false;
            _cts?.Dispose();
            _cts = null;
            RaiseInstallCommands();
        }
    }

    private void OnVariantChanged(InstallChoice choice, bool exclusive)
    {
        if (_suppressRefresh)
        {
            return;
        }

        if (exclusive && choice.IsSelected)
        {
            // One option at a time: picking one clears the others.
            _suppressRefresh = true;
            foreach (var other in VariantChoices.Where(v => v != choice))
            {
                other.IsSelected = false;
            }

            _suppressRefresh = false;
        }

        RefreshPreview();
    }

    /// <summary>Rebuilds the plan for the current choices and settings. Any earlier approval is void.</summary>
    private void RefreshPreview()
    {
        if (_installer is null || _session is null || _suppressRefresh)
        {
            return;
        }

        if (_preview is not null)
        {
            _installer.Release(_preview);
        }

        var chosen = VariantChoices.Where(v => v.IsSelected).Select(v => v.Id).ToList();

        // File choices follow the chosen options; files the user unticked stay unticked across refreshes.
        var excluded = FileChoices.Where(f => !f.IsSelected).Select(f => f.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<TargetFile> candidates;
        try
        {
            candidates = _session.Classification.Resolve(chosen);
        }
        catch (InvalidOperationException)
        {
            candidates = [];
        }

        _suppressRefresh = true;
        FileChoices.Clear();
        foreach (var file in candidates)
        {
            FileChoices.Add(new InstallChoice(file.TargetRelativePath, file.TargetRelativePath, !excluded.Contains(file.TargetRelativePath), _ => RefreshPreview()));
        }

        _suppressRefresh = false;
        var activeExclusions = _settings.Mode == InstallMode.AdvancedManual
            ? FileChoices.Where(f => !f.IsSelected).Select(f => f.Id).ToList()
            : [];

        _preview = _installer.Preview(_session, chosen, activeExclusions);
        CodeConsent = false;
        OnPropertyChanged(nameof(CodeConsentRequired));
        ShowPreview(_preview);
    }

    private void ShowPreview(InstallPreview preview)
    {
        _installCompatibility = InstallCompatibility(preview);
        PlanLines.Clear();
        Blockers.Clear();
        ReviewItems.Clear();

        if (preview.Plan is { } plan)
        {
            foreach (var step in plan.Steps)
            {
                PlanLines.Add(step.Action switch
                {
                    StepAction.Add => "Add  " + step.RelativePath,
                    StepAction.AddOwner => "Share  " + step.RelativePath + "  (identical file already installed)",
                    StepAction.Remove => "Remove  " + step.RelativePath,
                    _ => "Release  " + step.RelativePath,
                });
            }
        }

        foreach (var blocker in preview.Decision.Blockers)
        {
            Blockers.Add(blocker);
        }

        foreach (var item in preview.Decision.ReviewItems)
        {
            ReviewItems.Add(item);
        }

        DecisionText = preview switch
        {
            { Decision.AutoApproved: true } => "Smart Auto: this install is covered by your rule and will run without a click.",
            { IsDryRunOnly: true, Plan: not null } => "Dry run only. This is exactly what would happen; nothing will be changed.",
            { IsDryRunOnly: true } => "Nothing can be installed from this archive with the current choices.",
            { Decision.ReviewItems.Count: > 0 } => "Ready to install after you review the items below.",
            _ => "Ready to install. Only the changes listed below will be made.",
        };

        OnPropertyChanged(nameof(HasBlockers));
        OnPropertyChanged(nameof(HasReviewItems));
        OnPropertyChanged(nameof(IsDryRunOnly));
        OnPropertyChanged(nameof(CanInstall));
        OnPropertyChanged(nameof(Confirmation));
        OnPropertyChanged(nameof(HasPlanLines));
        OnPropertyChanged(nameof(ShowFileChoices));
        OnPropertyChanged(nameof(InstallButtonText));
        RaiseInstallCommands();
    }

    private Task InstallAsync() => InstallCoreAsync(automatic: false);

    private async Task InstallCoreAsync(bool automatic)
    {
        var preview = _preview;
        if (_installer is null || _session is null || preview is null || preview.IsDryRunOnly || preview.Approval is not { } approval)
        {
            return;
        }

        if (preview.Decision.RequiresCodeConsent && !_codeConsent)
        {
            return;
        }

        approval = approval with { CodeConsent = _codeConsent };
        var shared = preview.Plan?.Steps.Count(s => s.Action == StepAction.AddOwner) ?? 0;

        _context.IsBusy = true;
        RaiseInstallCommands();
        try
        {
            var result = await Task.Run(() => _installer.Install(preview, approval)).ConfigureAwait(true);
            InstallResultText = string.Create(CultureInfo.CurrentCulture,
                $"{(automatic ? "Installed automatically under your Smart Auto rule" : "Installed")}: {result.FilesWritten} file(s) added, {shared} shared with mods already installed.");
            DecisionText = "Installed.";
            _context.Log.Info("install", $"{InstallResultText} Archive {preview.Session.Archive.Sha256}.");
            _session = null;
            _preview = null;
            PlanLines.Clear();
            HasPreview = false;
            _installedChanged();
        }
        catch (Exception ex) when (ex is DeploymentRefusedException or DeploymentFailedException or InvalidOperationException or IOException)
        {
            _installer.Release(preview);
            RefreshPreview(); // the old approval is void; show the plan as it stands now
            InstallResultText = ex.Message + (ex is DeploymentFailedException { RolledBack: true } ? " The game folder was put back exactly as before." : string.Empty);
            _context.Log.Error("install", "Install failed: " + InstallResultText, ex);
            DecisionText = "Not installed.";
        }
        finally
        {
            _context.IsBusy = false;
            RaiseInstallCommands();
        }
    }

    /// <summary>Drops the current preview: pending records and the temporary copy. The library keeps the archive.</summary>
    public void DiscardPreview()
    {
        if (_installer is not null && _session is not null)
        {
            _installer.Cancel(_session, _preview);
        }

        _session = null;
        _preview = null;
        _installCompatibility = null;
        VariantChoices.Clear();
        FileChoices.Clear();
        PlanLines.Clear();
        Blockers.Clear();
        ReviewItems.Clear();
        DecisionText = string.Empty;
        InstallResultText = string.Empty;
        HasPreview = false;
        OnPropertyChanged(nameof(Confirmation));
        OnPropertyChanged(nameof(HasVariantChoices));
        OnPropertyChanged(nameof(HasBlockers));
        OnPropertyChanged(nameof(HasReviewItems));
        OnPropertyChanged(nameof(ShowFileChoices));
        RaiseInstallCommands();
    }
}
