using ObsidianMM.Core.Deployment;

namespace ObsidianMM.Desktop.Composition;

/// <summary>What startup recovery found, shown in the Diagnostics panel.</summary>
internal sealed class StartupStatus
{
    public string DiagnosticsText { get; private set; } = "No interrupted changes found at startup. Use Check files on My Mods to compare installed mods with the game folder.";

    public bool NeedsAttention { get; private set; }

    public void Apply(RecoveryReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        NeedsAttention = report.NeedsAttention;
        if (report.NeedsAttention)
        {
            DiagnosticsText = $"An interrupted change could not be undone automatically ({report.Blocked}). Changes to that game are locked until it is reviewed.";
        }
        else if (report.RolledBack + report.RolledForward > 0)
        {
            DiagnosticsText = $"Recovered after an interruption: {report.RolledBack} change(s) undone, {report.RolledForward} completed. Game folders match their records.";
        }
    }
}
