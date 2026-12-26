using System.Globalization;
using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;

namespace ObsidianMM.Deployment;

public interface IModDoctor
{
    /// <summary>Read-only checks of one game. Changes nothing.</summary>
    Task<DoctorReport> ExamineAsync(LifecycleGame game, KnownInstallation installation, VerificationStatus? verification, CancellationToken cancellationToken);
}

/// <summary>
/// Smart Mod Doctor (Phase 17): read-only checks that report evidence and the action that fixes each finding. Blockers are
/// the known critical issues that pre-launch checks stop on: an interrupted change that needs review, installed mod files
/// that are missing or changed, and enabled mods whose requirements are not met or that are declared to conflict.
/// </summary>
public sealed class ModDoctor(
    IModLifecycle lifecycle,
    IModRepository mods,
    IDeploymentStore deployments,
    IGameRunningProbe probe,
    StoragePaths paths,
    IModRelationStore? relations = null,
    ICompatibilityStore? compatibility = null,
    IDownloadJobStore? downloads = null,
    ISaveBackups? saves = null,
    Func<string, long>? freeSpace = null,
    TimeProvider? time = null,
    ICompatibilityChecker? checker = null) : IModDoctor
{
    public const long LowSpaceBytes = 2L * 1024 * 1024 * 1024;
    public const string SaveBackupFindingId = "saves";
    private const int MaxEvidence = 20;

    private readonly Func<string, long> _freeSpace = freeSpace ?? (path => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).AvailableFreeSpace);
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public Task<DoctorReport> ExamineAsync(LifecycleGame game, KnownInstallation installation, VerificationStatus? verification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(installation);
        return Task.Run(() => Examine(game, installation, verification), cancellationToken);
    }

    private DoctorReport Examine(LifecycleGame game, KnownInstallation installation, VerificationStatus? verification)
    {
        var findings = new List<DoctorFinding>();
        var installed = mods.ListInstalled(game.InstallationId).Where(m => m.Name != GameVerificationService.ProbeModName).ToList();
        var enabled = installed.Where(m => m.Enabled).ToList();
        var allFiles = mods.GetInstalledFiles(game.InstallationId); // one read for all mods (S09)
        var files = installed.ToDictionary(m => m.ModVersionId, m => allFiles.GetValueOrDefault(m.ModVersionId, []));

        // 1. An interrupted change that recovery could not finish locks the game.
        if (deployments.HasBlockedTransactions(game.InstallationId))
        {
            findings.Add(new DoctorFinding("recovery", FindingSeverity.Blocker, "An interrupted change needs review",
                "A change to this game's folder was interrupted and could not be finished or undone automatically. Every change to this game is locked until it is resolved.",
                ["Recovery is blocked for this installation (see the log for the step that failed)."], FindingAction.None,
                "Close ObsidianMM and start it again to retry recovery. If it stays blocked, keep the log and do not change the mods folder by hand."));
        }

        // 2. Files ObsidianMM installed that are missing or were changed by something else.
        var broken = lifecycle.CheckIntegrity(game).Where(c => c.Health != FileHealth.Ok).ToList();
        if (broken.Count > 0)
        {
            findings.Add(new DoctorFinding("integrity", FindingSeverity.Blocker,
                string.Create(CultureInfo.CurrentCulture, $"{broken.Count} installed mod file(s) are missing or changed"),
                "The game folder no longer matches what ObsidianMM installed. The game may load a broken or partial mod.",
                Evidence(broken.Select(c => $"{c.ModName}: {c.File.TargetRelativePath} is {(c.Health == FileHealth.Missing ? "missing" : "changed")}")),
                FindingAction.CheckFiles, "Open My Mods and use Check files, then Repair the mods listed."));
        }

        // 3. Requirements and declared conflicts between enabled mods.
        var roles = installed.ToDictionary(m => m.ModVersionId, m => DeployRoots.Role(game.Profile, files[m.ModVersionId].Select(f => f.TargetRelativePath)));
        var declared = relations?.List(game.InstallationId) ?? [];
        var unmet = new List<string>();
        foreach (var mod in enabled)
        {
            if (roles[mod.ModVersionId].Requires is { } framework && !enabled.Any(m => roles[m.ModVersionId].Provides?.Id == framework.Id))
            {
                unmet.Add($"{mod.Name} needs {framework.DisplayName}, which is not enabled");
            }

            foreach (var need in declared.Where(r => r.Kind == ModRelationKind.Requires && r.ModId == mod.ModId))
            {
                if (!enabled.Any(m => m.ModId == need.OtherModId))
                {
                    unmet.Add($"{mod.Name} needs {installed.FirstOrDefault(m => m.ModId == need.OtherModId)?.Name ?? "a mod that is not installed"}, which is not enabled");
                }
            }
        }

        if (unmet.Count > 0)
        {
            findings.Add(new DoctorFinding("requirements", FindingSeverity.Blocker, "Enabled mods are missing what they need",
                "These mods were enabled without something they depend on, so they will probably not work or may crash the game.",
                Evidence(unmet), FindingAction.OpenMyMods, "Enable what they need, or disable them, on My Mods."));
        }

        var conflicts = declared.Where(r => r.Kind == ModRelationKind.Incompatible
                && enabled.Any(m => m.ModId == r.ModId) && enabled.Any(m => m.ModId == r.OtherModId))
            .Select(r => $"{installed.First(m => m.ModId == r.ModId).Name} conflicts with {installed.First(m => m.ModId == r.OtherModId).Name}")
            .ToList();
        if (conflicts.Count > 0)
        {
            findings.Add(new DoctorFinding("conflicts", FindingSeverity.Blocker, "Mods you marked as conflicting are both enabled",
                "You recorded that these mods must not be used together.", Evidence(conflicts), FindingAction.OpenProfiles,
                "Disable one of each pair on My Mods, or remove the relationship on the Profiles page if it no longer applies."));
        }

        // 4. Verification of this game build, and the framework folder check for code mods.
        if (installed.Count > 0 && verification is { AllowsChanges: false })
        {
            findings.Add(new DoctorFinding("verification", FindingSeverity.Warning,
                verification.State == VerificationState.Outdated ? "The game was updated since the verification check" : "This game build is not verified",
                "Until the verification check passes on the current build, mods cannot be installed, enabled or repaired. Installed mods stay as they are.",
                [verification.Message], FindingAction.RunVerification, "Run the verification check on My Mods."));
        }

        var code = enabled.Where(m => roles[m.ModVersionId].IsCode).Select(m => m.Name).ToList();
        if (code.Count > 0 && verification is not null && !verification.AllowsFrameworks)
        {
            findings.Add(new DoctorFinding("framework-check", FindingSeverity.Warning, "Code mods are enabled but the framework folder check is out of date",
                "Frameworks and code mods stay installed, but they cannot be enabled again or repaired until the check covers the framework folder on this build.",
                Evidence(code), FindingAction.RunVerification, "Run the verification check on My Mods again."));
        }

        // 5. Compatibility evidence for this build.
        if (compatibility is not null && enabled.Count > 0)
        {
            var records = compatibility.ListLatest(game.InstallationId).ToDictionary(r => r.ModVersionId);
            // Same rule as the compatibility check: only the latest note counts, judged against the build in use now.
            var build = verification?.CurrentFingerprint;
            var stale = enabled.Where(m => CompatibilityEvidence.Classify(records.GetValueOrDefault(m.ModVersionId), build) == CompatibilityStanding.Earlier)
                .Select(m => m.Name).ToList();
            if (stale.Count > 0)
            {
                findings.Add(new DoctorFinding("compatibility-stale", FindingSeverity.Warning, "Mods were confirmed only on an earlier game build",
                    "The game changed since you confirmed these mods worked. They may still work, but that is no longer known.",
                    Evidence(stale), FindingAction.OpenMyMods, "Start the game, check them, and press \"It works in game\" on My Mods."));
            }

            // Not confirmed: no note, a note that doesn't count (not the owner's, invalidated, without a build), a request
            // for review, or no known build. Confirmed, broken and earlier have their own findings.
            var unconfirmed = enabled.Count(m => CompatibilityEvidence.Classify(records.GetValueOrDefault(m.ModVersionId), build)
                is CompatibilityStanding.None or CompatibilityStanding.Review or CompatibilityStanding.BuildNotKnown);
            if (unconfirmed > 0)
            {
                findings.Add(new DoctorFinding("compatibility-unknown", FindingSeverity.Info,
                    string.Create(CultureInfo.CurrentCulture, $"{unconfirmed} enabled mod(s) are not confirmed on this game build"),
                    "Nobody has confirmed yet that these work on this build. That is normal for new mods.", [], FindingAction.OpenMyMods, null));
            }
        }

        // 5b. The compatibility check: enabled mods you marked as not working, and framework versions other than the ones
        // confirmed on this build. Warnings only: what blocks launch is already above (requirements, files, recovery).
        if (checker is not null && enabled.Count > 0)
        {
            var report = checker.Check(game, installation, verification, includeFiles: false);
            var enabledIds = enabled.Select(m => m.ModVersionId).ToHashSet();
            List<(string Name, CompatibilityCheck Check)> Flagged(string id) => report.Mods.Where(m => enabledIds.Contains(m.ModVersionId))
                .SelectMany(m => m.Checks.Where(c => c.Id == id).Select(c => (Name: m.Name, Check: c))).ToList();

            var marked = Flagged("build-broken");
            if (marked.Count > 0)
            {
                findings.Add(new DoctorFinding("compatibility-broken", FindingSeverity.Warning, "Enabled mods are marked as not working on this game build",
                    "You recorded that these mods don't work on the current game build. They may crash the game or do nothing.",
                    Evidence(marked.Select(m => m.Name)), FindingAction.OpenMyMods, "Disable them on My Mods, or look for versions made for this game build."));
            }

            // The check text names each confirmed version and says whether it is enabled or disabled now.
            var versions = Flagged("version-other").Concat(Flagged("version-history")).ToList();
            if (versions.Count > 0)
            {
                findings.Add(new DoctorFinding("framework-version", FindingSeverity.Warning, "A framework version that isn't confirmed on this game build is enabled",
                    "Another version of this framework was confirmed on this game build, but not this one. A framework that doesn't match the game build is a common cause of crashes at start.",
                    Evidence(versions.Select(m => $"{m.Name}: {m.Check.Text}")), FindingAction.OpenMyMods,
                    "Check it in game and choose \"It works in game\", or go back to the confirmed version."));
            }
        }

        // 6. Files in the folders ObsidianMM deploys to that it did not put there.
        var owned = enabled.SelectMany(m => files[m.ModVersionId]).Select(f => f.TargetRelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unmanaged = Unmanaged(installation.RootPath, game.Profile.ModsRelativePath, owned, recursive: true).ToList();
        if (unmanaged.Count > 0)
        {
            findings.Add(new DoctorFinding("unmanaged", FindingSeverity.Info,
                string.Create(CultureInfo.CurrentCulture, $"{unmanaged.Count} file(s) in the mods folder were not installed by ObsidianMM"),
                "They were probably added by hand or by another tool. ObsidianMM never changes or removes them, and the game still loads them.",
                Evidence(unmanaged), FindingAction.None, null));
        }

        foreach (var framework in game.Profile.Frameworks)
        {
            if (!owned.Contains(framework.ProxyTarget) && File.Exists(Path.Combine(installation.RootPath, framework.ProxyTarget.Replace('\\', Path.DirectorySeparatorChar))))
            {
                findings.Add(new DoctorFinding("manual-" + framework.Id, FindingSeverity.Info, $"{framework.DisplayName} (or another tool) seems to be installed by hand",
                    $"{framework.ProxyFileName} is next to the game executable but ObsidianMM did not put it there. ObsidianMM will not install {framework.DisplayName} over it.",
                    [framework.ProxyTarget], FindingAction.OpenFrameworks, null));
            }
        }

        // 7. Free space where the game and the library are.
        foreach (var (label, path) in new[] { ("game drive", installation.RootPath), ("library drive", paths.LibraryRoot) })
        {
            try
            {
                var free = _freeSpace(path);
                if (free < LowSpaceBytes)
                {
                    findings.Add(new DoctorFinding("space-" + label, FindingSeverity.Warning, $"Low free space on the {label}",
                        "Installs, backups and save snapshots need free space; a full drive can also make the game fail to save.",
                        [string.Create(CultureInfo.CurrentCulture, $"{free / 1024 / 1024} MB free on {Path.GetPathRoot(Path.GetFullPath(path))}")], FindingAction.None,
                        "Free some space, or remove archives you no longer need in Storage on this page."));
                }
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
            {
                // A drive that cannot be measured is not reported.
            }
        }

        // 8. Downloads that need attention.
        if (downloads is not null)
        {
            var failed = downloads.ListRecent(50).Where(j => j.State is DownloadState.Failed or DownloadState.RecoveryBlocked).Select(j => $"{j.FileName}: {j.Error}").ToList();
            if (failed.Count > 0)
            {
                findings.Add(new DoctorFinding("downloads", FindingSeverity.Info, string.Create(CultureInfo.CurrentCulture, $"{failed.Count} download(s) failed"),
                    "These downloads did not finish. Nothing was installed from them.", Evidence(failed), FindingAction.OpenDownloads, "Retry or remove them on the Downloads page."));
            }
        }

        // 9. Save backups. A detected folder is a candidate, regardless of its contents.
        if (saves is not null)
        {
            var newest = saves.List(installation).MaxBy(snapshot => snapshot.CreatedUtc);
            if (newest is not null && newest.IsStale(_time.GetUtcNow()))
            {
                findings.Add(new DoctorFinding(SaveBackupFindingId, FindingSeverity.Warning, "Latest ObsidianMM save snapshot is more than a week old",
                    "This snapshot contains files captured at that time. It may miss newer progress.",
                    [$"Snapshot created: {newest.CreatedUtc.ToLocalTime():g}"], FindingAction.OpenBackups, "Review your save folders and take a fresh snapshot on the Backups page."));
            }
            else if (newest is null && saves.Roots(installation).Any(r => r.Exists))
            {
                findings.Add(new DoctorFinding(SaveBackupFindingId, FindingSeverity.Info, "No ObsidianMM save snapshot recorded",
                    "At least one possible save folder was detected. A detected folder may not contain your active saves.",
                    [], FindingAction.OpenBackups, "Review the candidate folders and take a snapshot on the Backups page."));
            }
        }

        if (probe.IsRunning(installation.RootPath))
        {
            findings.Add(new DoctorFinding("running", FindingSeverity.Info, "The game is running",
                "Mods, saves and files are not changed while the game runs.", [], FindingAction.None, null));
        }

        return new DoctorReport(_time.GetUtcNow(), findings.OrderBy(f => f.Severity).ToList());
    }

    private static IEnumerable<string> Unmanaged(string gameRoot, string relativeFolder, HashSet<string> owned, bool recursive)
    {
        var folder = Path.Combine(gameRoot, relativeFolder.Replace('\\', Path.DirectorySeparatorChar));
        if (!Directory.Exists(folder))
        {
            return [];
        }

        try
        {
            return new DirectoryInfo(folder)
                .EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = recursive, AttributesToSkip = FileAttributes.ReparsePoint })
                .Select(f => relativeFolder + "\\" + Path.GetRelativePath(folder, f.FullName).Replace(Path.DirectorySeparatorChar, '\\'))
                .Where(r => !owned.Contains(r))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static List<string> Evidence(IEnumerable<string> items)
    {
        var list = items.ToList();
        return list.Count <= MaxEvidence ? list : [.. list.Take(MaxEvidence), string.Create(CultureInfo.CurrentCulture, $"… and {list.Count - MaxEvidence} more")];
    }
}
