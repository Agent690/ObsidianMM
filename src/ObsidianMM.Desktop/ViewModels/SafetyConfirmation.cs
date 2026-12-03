using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Placeholder until the implementation (tests first).</summary>
public sealed record RefusalMessage(string Cause, string Consequence, string Fix);

/// <summary>Placeholder until the implementation (tests first).</summary>
public sealed record SafetyConfirmation(string Title, string Changes, string Checks, string Backup, bool CanConfirm, RefusalMessage? Refusal)
{
    public static SafetyConfirmation ForLifecycle(LifecyclePlan plan) => new(plan.Title, string.Empty, string.Empty, string.Empty, false, null);

    public static SafetyConfirmation ForInstall(string title, DeploymentPlan? plan, bool registersOnly, IReadOnlyList<string> blockers, bool dryRunOnly) =>
        new(title, plan?.PlanHash ?? string.Empty, registersOnly.ToString(), blockers.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), dryRunOnly, null);

    public static SafetyConfirmation ForRestore(string title, int replaced, int added, int removed, IReadOnlyList<string> problems) =>
        new(title, (replaced + added + removed + problems.Count).ToString(System.Globalization.CultureInfo.InvariantCulture), string.Empty, string.Empty, false, null);
}
