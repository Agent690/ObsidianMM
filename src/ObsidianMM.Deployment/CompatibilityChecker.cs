using System.Globalization;
using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Core.Text;
using ObsidianMM.Core.Updates;

namespace ObsidianMM.Deployment;

/// <summary>Read-only compatibility check of one game's mods and this PC. Changes nothing.</summary>
public interface ICompatibilityChecker
{
    /// <summary>Checks every installed mod. <paramref name="includeFiles"/> also hashes each enabled mod's files (slower).</summary>
    CompatibilityReport Check(LifecycleGame game, KnownInstallation installation, VerificationStatus? verification, bool includeFiles);

    /// <summary>For an archive about to be installed: which framework versions are confirmed on this build. Null if it is not a framework.</summary>
    CompatibilityCheck? ForNewFiles(LifecycleGame game, IReadOnlyCollection<string> targets, VerificationStatus? verification);
}

/// <summary>
/// The compatibility check: each installed mod against the game build (your "It works in game" and "Doesn't work in game"
/// notes), what it needs (its framework and declared requirements), its files, and the framework versions confirmed on this
/// build; and this PC. It only reports evidence ObsidianMM has: nothing here claims a mod works without a confirmation, and
/// nothing is enabled, disabled or blocked by it. Missing requirements are already refused by the lifecycle planner and
/// block launch through Mod Doctor; this check shows them per mod.
/// </summary>
public sealed class CompatibilityChecker(
    IModRepository mods,
    IModLifecycle lifecycle,
    ISystemFacts system,
    ICompatibilityStore? compatibility = null,
    IModRelationStore? relations = null,
    TimeProvider? time = null) : ICompatibilityChecker
{
    private const int MaxPathsShown = 3;
    private const string ConfirmFix = "After you check it in game, choose \"It works in game\".";
    private const string VerifyFix = "Run the verification check on My Mods.";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public CompatibilityReport Check(LifecycleGame game, KnownInstallation installation, VerificationStatus? verification, bool includeFiles)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(installation);
        var installed = mods.ListInstalled(game.InstallationId).Where(m => m.Name != GameVerificationService.ProbeModName).ToList();
        var files = mods.GetInstalledFiles(game.InstallationId);
        var roles = installed.ToDictionary(m => m.ModVersionId, m => DeployRoots.Role(game.Profile, files.GetValueOrDefault(m.ModVersionId, []).Select(f => f.TargetRelativePath)));
        var build = verification?.CurrentFingerprint;
        var (records, confirmed) = Evidence(game.InstallationId, build);
        var declared = relations?.List(game.InstallationId) ?? [];
        var broken = includeFiles
            ? lifecycle.CheckIntegrity(game).Where(c => c.Health != FileHealth.Ok).GroupBy(c => c.ModVersionId).ToDictionary(g => g.Key, g => g.ToList())
            : null;
        var frameworkOf = new Dictionary<long, string?>();
        var enabled = installed.Where(m => m.Enabled).Select(m => m.ModVersionId).ToHashSet();

        var list = new List<ModCompatibility>();
        foreach (var mod in installed)
        {
            var checks = new List<CompatibilityCheck> { BuildCheck(mod, build, records) };
            checks.AddRange(RequirementChecks(game, mod, installed, roles, declared));
            if (broken is not null && mod.Enabled)
            {
                checks.Add(FilesCheck(broken.GetValueOrDefault(mod.ModVersionId), files.GetValueOrDefault(mod.ModVersionId, []).Count));
            }

            if (roles[mod.ModVersionId].Provides is { } framework)
            {
                checks.Add(VersionCheck(game, framework, mod.ModVersionId, build, confirmed, enabled, frameworkOf));
            }

            list.Add(new ModCompatibility(mod.ModVersionId, mod.Name, checks));
        }

        var enabledCode = installed.Any(m => m.Enabled && roles[m.ModVersionId].IsCode);
        return new CompatibilityReport(_time.GetUtcNow(), SystemChecks(installation, verification, enabledCode), list);
    }

    public CompatibilityCheck? ForNewFiles(LifecycleGame game, IReadOnlyCollection<string> targets, VerificationStatus? verification)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(targets);
        if (DeployRoots.Role(game.Profile, targets).Provides is not { } framework)
        {
            return null;
        }

        var build = verification?.CurrentFingerprint;
        var (_, confirmed) = Evidence(game.InstallationId, build);
        HashSet<long> enabled = confirmed.Count > 0
            ? mods.ListInstalled(game.InstallationId).Where(m => m.Enabled).Select(m => m.ModVersionId).ToHashSet()
            : [];
        return VersionCheck(game, framework, null, build, confirmed, enabled, []);
    }

    /// <summary>
    /// The latest note per version, and the versions whose latest note confirms them on <paramref name="build"/>. A version
    /// whose latest note is newer than its last note on this build, invalidated, or not the owner's is not confirmed:
    /// there is no fallback to an older note. Reads only.
    /// </summary>
    private (Dictionary<long, CompatibilityRecord> Latest, IReadOnlyList<ConfirmedVersion> Confirmed) Evidence(long installationId, string? build)
    {
        if (compatibility is null)
        {
            return (new Dictionary<long, CompatibilityRecord>(), []);
        }

        var latest = compatibility.ListLatest(installationId).ToDictionary(r => r.ModVersionId);
        if (!CompatibilityEvidence.IsKnownBuild(build))
        {
            return (latest, []);
        }

        // ListForBuild supplies names; the latest note decides. When the latest note is a valid owner "works" on this
        // build it is also the newest note on this build, so both describe the same row.
        var confirmed = compatibility.ListForBuild(installationId, build)
            .Where(c => c.State == CompatibilityState.Tested
                && CompatibilityEvidence.Classify(latest.GetValueOrDefault(c.ModVersionId), build) == CompatibilityStanding.Confirmed)
            .ToList();
        return (latest, confirmed);
    }

    private static CompatibilityCheck BuildCheck(InstalledMod mod, string? build, Dictionary<long, CompatibilityRecord> records) =>
        CompatibilityEvidence.Classify(records.GetValueOrDefault(mod.ModVersionId), build) switch
        {
            CompatibilityStanding.BuildNotKnown => new("build-not-known", CompatibilityArea.GameBuild, CompatibilityLevel.Unknown,
                "The game build isn't known until the verification check runs.", VerifyFix),
            CompatibilityStanding.Earlier => new("build-earlier", CompatibilityArea.GameBuild, CompatibilityLevel.Warning,
                "Confirmed only on an earlier game build. The game has been updated since.", "Check it in game, then choose \"It works in game\" again."),
            CompatibilityStanding.Confirmed when !mod.Enabled => new("build-disabled-history", CompatibilityArea.GameBuild, CompatibilityLevel.Unknown,
                "You confirmed it works on this game build, but this version is disabled now."),
            CompatibilityStanding.Confirmed => new("build-confirmed", CompatibilityArea.GameBuild, CompatibilityLevel.Ok, "You confirmed it works on this game build."),
            CompatibilityStanding.Broken => new("build-broken", CompatibilityArea.GameBuild, CompatibilityLevel.Warning,
                "You marked it as not working on this game build.", "Disable it, or look for a version made for this game build."),
            CompatibilityStanding.Review => new("build-review", CompatibilityArea.GameBuild, CompatibilityLevel.Unknown, "Needs review on this game build.", ConfirmFix),
            _ => new("build-unknown", CompatibilityArea.GameBuild, CompatibilityLevel.Unknown, "Not confirmed on this game build yet.", ConfirmFix),
        };

    private static List<CompatibilityCheck> RequirementChecks(
        LifecycleGame game, InstalledMod mod, List<InstalledMod> installed, Dictionary<long, FrameworkRole> roles, IReadOnlyList<ModRelation> declared)
    {
        var checks = new List<CompatibilityCheck>();
        if (roles[mod.ModVersionId].Requires is { } framework)
        {
            var providers = installed.Where(m => roles[m.ModVersionId].Provides?.Id == framework.Id).ToList();
            var manual = File.Exists(Path.Combine(game.GameRoot, framework.ProxyTarget.Replace('\\', Path.DirectorySeparatorChar)));
            checks.Add(Need("needs-" + framework.Id, mod, framework.DisplayName, providers, manual,
                $"Install {framework.DisplayName} from the Frameworks page first."));
        }

        foreach (var relation in declared.Where(r => r.Kind == ModRelationKind.Requires && r.ModId == mod.ModId))
        {
            var providers = installed.Where(m => m.ModId == relation.OtherModId).ToList();
            var label = providers.FirstOrDefault()?.Name ?? "a mod that is not installed";
            checks.Add(Need("needs-mod-" + relation.OtherModId.ToString(CultureInfo.InvariantCulture), mod, label, providers, false, $"Install {label} first."));
        }

        if (mod.Enabled)
        {
            foreach (var relation in declared.Where(r => r.Kind == ModRelationKind.Incompatible && (r.ModId == mod.ModId || r.OtherModId == mod.ModId)))
            {
                var otherId = relation.ModId == mod.ModId ? relation.OtherModId : relation.ModId;
                if (installed.FirstOrDefault(m => m.ModId == otherId && m.Enabled) is { } other)
                {
                    checks.Add(new("conflict-" + otherId.ToString(CultureInfo.InvariantCulture), CompatibilityArea.Requirements, CompatibilityLevel.Blocked,
                        $"You marked it as not to be used with {other.Name}, which is enabled.", "Disable one of them on My Mods."));
                }
            }
        }

        if (checks.Count == 0)
        {
            checks.Add(new("needs-nothing", CompatibilityArea.Requirements, CompatibilityLevel.Ok, "Needs no framework or other mod."));
        }

        return checks;
    }

    private static CompatibilityCheck Need(string id, InstalledMod mod, string label, List<InstalledMod> providers, bool foundOutside, string installFix)
    {
        if (providers.Any(p => p.Enabled))
        {
            return new(id, CompatibilityArea.Requirements, CompatibilityLevel.Ok, $"Needs {label}: installed and enabled.");
        }

        if (providers.Count == 0 && foundOutside)
        {
            return new(id, CompatibilityArea.Requirements, CompatibilityLevel.Warning,
                $"Needs {label}. One seems to be installed outside ObsidianMM, so it can't be checked.", installFix);
        }

        // Enabling a mod whose requirement is not enabled is refused by the planner; an enabled one blocks launch (Mod Doctor).
        var level = mod.Enabled ? CompatibilityLevel.Blocked : CompatibilityLevel.Warning;
        return providers.Count > 0
            ? new(id, CompatibilityArea.Requirements, level, $"Needs {label}, which is not enabled.", $"Enable {label} on My Mods first.")
            : new(id, CompatibilityArea.Requirements, level, $"Needs {label}, which is not installed.", installFix);
    }

    private static CompatibilityCheck FilesCheck(List<FileCheck>? broken, int fileCount)
    {
        if (broken is { Count: > 0 })
        {
            var paths = string.Join(", ", broken.Take(MaxPathsShown).Select(c => c.File.TargetRelativePath)) + (broken.Count > MaxPathsShown ? ", …" : string.Empty);
            var text = broken.Count == 1
                ? $"1 file is missing or changed: {paths}."
                : string.Create(CultureInfo.CurrentCulture, $"{broken.Count} files are missing or changed: {paths}.");
            return new("files", CompatibilityArea.Files, CompatibilityLevel.Blocked, text, "Use Repair on this mod.");
        }

        return new("files", CompatibilityArea.Files, CompatibilityLevel.Ok, fileCount == 1
            ? "Its 1 file is in place and unchanged."
            : string.Create(CultureInfo.CurrentCulture, $"All {fileCount} files are in place and unchanged."));
    }

    private CompatibilityCheck VersionCheck(
        LifecycleGame game, FrameworkProfile framework, long? thisVersion, string? build, IReadOnlyList<ConfirmedVersion> confirmed,
        IReadOnlySet<long> enabled, Dictionary<long, string?> frameworkOf)
    {
        if (!CompatibilityEvidence.IsKnownBuild(build))
        {
            return new("version-not-known", CompatibilityArea.Versions, CompatibilityLevel.Unknown,
                $"{framework.DisplayName} versions can't be compared until the verification check runs.", VerifyFix);
        }

        var good = confirmed.Where(c => c.State == CompatibilityState.Tested && FrameworkOf(game, c.ModVersionId, frameworkOf) == framework.Id).ToList();
        if (thisVersion is { } id && good.Any(c => c.ModVersionId == id))
        {
            return enabled.Contains(id)
                ? new("version-confirmed", CompatibilityArea.Versions, CompatibilityLevel.Ok, $"This {framework.DisplayName} version is confirmed on this game build.")
                : new("version-disabled-history", CompatibilityArea.Versions, CompatibilityLevel.Unknown, $"This {framework.DisplayName} version was confirmed on this game build and is disabled now.");
        }

        // A confirmation belongs to the version that was checked. Only an enabled one is described as in use; a disabled
        // one is history, said as such, and never presented as the version in use now.
        var others = good.Where(c => c.ModVersionId != thisVersion).ToList();
        var enabledNames = Names(others.Where(c => enabled.Contains(c.ModVersionId)));
        var disabledNames = Names(others.Where(c => !enabled.Contains(c.ModVersionId)));
        if (enabledNames.Count > 0)
        {
            var verb = enabledNames.Count == 1 ? "is the" : "are the";
            var noun = enabledNames.Count == 1 ? "version" : "versions";
            var text = $"{Join(enabledNames)} {verb} {framework.DisplayName} {noun} confirmed on this game build. This one isn't confirmed yet.";
            if (disabledNames.Count > 0)
            {
                text += $" {Join(disabledNames)} {(disabledNames.Count == 1 ? "was" : "were")} also confirmed on this game build and {(disabledNames.Count == 1 ? "is" : "are")} disabled now.";
            }

            return new("version-other", CompatibilityArea.Versions, CompatibilityLevel.Warning, text, "Check it in game, or go back to a confirmed version.");
        }

        if (disabledNames.Count > 0)
        {
            var was = disabledNames.Count == 1 ? "was" : "were";
            var isNow = disabledNames.Count == 1 ? "is" : "are";
            return new("version-history", CompatibilityArea.Versions, CompatibilityLevel.Warning,
                $"{Join(disabledNames)} {was} confirmed on this game build and {isNow} disabled now. This one isn't confirmed yet.",
                "Check it in game and choose \"It works in game\", or switch back to the disabled version on My Mods.");
        }

        return new("version-none", CompatibilityArea.Versions, CompatibilityLevel.Unknown,
            $"No {framework.DisplayName} version is confirmed on this game build yet.", ConfirmFix);
    }

    private static List<string> Names(IEnumerable<ConfirmedVersion> versions) => versions.Select(c => c.DisplayName).Distinct(StringComparer.Ordinal).ToList();

    private static string Join(List<string> names) => string.Join(" and ", names);

    // Which framework a version provides, from its recorded files (a disabled version keeps them).
    private string? FrameworkOf(LifecycleGame game, long modVersionId, Dictionary<long, string?> cache)
    {
        if (!cache.TryGetValue(modVersionId, out var id))
        {
            id = DeployRoots.Role(game.Profile, mods.GetFiles(modVersionId).Select(f => f.TargetRelativePath)).Provides?.Id;
            cache[modVersionId] = id;
        }

        return id;
    }

    private List<CompatibilityCheck> SystemChecks(KnownInstallation installation, VerificationStatus? verification, bool enabledCode)
    {
        var facts = system.Read(installation.RootPath);
        var checks = new List<CompatibilityCheck>
        {
            facts.Is64BitWindows && facts.WindowsVersion.Major >= 10
                ? new("system-windows", CompatibilityArea.System, CompatibilityLevel.Ok, string.Create(CultureInfo.InvariantCulture, $"64-bit Windows {facts.WindowsVersion}."))
                : new("system-windows", CompatibilityArea.System, CompatibilityLevel.Blocked,
                    string.Create(CultureInfo.InvariantCulture, $"ObsidianMM and this game need 64-bit Windows 10 or 11. This PC has Windows {facts.WindowsVersion}.")),
            verification?.AllowsChanges == true
                ? new("system-verified", CompatibilityArea.System, CompatibilityLevel.Ok, "This game build passed the verification check on this PC.")
                : new("system-verified", CompatibilityArea.System, CompatibilityLevel.Warning, "This game build isn't verified on this PC.", VerifyFix),
        };

        if (enabledCode)
        {
            checks.Add(verification?.AllowsFrameworks == true
                ? new("system-frameworks", CompatibilityArea.System, CompatibilityLevel.Ok, "The framework folder check covers this game build.")
                : new("system-frameworks", CompatibilityArea.System, CompatibilityLevel.Warning,
                    "Code mods are enabled, but the framework folder check doesn't cover this game build.", "Run the verification check on My Mods again."));
        }

        if (facts.GameDriveFreeBytes is { } free)
        {
            checks.Add(free < ModDoctor.LowSpaceBytes
                ? new("system-space", CompatibilityArea.System, CompatibilityLevel.Warning, $"Only {ByteSize.Format(free)} free on the game drive.",
                    "Free some space before installing mods or backing up saves.")
                : new("system-space", CompatibilityArea.System, CompatibilityLevel.Ok, $"{ByteSize.Format(free)} free on the game drive."));
        }

        return checks;
    }
}
