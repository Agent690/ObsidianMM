using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Core.Installation;

/// <summary>How much the user wants to confirm (SMART_MOD_ENGINE.md). Mandatory protections are identical in every mode.</summary>
public enum InstallMode
{
    /// <summary>Default. Every install shows the exact plan and needs a click.</summary>
    SafeInstall,

    /// <summary>Opt-in. Recognised, clean, conflict-free PAK/IoStore mods install without a confirmation click, under a scoped, revocable rule.</summary>
    SmartAuto,

    /// <summary>Like Safe Install, plus the user may leave individual files out.</summary>
    AdvancedManual,
}

/// <summary>Security profile (THREAT_MODEL.md). Maximum also requires a completed clean scan for every install.</summary>
public enum SecurityProfile
{
    Balanced,
    Maximum,
}

public sealed record InstallSettings(InstallMode Mode, SecurityProfile Security)
{
    public static InstallSettings Default { get; } = new(InstallMode.SafeInstall, SecurityProfile.Balanced);

    /// <summary>Changes whenever the policy that produced an approval could differ; approvals bound to an old revision are void.</summary>
    public string PolicyRevision => $"{InstallPolicy.RulesVersion}:{Mode}:{Security}";
}

/// <summary>A Smart Auto rule: which installation and package kinds may install without a confirmation click.</summary>
/// <param name="RulesVersion">The <see cref="InstallPolicy.RulesVersion"/> the user agreed to; a newer rule set voids the rule.</param>
public sealed record AutomationRule(long Id, long InstallationId, IReadOnlyList<PackageKind> PackageKinds, int RulesVersion, bool Enabled);

/// <summary>Everything the policy looks at for one install.</summary>
public sealed record InstallContext(
    GameProfile Profile,
    ClassificationResult Classification,
    IReadOnlyList<TargetFile> SelectedFiles,
    ScanReport Scan,
    IReadOnlyList<Conflict> Conflicts,
    bool ContainsGameLoadedCode,
    InstallSettings Settings,
    AutomationRule? Rule,
    int ExcludedByUser)
{
    /// <summary>The installation passed the framework folder check on this game build, so code may be deployed next to the game.</summary>
    public bool CodeAllowed { get; init; }

    /// <summary>Requirements (frameworks) that are not installed and enabled in this game.</summary>
    public IReadOnlyList<string> MissingRequirements { get; init; } = [];
}

public sealed record InstallDecision(
    bool Allowed,
    bool RequiresConfirmation,
    bool AutoApproved,
    IReadOnlyList<string> Blockers,
    IReadOnlyList<string> ReviewItems)
{
    /// <summary>The package adds code the game runs. Installing needs a separate, explicit consent besides the approval.</summary>
    public bool RequiresCodeConsent { get; init; }
}

/// <summary>
/// The approval the user gives for one exact install. Execution re-checks every field immediately before changing anything,
/// so an approval can never be replayed against a different plan, archive, game build or policy.
/// </summary>
public sealed record InstallApproval(string PlanHash, string ArchiveSha256, string? GameBuildId, string PolicyRevision)
{
    /// <summary>The user ticked "I understand this adds code the game runs". Required when the decision asks for it.</summary>
    public bool CodeConsent { get; init; }
}

/// <summary>
/// Pure decision rules. Blockers are mandatory in every mode and cannot be switched off; review items need an explicit
/// confirmation unless a valid Smart Auto rule covers a clean, unambiguous install with nothing to review.
/// </summary>
public static class InstallPolicy
{
    /// <summary>Bump when the rules below change, which voids existing approvals and Smart Auto rules.</summary>
    public const int RulesVersion = 2;

    public static readonly IReadOnlyList<PackageKind> AutomatablePackageKinds = [PackageKind.PakMod, PackageKind.IoStoreMod];

    public static InstallDecision Evaluate(InstallContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var blockers = new List<string>();
        var review = new List<string>();
        var c = context.Classification;

        // ── Mandatory gates (every mode) ──
        if (!context.Profile.IsVerified)
        {
            blockers.Add($"{context.Profile.DisplayName} has not been verified on this PC and game build yet (run the verification check on My Mods), so ObsidianMM will not change its game folder. You can still preview exactly what would happen.");
        }

        if (context.Scan.Verdict == ScanVerdict.ThreatDetected)
        {
            blockers.Add("The malware scan reported a threat.");
        }

        if (c.Status is ClassificationStatus.Unknown or ClassificationStatus.Unsupported)
        {
            blockers.Add("This package is not recognised or not supported, so it cannot be installed.");
        }

        var isCode = context.ContainsGameLoadedCode || IsCodeKind(c.Kind);
        if (isCode && !(c.Status == ClassificationStatus.Ready && IsCodeKind(c.Kind)))
        {
            blockers.Add("Code the game runs (DLL, ASI, Lua) can only be installed as a known framework or framework mod.");
        }

        if (isCode && context.Settings.Security == SecurityProfile.Maximum)
        {
            blockers.Add("Maximum security does not allow mods that contain code. Choose Balanced security to install frameworks and code mods.");
        }

        if (isCode && !context.CodeAllowed)
        {
            blockers.Add("Frameworks and code mods need the framework folder check on this game build. Run the verification check on My Mods (again).");
        }

        foreach (var missing in context.MissingRequirements)
        {
            blockers.Add($"{missing} must be installed and enabled first.");
        }

        if (context.SelectedFiles.Count == 0)
        {
            blockers.Add("No files are selected to install.");
        }

        foreach (var conflict in context.Conflicts.Where(x => x.Blocks))
        {
            blockers.Add($"{conflict.TargetRelativePath}: {conflict.Detail}");
        }

        if (context.Settings.Security == SecurityProfile.Maximum && context.Scan.Verdict != ScanVerdict.NoThreatsDetected)
        {
            blockers.Add("Maximum security requires a completed malware scan with no threats detected.");
        }

        if (context.ExcludedByUser > 0 && context.Settings.Mode != InstallMode.AdvancedManual)
        {
            blockers.Add("Leaving files out is only available in Advanced Manual mode.");
        }

        // ── Things the user must look at ──
        switch (context.Scan.Verdict)
        {
            case ScanVerdict.Unavailable:
                review.Add("Not scanned: Microsoft Defender is not available on this PC.");
                break;
            case ScanVerdict.Failed:
                review.Add("The malware scan did not complete.");
                break;
            case ScanVerdict.NotChecked:
                review.Add("Not scanned.");
                break;
        }

        review.AddRange(c.Warnings);
        review.AddRange(context.Conflicts.Where(x => !x.Blocks).Select(x => $"{x.TargetRelativePath}: {x.Detail}"));
        if (context.ExcludedByUser > 0)
        {
            review.Add($"{context.ExcludedByUser} file(s) left out by you. The mod may not work as intended.");
        }

        if (c.Status == ClassificationStatus.NeedsChoice)
        {
            review.Add("You chose which options to install.");
        }

        var allowed = blockers.Count == 0;
        var autoApproved = allowed
            && context.Settings.Mode == InstallMode.SmartAuto
            && review.Count == 0
            && context.Scan.Verdict == ScanVerdict.NoThreatsDetected
            && c.Status == ClassificationStatus.Ready
            && RuleCovers(context.Rule, context.Settings, c.Kind);

        if (allowed && context.Settings.Mode == InstallMode.SmartAuto && !autoApproved)
        {
            review.Insert(0, "Smart Auto needs your confirmation for this one (see the items below or the rule settings).");
        }

        return new InstallDecision(allowed, allowed && !autoApproved, autoApproved, blockers, review) { RequiresCodeConsent = isCode };
    }

    /// <summary>Kinds that put code into the game: frameworks and the mods that run inside them. Never automated.</summary>
    public static bool IsCodeKind(PackageKind kind) => kind is PackageKind.Framework or PackageKind.ScriptMod or PackageKind.CSharpMod;

    public static bool RuleCovers(AutomationRule? rule, InstallSettings settings, PackageKind kind) =>
        rule is { Enabled: true }
        && settings.Mode == InstallMode.SmartAuto
        && rule.RulesVersion == RulesVersion
        && rule.PackageKinds.Contains(kind)
        && AutomatablePackageKinds.Contains(kind);
}
