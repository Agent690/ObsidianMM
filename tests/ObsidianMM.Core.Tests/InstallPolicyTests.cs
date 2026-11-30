using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;

namespace ObsidianMM.Core.Tests;

public class InstallPolicyTests
{
    private static readonly GameProfile Verified = new("g", "Fixture Game", null, [], [], [], @"Content\Paks\~mods", IsVerified: true);
    private static readonly TargetFile File1 = new("A_P.pak", @"Content\Paks\~mods\A_P.pak", new string('a', 64), 1);
    private static readonly InstallSettings SmartAuto = new(InstallMode.SmartAuto, SecurityProfile.Balanced);
    private static readonly AutomationRule PakRule = new(1, 1, [PackageKind.PakMod], InstallPolicy.RulesVersion, true);

    private static ClassificationResult Classification(
        PackageKind kind = PackageKind.PakMod, ClassificationStatus status = ClassificationStatus.Ready, params string[] warnings) =>
        new("g", kind, status, [File1], [], false, [], [], [], warnings, "fp");

    private static InstallContext Context(
        GameProfile? profile = null,
        ClassificationResult? classification = null,
        ScanVerdict scan = ScanVerdict.NoThreatsDetected,
        IReadOnlyList<Conflict>? conflicts = null,
        bool code = false,
        InstallSettings? settings = null,
        AutomationRule? rule = null,
        int excluded = 0,
        IReadOnlyList<TargetFile>? files = null) => new(
            profile ?? Verified,
            classification ?? Classification(),
            files ?? [File1],
            new ScanReport(scan, "test", "", DateTimeOffset.UnixEpoch),
            conflicts ?? [],
            code,
            settings ?? InstallSettings.Default,
            rule,
            excluded);

    [Fact]
    public void Defaults_are_safe_install_and_balanced() =>
        Assert.Equal(new InstallSettings(InstallMode.SafeInstall, SecurityProfile.Balanced), InstallSettings.Default);

    [Fact]
    public void Clean_recognised_install_is_allowed_with_confirmation()
    {
        var d = InstallPolicy.Evaluate(Context());

        Assert.True(d.Allowed);
        Assert.True(d.RequiresConfirmation);
        Assert.False(d.AutoApproved);
        Assert.Empty(d.Blockers);
        Assert.Empty(d.ReviewItems);
    }

    public static TheoryData<string> MandatoryGates => ["unverified", "threat", "unknown", "unsupported", "code", "script", "nofiles", "conflict", "maxsec", "excluded"];

    [Theory]
    [MemberData(nameof(MandatoryGates))]
    public void Mandatory_gates_block_in_every_mode(string gate)
    {
        foreach (var mode in Enum.GetValues<InstallMode>())
        {
            var settings = new InstallSettings(mode, gate == "maxsec" ? SecurityProfile.Maximum : SecurityProfile.Balanced);
            var context = gate switch
            {
                "unverified" => Context(profile: Verified with { IsVerified = false }, settings: settings, rule: PakRule),
                "threat" => Context(scan: ScanVerdict.ThreatDetected, settings: settings, rule: PakRule),
                "unknown" => Context(classification: Classification(status: ClassificationStatus.Unknown), settings: settings, rule: PakRule),
                "unsupported" => Context(classification: Classification(status: ClassificationStatus.Unsupported), settings: settings, rule: PakRule),
                "code" => Context(code: true, settings: settings, rule: PakRule),
                "script" => Context(classification: Classification(kind: PackageKind.ScriptMod), settings: settings, rule: PakRule),
                "nofiles" => Context(files: [], settings: settings, rule: PakRule),
                "conflict" => Context(conflicts: [new Conflict(ConflictKind.UnmanagedFile, File1.TargetRelativePath, "x")], settings: settings, rule: PakRule),
                "maxsec" => Context(scan: ScanVerdict.Unavailable, settings: settings, rule: PakRule),
                "excluded" when mode == InstallMode.AdvancedManual => null,
                "excluded" => Context(excluded: 1, settings: settings, rule: PakRule),
                _ => throw new ArgumentOutOfRangeException(nameof(gate)),
            };
            if (context is null)
            {
                continue;
            }

            var d = InstallPolicy.Evaluate(context);

            Assert.False(d.Allowed, $"{gate} in {mode}");
            Assert.False(d.AutoApproved);
            Assert.False(d.RequiresConfirmation);
            Assert.NotEmpty(d.Blockers);
        }
    }

    [Theory]
    [InlineData(ScanVerdict.Unavailable)]
    [InlineData(ScanVerdict.Failed)]
    [InlineData(ScanVerdict.NotChecked)]
    public void Incomplete_scan_needs_review_in_balanced(ScanVerdict verdict)
    {
        var d = InstallPolicy.Evaluate(Context(scan: verdict));

        Assert.True(d.Allowed);
        Assert.NotEmpty(d.ReviewItems);
    }

    [Fact]
    public void Shared_identical_file_is_a_review_item_not_a_blocker()
    {
        var d = InstallPolicy.Evaluate(Context(conflicts: [new Conflict(ConflictKind.SharedIdentical, File1.TargetRelativePath, "shared")]));

        Assert.True(d.Allowed);
        Assert.Single(d.ReviewItems);
    }

    [Fact]
    public void Smart_auto_approves_only_with_rule_clean_scan_and_nothing_to_review()
    {
        Assert.True(InstallPolicy.Evaluate(Context(settings: SmartAuto, rule: PakRule)).AutoApproved);

        Assert.False(InstallPolicy.Evaluate(Context(settings: SmartAuto)).AutoApproved);
        Assert.False(InstallPolicy.Evaluate(Context(settings: SmartAuto, rule: PakRule with { Enabled = false })).AutoApproved);
        Assert.False(InstallPolicy.Evaluate(Context(settings: SmartAuto, rule: PakRule with { RulesVersion = InstallPolicy.RulesVersion - 1 })).AutoApproved);
        Assert.False(InstallPolicy.Evaluate(Context(settings: SmartAuto, rule: PakRule, scan: ScanVerdict.Unavailable)).AutoApproved);
        Assert.False(InstallPolicy.Evaluate(Context(settings: SmartAuto, rule: PakRule, classification: Classification(warnings: ["check me"]))).AutoApproved);
        Assert.False(InstallPolicy.Evaluate(Context(settings: SmartAuto, rule: PakRule, classification: Classification(kind: PackageKind.IoStoreMod))).AutoApproved);
        Assert.False(InstallPolicy.Evaluate(Context(settings: SmartAuto, rule: PakRule,
            conflicts: [new Conflict(ConflictKind.SharedIdentical, File1.TargetRelativePath, "shared")])).AutoApproved);
        Assert.False(InstallPolicy.Evaluate(Context(rule: PakRule)).AutoApproved); // Safe Install ignores rules
    }

    [Fact]
    public void Smart_auto_fallback_explains_why_it_asks()
    {
        var d = InstallPolicy.Evaluate(Context(settings: SmartAuto));

        Assert.True(d.RequiresConfirmation);
        Assert.StartsWith("Smart Auto needs your confirmation", d.ReviewItems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Rules_cannot_cover_code_packages_even_if_stored()
    {
        var rule = PakRule with { PackageKinds = [PackageKind.ScriptMod, PackageKind.Framework] };

        Assert.False(InstallPolicy.RuleCovers(rule, SmartAuto, PackageKind.ScriptMod));
        Assert.False(InstallPolicy.RuleCovers(rule, SmartAuto, PackageKind.Framework));
    }

    [Fact]
    public void Policy_revision_changes_with_mode_and_security()
    {
        var revisions = Enum.GetValues<InstallMode>()
            .SelectMany(m => Enum.GetValues<SecurityProfile>().Select(s => new InstallSettings(m, s).PolicyRevision))
            .ToList();

        Assert.Equal(revisions.Count, revisions.Distinct(StringComparer.Ordinal).Count());
    }

    // ───────────────────────────── Code: frameworks and framework mods (Phase 15) ─────────────────────────────

    [Theory]
    [InlineData(PackageKind.Framework)]
    [InlineData(PackageKind.ScriptMod)]
    [InlineData(PackageKind.CSharpMod)]
    public void Known_code_is_allowed_after_the_folder_check_but_always_needs_consent(PackageKind kind)
    {
        foreach (var mode in Enum.GetValues<InstallMode>())
        {
            var rule = PakRule with { PackageKinds = [PackageKind.PakMod, kind] };
            var context = Context(classification: Classification(kind), code: true, settings: new InstallSettings(mode, SecurityProfile.Balanced), rule: rule);
            var d = InstallPolicy.Evaluate(context with { CodeAllowed = true });

            Assert.True(d.Allowed, $"{kind} in {mode}: " + string.Join(" ", d.Blockers));
            Assert.True(d.RequiresConfirmation);
            Assert.False(d.AutoApproved);
            Assert.True(d.RequiresCodeConsent);
        }
    }

    [Fact]
    public void Code_without_the_folder_check_is_blocked()
    {
        var d = InstallPolicy.Evaluate(Context(classification: Classification(PackageKind.Framework), code: true));

        Assert.False(d.Allowed);
        Assert.Contains(d.Blockers, b => b.Contains("framework folder check", StringComparison.Ordinal));
    }

    [Fact]
    public void Maximum_security_blocks_code()
    {
        var max = new InstallSettings(InstallMode.SafeInstall, SecurityProfile.Maximum);
        var d = InstallPolicy.Evaluate(Context(classification: Classification(PackageKind.ScriptMod), code: true, settings: max) with { CodeAllowed = true });

        Assert.False(d.Allowed);
        Assert.Contains(d.Blockers, b => b.Contains("Maximum security", StringComparison.Ordinal));
    }

    [Fact]
    public void A_missing_framework_blocks_its_mods()
    {
        var context = Context(classification: Classification(PackageKind.ScriptMod), code: true);
        var d = InstallPolicy.Evaluate(context with { CodeAllowed = true, MissingRequirements = ["UE4SS"] });

        Assert.False(d.Allowed);
        Assert.Contains("UE4SS must be installed and enabled first.", d.Blockers);
    }

    [Fact]
    public void Code_in_an_unknown_layout_stays_blocked_even_after_the_folder_check()
    {
        var d = InstallPolicy.Evaluate(Context(code: true) with { CodeAllowed = true });

        Assert.False(d.Allowed);
        Assert.Contains(d.Blockers, b => b.Contains("known framework", StringComparison.Ordinal));
    }

    [Fact]
    public void Plain_mods_need_no_code_consent() =>
        Assert.False(InstallPolicy.Evaluate(Context()).RequiresCodeConsent);

    [Fact]
    public void Code_kinds_can_never_be_automated()
    {
        Assert.DoesNotContain(InstallPolicy.AutomatablePackageKinds, InstallPolicy.IsCodeKind);
        Assert.True(InstallPolicy.IsCodeKind(PackageKind.CSharpMod));
    }
}
