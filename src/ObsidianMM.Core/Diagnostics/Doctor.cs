namespace ObsidianMM.Core.Diagnostics;

public enum FindingSeverity
{
    /// <summary>A known critical issue: the game should not be launched until it is fixed. Pre-launch checks stop here.</summary>
    Blocker,

    /// <summary>Something is probably wrong and should be looked at.</summary>
    Warning,

    /// <summary>Worth knowing; nothing is wrong.</summary>
    Info,
}

/// <summary>Where the user can act on a finding. The UI maps each to a page or command.</summary>
public enum FindingAction
{
    None,
    CheckFiles,
    RunVerification,
    OpenMyMods,
    OpenProfiles,
    OpenDownloads,
    OpenBackups,
    OpenFrameworks,
}

/// <summary>
/// One Mod Doctor finding (Phase 17): what was found, why it matters, the evidence it is based on, and what to do. There
/// is deliberately no health score: findings are facts with evidence, not a grade.
/// </summary>
public sealed record DoctorFinding(
    string Id,
    FindingSeverity Severity,
    string Title,
    string Explanation,
    IReadOnlyList<string> Evidence,
    FindingAction Action,
    string? ActionText);

public sealed record DoctorReport(DateTimeOffset CheckedUtc, IReadOnlyList<DoctorFinding> Findings)
{
    public IReadOnlyList<DoctorFinding> Blockers => Findings.Where(f => f.Severity == FindingSeverity.Blocker).ToList();

    public bool HasBlockers => Findings.Any(f => f.Severity == FindingSeverity.Blocker);
}

/// <summary>The result of the checks run right before launching the game.</summary>
public sealed record PreLaunchResult(bool CanLaunch, IReadOnlyList<string> Blockers, IReadOnlyList<string> Warnings);

public static class PreLaunch
{
    /// <summary>
    /// Launch is blocked by unresolved recovery and other known critical issues (Blocker findings) and by the game already
    /// running. Warnings are shown but do not block. A game started outside ObsidianMM cannot be stopped by these checks.
    /// </summary>
    public static PreLaunchResult Evaluate(DoctorReport report, bool gameRunning)
    {
        ArgumentNullException.ThrowIfNull(report);
        var blockers = report.Blockers.Select(f => f.Title).ToList();
        if (gameRunning)
        {
            blockers.Insert(0, "The game is already running.");
        }

        var warnings = report.Findings.Where(f => f.Severity == FindingSeverity.Warning).Select(f => f.Title).ToList();
        return new PreLaunchResult(blockers.Count == 0, blockers, warnings);
    }
}
