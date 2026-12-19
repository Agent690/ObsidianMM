using System.Globalization;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Why a change can't go ahead: what happened, what that means, and what to do.</summary>
public sealed record RefusalMessage(string Cause, string Consequence, string Fix);

/// <summary>
/// Obsidian Glass V2, U05: the Safety Confirmation shown before install, update, uninstall, profile switch and restore. It
/// only describes a plan the services already made (what changes, what was checked, what is backed up first); it decides
/// nothing. Confirm still runs the flow's own command, which checks everything again.
/// </summary>
public sealed record SafetyConfirmation(string Title, string Changes, string Checks, string Backup, bool CanConfirm, RefusalMessage? Refusal)
{
    /// <summary>What the compatibility check says about the mods this change installs or enables; null when it has nothing to say.</summary>
    public string? Compatibility { get; init; }

    private const string NothingToBackUp = "Nothing is overwritten or removed, so there is nothing to back up.";

    // DeploymentCoordinator checks each file's hash before it removes or replaces it, and verifies each written file.
    private const string GameChecks = "Checked against the game folder. Each file is checked again right before it changes.";

    /// <summary>Uninstall, enable, disable, switch version, Vanilla Mode, undo and profile switch: one lifecycle plan.</summary>
    public static SafetyConfirmation ForLifecycle(LifecyclePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var steps = plan.Changes.Where(c => c.CanApply).SelectMany(c => c.Plan?.Steps ?? Array.Empty<PlannedStep>()).ToList();
        var leftAlone = plan.Changes.Count(c => !c.CanApply);

        // BUG-048: an undone uninstall of an enabled mod deploys its recorded files from the library copy, so they count as added.
        var restoredFiles = plan.Restores.Where(r => r.WasEnabled).Sum(r => r.Files.Count);
        var changes = steps.Count == 0 && restoredFiles == 0 ? "No game files change." : FileCounts(steps, restoredFiles);
        var owners = steps.Count(s => s.Action is StepAction.AddOwner or StepAction.RemoveOwner);
        if (owners > 0)
        {
            changes += owners == 1 ? " 1 shared file only changes owner." : $" {Count(owners)} shared files only change owner.";
        }

        if (leftAlone > 0)
        {
            changes += leftAlone == 1 ? " 1 mod is left alone." : $" {Count(leftAlone)} mods are left alone.";
        }

        if (plan.Restores.Count > 0)
        {
            changes += plan.Restores.Count == 1 ? " Puts back 1 uninstalled mod." : $" Puts back {Count(plan.Restores.Count)} uninstalled mods.";
        }

        if (plan.VanillaAfter is { } vanilla)
        {
            changes += vanilla ? " Then Vanilla Mode is on." : " Then Vanilla Mode is off.";
        }

        if (plan.ProfileSwitch is { } profile)
        {
            changes += $" Then \"{profile.ToName}\" becomes the active profile.";
        }

        RefusalMessage? refusal = null;
        const string unchanged = "Nothing has changed. The game folder is as it was.";
        if (plan.Blockers.Count > 0)
        {
            refusal = new RefusalMessage(FirstOf(plan.Blockers), unchanged, "Fix what the plan lists, then prepare the change again.");
        }
        else if (!plan.CanApply && plan.Changes.Count > 0)
        {
            refusal = new RefusalMessage("None of these mods can be changed now.", unchanged, "See the reason next to each mod below.");
        }
        else if (!plan.CanApply)
        {
            refusal = new RefusalMessage("There is nothing to change.", unchanged, "Choose the mods to change, then try again.");
        }

        return new SafetyConfirmation(plan.Title, changes, ChecksText(plan.Blockers.Count, GameChecks), BackupText(steps), plan.CanApply, refusal);
    }

    /// <summary>Install, or an update that only registers the new version.</summary>
    public static SafetyConfirmation ForInstall(string title, DeploymentPlan? plan, bool registersOnly, IReadOnlyList<string> blockers, bool dryRunOnly)
    {
        ArgumentNullException.ThrowIfNull(blockers);
        IReadOnlyList<PlannedStep> steps = registersOnly || plan is null ? Array.Empty<PlannedStep>() : plan.Steps;
        string changes;
        if (registersOnly)
        {
            changes = "Registers the new version. The game folder doesn't change until you switch to it.";
        }
        else if (steps.Count == 0)
        {
            changes = "No game files change.";
        }
        else
        {
            changes = FileCounts(steps);
            var shared = steps.Count(s => s.Action == StepAction.AddOwner);
            if (shared > 0)
            {
                changes += shared == 1 ? " 1 identical file is already installed and is shared." : $" {Count(shared)} identical files are already installed and are shared.";
            }
        }

        RefusalMessage? refusal = null;
        const string fix = "Fix what the preview lists, then preview the install again.";
        const string unchanged = "Nothing was installed. The game folder is unchanged.";
        if (blockers.Count > 0)
        {
            refusal = new RefusalMessage(FirstOf(blockers), unchanged, fix);
        }
        else if (plan is null && !registersOnly)
        {
            refusal = new RefusalMessage("Nothing can be installed from this archive with the current choices.", unchanged, fix);
        }

        var checks = registersOnly ? "Checked. The game folder isn't touched." : GameChecks;
        return new SafetyConfirmation(title, changes, ChecksText(blockers.Count, checks), BackupText(steps), !dryRunOnly && blockers.Count == 0, refusal);
    }

    /// <summary>Save restore or a return to the existing snapshot from before an interrupted restore.</summary>
    public static SafetyConfirmation ForRestore(string title, int replaced, int added, int removed, IReadOnlyList<string> problems,
        bool resolvesPendingRestore = false)
    {
        ArgumentNullException.ThrowIfNull(problems);
        var refusal = problems.Count == 0
            ? null
            : new RefusalMessage(FirstOf(problems), "Your saves were not changed.", "Choose another snapshot, or see Diagnostics for the save folder.");

        var changesSaves = replaced > 0 || added > 0 || removed > 0;
        var backup = (problems.Count > 0, resolvesPendingRestore, changesSaves) switch
        {
            (true, _, _) => "This blocked preview does not create a backup.",
            (_, true, _) => "Recovery uses the existing pre-restore snapshot. The partly restored saves are not backed up.",
            (_, _, true) => "If current saves exist, they are copied to a new snapshot before files change.",
            _ => "The current saves already match this snapshot.",
        };

        return new SafetyConfirmation(
            title,
            $"Save files: {Count(replaced)} replaced, {Count(added)} added, {Count(removed)} removed.",
            ChecksText(problems.Count, "Checked against the snapshot and your save folder."),
            backup,
            problems.Count == 0 && (changesSaves || resolvesPendingRestore),
            refusal);
    }

    private static string FileCounts(IReadOnlyList<PlannedStep> steps, int alsoAdded = 0) =>
        $"Game files: {Count(steps.Count(s => s.Action == StepAction.Add) + alsoAdded)} added, {Count(steps.Count(s => s.Action == StepAction.Remove))} removed, " +
        $"{Count(steps.Count(s => s.Action == StepAction.Restore))} repaired.";

    private static string ChecksText(int problems, string passed) =>
        problems == 0 ? passed : problems == 1 ? "Blocked: 1 problem found." : $"Blocked: {Count(problems)} problems found.";

    // A Remove backs the file up first; a Restore over an existing file backs that file up first (DeploymentCoordinator).
    private static string BackupText(IReadOnlyList<PlannedStep> steps)
    {
        var backedUp = steps.Count(s => s.Action == StepAction.Remove || (s.Action == StepAction.Restore && s.ExpectedSha256 is not null));
        return backedUp switch
        {
            0 => NothingToBackUp,
            1 => "Backs up 1 file first, so the change can be undone.",
            _ => $"Backs up {Count(backedUp)} files first, so the change can be undone.",
        };
    }

    private static string FirstOf(IReadOnlyList<string> problems) =>
        problems.Count == 1 ? problems[0] : $"{problems[0]} ({Count(problems.Count - 1)} more below)";

    private static string Count(int value) => value.ToString(CultureInfo.CurrentCulture);
}
