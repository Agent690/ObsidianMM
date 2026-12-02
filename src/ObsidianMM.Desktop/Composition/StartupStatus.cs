using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;

namespace ObsidianMM.Desktop.Composition;

/// <summary>What startup recovery found, shown in the Diagnostics panel.</summary>
internal sealed class StartupStatus
{
    public string DiagnosticsText { get; private set; } = "No interrupted changes found at startup. Use Check files on My Mods to compare installed mods with the game folder.";

    public bool NeedsAttention { get; private set; }

    private bool _recovered;

    public void Apply(RecoveryReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        NeedsAttention = report.NeedsAttention;
        if (report.NeedsAttention)
        {
            DiagnosticsText = $"Recovery remains pending for {report.Blocked} change(s). Close the game and retry recovery in Diagnostics. {string.Join(" ", report.Problems)}";
        }
        else if (report.RolledBack + report.RolledForward > 0)
        {
            DiagnosticsText = $"Recovered after an interruption: {report.RolledBack} change(s) undone, {report.RolledForward} completed. Game folders match their records.";
        }

        _recovered = report.NeedsAttention || report.RolledBack + report.RolledForward > 0;
    }

    /// <summary>Save restores interrupted by a crash and finished (or not) at startup (S02, BUG-001).</summary>
    public void Apply(IReadOnlyList<SaveRestoreResult> saveRestores)
    {
        ArgumentNullException.ThrowIfNull(saveRestores);
        if (saveRestores.Count == 0)
        {
            return;
        }

        NeedsAttention |= saveRestores.Any(r => !r.Succeeded);
        var text = string.Join(" ", saveRestores.Select(r => r.Message));
        DiagnosticsText = _recovered ? DiagnosticsText + " " + text : text;
        _recovered = true;
    }
}
