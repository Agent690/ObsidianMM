using ObsidianMM.Core.Deployment;

namespace ObsidianMM.Deployment;

/// <summary>A change in a bulk run no longer matches what was shown in the preview, so it was not made (S01, RISK-002).</summary>
public sealed class PreviewMismatchException(string message) : InvalidOperationException(message);

public sealed partial class ModLifecycleService
{
    /// <summary>
    /// A bulk run rebuilds each mod's plan just before it runs (see <see cref="ApplyAsync"/>). The rebuilt plan may differ
    /// from the preview only where an earlier change in the same run explains it: a file that change just wrote is
    /// shared instead of written again, and a file it just released is deleted instead of kept. Any other difference
    /// means the game folder or the mod records changed after the preview. Returns that difference, or null if none.
    /// </summary>
    internal static string? PreviewDifference(ModChange previewed, DeploymentPlan? rebuilt, IReadOnlySet<string> touchedInThisRun)
    {
        if (rebuilt is null)
        {
            return previewed.Plan is null ? null : "the files to change could not be worked out again";
        }

        if (previewed.Plan is null)
        {
            // A version switch shows the new version's files; its exact plan can only be made once the old files are gone.
            return DifferenceFromFiles(previewed.Files, rebuilt);
        }

        var before = Ordered(previewed.Plan.Steps);
        var now = Ordered(rebuilt.Steps);
        if (before.Count != now.Count)
        {
            return "a different set of files would now be changed";
        }

        for (var i = 0; i < before.Count; i++)
        {
            var (a, b) = (before[i], now[i]);
            if (a.ModFileId != b.ModFileId || !SamePath(a.RelativePath, b.RelativePath))
            {
                return "a different set of files would now be changed";
            }

            var same = a.Action == b.Action && a.ExpectedSha256 == b.ExpectedSha256 && a.NewSha256 == b.NewSha256;
            if (same || (touchedInThisRun.Contains(a.RelativePath) && IsOwnershipShift(a, b)))
            {
                continue;
            }

            return $"{a.RelativePath} would now be {Verb(b.Action)}, but the preview showed it {Verb(a.Action)}";
        }

        return null;
    }

    private static string? DifferenceFromFiles(IReadOnlyList<DeploymentFile> files, DeploymentPlan rebuilt)
    {
        var byId = files.ToDictionary(f => f.ModFileId);
        if (rebuilt.Steps.Count != files.Count)
        {
            return "a different set of files would now be changed";
        }

        foreach (var step in rebuilt.Steps)
        {
            if (!byId.TryGetValue(step.ModFileId, out var file) || !SamePath(file.RelativePath, step.RelativePath)
                || step.Action is not (StepAction.Add or StepAction.AddOwner) || step.NewSha256 != file.Sha256)
            {
                return $"{step.RelativePath} would now be {Verb(step.Action)}, which the preview did not show";
            }
        }

        return null;
    }

    /// <summary>Write ↔ share, or delete ↔ keep-for-another-mod, with the same content: what an earlier change in the run causes.</summary>
    private static bool IsOwnershipShift(PlannedStep a, PlannedStep b) => (a.Action, b.Action) switch
    {
        (StepAction.Add, StepAction.AddOwner) or (StepAction.AddOwner, StepAction.Add) => a.NewSha256 == b.NewSha256,
        (StepAction.Remove, StepAction.RemoveOwner) or (StepAction.RemoveOwner, StepAction.Remove) => true,
        _ => false,
    };

    private static List<PlannedStep> Ordered(IReadOnlyList<PlannedStep> steps) =>
        [.. steps.OrderBy(s => s.ModFileId).ThenBy(s => s.RelativePath, StringComparer.OrdinalIgnoreCase)];

    private static bool SamePath(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string Verb(StepAction action) => action switch
    {
        StepAction.Add => "written",
        StepAction.AddOwner => "shared with another mod",
        StepAction.Remove => "deleted",
        StepAction.RemoveOwner => "kept for another mod",
        StepAction.Restore => "repaired",
        _ => "changed",
    };
}
