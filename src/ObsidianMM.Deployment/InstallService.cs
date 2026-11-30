using System.Globalization;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Deployment;

/// <summary>The game an install goes into.</summary>
public sealed record InstallTargetGame(long InstallationId, string GameRoot, string? BuildId, GameProfile Profile)
{
    public InstallationTarget Target => new(InstallationId, GameRoot);
}

/// <summary>An archive imported into the library and staged from that immutable copy, ready to preview.</summary>
public sealed record InstallSession(
    InstallTargetGame Game,
    string OriginalFileName,
    StoredArchive Archive,
    StagingResult Staging,
    ClassificationResult Classification);

/// <summary>
/// The exact install that would run: files, deployment plan, policy decision and the approval it is bound to.
/// <see cref="Registration"/> is null for previews that cannot run (dry run only).
/// </summary>
public sealed record InstallPreview(
    InstallSession Session,
    IReadOnlyList<TargetFile> Files,
    DeploymentPlan? Plan,
    InstallDecision Decision,
    RegisteredVersion? Registration,
    InstallApproval? Approval,
    InstallSettings Settings)
{
    public bool IsDryRunOnly => Registration is null || Plan is null || !Decision.Allowed;
}

/// <summary>The install pipeline as the UI sees it. See <see cref="InstallService"/>.</summary>
public interface IInstallService
{
    Task<InstallSession> PrepareAsync(string sourcePath, InstallTargetGame game, CancellationToken cancellationToken);

    InstallPreview Preview(InstallSession session, IReadOnlyCollection<string> chosenVariantIds, IReadOnlyCollection<string> excludedTargets);

    DeploymentResult Install(InstallPreview preview, InstallApproval approval, CancellationToken cancellationToken = default);

    /// <summary>Drops a preview's pending registration (if any). Safe to call more than once.</summary>
    void Release(InstallPreview preview);

    /// <summary>Gives the whole session up: pending registration and staging copy. The library keeps the archive.</summary>
    void Cancel(InstallSession session, InstallPreview? preview);
}

/// <summary>
/// Install pipeline (Phase 09): import the archive into the immutable library → stage from that copy → classify →
/// pick options → conflict scan → policy decision → exact plan → user approval (or Smart Auto) → re-check → deploy →
/// record. Every step before deployment is read-only for the game folder; only <see cref="DeploymentCoordinator"/> writes.
/// </summary>
public sealed class InstallService(
    IContentLibrary library,
    IArchiveStager stager,
    IPackageClassifier classifier,
    DeploymentCoordinator coordinator,
    ConflictScanner conflicts,
    IModRepository mods,
    IInstallSettingsStore settingsStore,
    StoragePaths paths,
    ILifecycleHistory? history = null) : IInstallService
{
    public async Task<InstallSession> PrepareAsync(string sourcePath, InstallTargetGame game, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentNullException.ThrowIfNull(game);

        var stored = library.Import(sourcePath, cancellationToken);
        var libraryCopy = Path.Combine(paths.LibraryRoot, stored.RelativePath.Replace('/', Path.DirectorySeparatorChar));

        // Stage from the library's immutable copy, so what is installed is exactly what was hashed and kept.
        var staging = await stager.StageAsync(libraryCopy, cancellationToken).ConfigureAwait(false);
        var classification = classifier.Classify(staging, game.Profile);
        return new InstallSession(game, Path.GetFileName(sourcePath), stored, staging, classification);
    }

    /// <summary>
    /// Builds the exact plan for the chosen options. Read-only for the game folder. If the policy allows the install,
    /// the mod version is registered as pending (removed again on cancel) so the plan carries real ownership ids.
    /// </summary>
    public InstallPreview Preview(InstallSession session, IReadOnlyCollection<string> chosenVariantIds, IReadOnlyCollection<string> excludedTargets)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(chosenVariantIds);
        ArgumentNullException.ThrowIfNull(excludedTargets);

        var settings = settingsStore.Load();
        var rule = settingsStore.GetRule(session.Game.InstallationId);
        var extraBlockers = new List<string>();

        IReadOnlyList<TargetFile> files = [];
        try
        {
            files = session.Classification.Status is ClassificationStatus.Ready or ClassificationStatus.NeedsChoice
                ? session.Classification.Resolve(chosenVariantIds)
                : [];
        }
        catch (InvalidOperationException ex)
        {
            extraBlockers.Add(ex.Message);
        }

        var excluded = new HashSet<string>(excludedTargets, StringComparer.OrdinalIgnoreCase);
        var selected = files.Where(f => !excluded.Contains(f.TargetRelativePath)).ToList();
        var excludedCount = files.Count - selected.Count;

        var found = selected.Count == 0
            ? []
            : conflicts.Scan(session.Game.Target, session.Game.Profile.ModsRelativePath, selected);

        var decision = InstallPolicy.Evaluate(new InstallContext(
            session.Game.Profile,
            session.Classification,
            selected,
            session.Staging.Scan,
            found,
            session.Staging.ContainsGameLoadedCode,
            settings,
            rule,
            excludedCount));

        if (extraBlockers.Count > 0)
        {
            decision = decision with { Allowed = false, RequiresConfirmation = false, AutoApproved = false, Blockers = [.. extraBlockers, .. decision.Blockers] };
        }

        if (selected.Count == 0)
        {
            return new InstallPreview(session, selected, null, decision, null, null, settings);
        }

        RegisteredVersion? registration = null;
        DeploymentPlan? plan;
        try
        {
            if (decision.Allowed)
            {
                registration = mods.RegisterPending(session.Game.InstallationId,
                    ModName(session.OriginalFileName), session.Archive, session.OriginalFileName, selected);
            }

            // Without a registration the plan uses placeholder ids: a dry run that can be shown but never executed.
            var deploymentFiles = selected.Select((f, i) => new DeploymentFile(
                f.TargetRelativePath,
                Path.Combine(session.Staging.Directory, f.SourceRelativePath.Replace('\\', Path.DirectorySeparatorChar)),
                f.Sha256,
                f.SizeBytes,
                registration?.ModFileIdsByTarget[f.TargetRelativePath] ?? -(i + 1))).ToList();

            plan = coordinator.PlanInstall(session.Game.Target, session.Game.Profile.ModsRelativePath, deploymentFiles);
        }
        catch (DeploymentRefusedException ex)
        {
            if (registration is not null)
            {
                mods.DiscardPending(registration.ModVersionId);
            }

            // A collision the conflict scan already explained is not repeated; anything else (drift, unsafe path) is added.
            var explained = ex.RelativePath is not null && found.Any(x => x.Blocks && string.Equals(x.TargetRelativePath, ex.RelativePath, StringComparison.OrdinalIgnoreCase));
            var message = ex.RelativePath is null ? ex.Message : $"{ex.RelativePath}: {ex.Message}";
            decision = decision with { Allowed = false, RequiresConfirmation = false, AutoApproved = false, Blockers = explained ? decision.Blockers : [.. decision.Blockers, message] };
            return new InstallPreview(session, selected, null, decision, null, null, settings);
        }

        var approval = registration is null
            ? null
            : new InstallApproval(plan.PlanHash, session.Archive.Sha256, session.Game.BuildId, settings.PolicyRevision);

        return new InstallPreview(session, selected, plan, decision, registration, approval, settings);
    }

    /// <summary>
    /// Runs an approved install. Every element of the approval is re-checked first; the deployment coordinator then
    /// re-checks the disk. Returns the deployment result; on failure nothing is left registered unless recovery is blocked.
    /// </summary>
    public DeploymentResult Install(InstallPreview preview, InstallApproval approval, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(approval);

        if (preview.IsDryRunOnly)
        {
            throw new InvalidOperationException("This preview cannot be installed: " + string.Join(" ", preview.Decision.Blockers));
        }

        if (approval != preview.Approval)
        {
            throw new DeploymentRefusedException(RefusalReason.StalePlan, "The approval does not match this exact install.");
        }

        var current = settingsStore.Load();
        if (current.PolicyRevision != approval.PolicyRevision)
        {
            throw new DeploymentRefusedException(RefusalReason.StalePlan, "Install settings changed after the preview. Please review it again.");
        }

        if (library.Verify(preview.Session.Archive, cancellationToken) != ArchiveIntegrity.Verified)
        {
            throw new DeploymentRefusedException(RefusalReason.SourceChanged, "The archive in the library changed or is missing. Please check it again.");
        }

        var registration = preview.Registration!;
        DeploymentResult result;
        try
        {
            result = coordinator.Execute(preview.Plan!, cancellationToken);
        }
        catch (DeploymentRefusedException)
        {
            mods.DiscardPending(registration.ModVersionId);
            throw;
        }
        catch (DeploymentFailedException ex) when (ex.RolledBack)
        {
            mods.DiscardPending(registration.ModVersionId);
            throw;
        }

        mods.MarkInstalled(preview.Session.Game.InstallationId, registration.ModVersionId);
        history?.Record(preview.Session.Game.InstallationId, HistoryKind.Install, [registration.ModVersionId]);
        stager.Discard(preview.Session.Staging);
        return result;
    }

    public void Release(InstallPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (preview.Registration is { } registration)
        {
            mods.DiscardPending(registration.ModVersionId);
        }
    }

    public void Cancel(InstallSession session, InstallPreview? preview)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (preview is not null)
        {
            Release(preview);
        }

        stager.Discard(session.Staging);
    }

    internal static string ModName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ').Trim();
        return name.Length == 0 ? "Unnamed mod" : name.Length > 120 ? name[..120] : name;
    }

    public static string Describe(DeploymentPlan plan) => string.Create(CultureInfo.CurrentCulture,
        $"{plan.FilesWritten} file(s) added, {plan.Steps.Count(s => s.Action == StepAction.AddOwner)} shared");
}
