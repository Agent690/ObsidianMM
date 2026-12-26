using System.IO.Compression;
using System.Text;
using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Compatibility;

/// <summary>
/// The compatibility check on a temporary fixture copy of the Wukong layout: each mod against the game build, what it
/// needs, its files and the framework versions confirmed on this build, and this PC. Read only, from recorded evidence.
/// </summary>
public sealed class CompatibilityCheckerTests : DeploymentFixture
{
    private const string Build = "fp-1";
    private static readonly GameProfile VerifiedProfile = GameProfiles.BlackMythWukong with { IsVerified = true };

    private readonly SqliteModRepository _mods;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly SqliteProfileStore _profiles;
    private readonly SqliteUpdateStore _evidence;
    private readonly InstallService _installer;
    private SystemFacts _facts = new(true, new Version(10, 0, 22631), 100L * 1024 * 1024 * 1024);

    public CompatibilityCheckerTests()
    {
        _mods = new SqliteModRepository(Database);
        _history = new SqliteLifecycleHistory(Database);
        _library = new FileContentLibrary(Paths);
        _stager = new ArchiveStager(Paths, new NoOpScanner("fixture"));
        _profiles = new SqliteProfileStore(Database);
        _evidence = new SqliteUpdateStore(Database);
        _installer = new InstallService(_library, _stager, new UnrealPackageClassifier(), Coordinator(), new ConflictScanner(Store), _mods,
            new SqliteInstallSettingsStore(Database), Paths, _history);
        _mods.CleanupOrphans();
    }

    private LifecycleGame Game() => new(Installation.Id, GameRoot, VerifiedProfile) { FrameworksAllowed = true };

    private KnownInstallation Known => new(Installation.Id, VerifiedProfile.AdapterId, GameRoot, DetectionSource.Manual, "b1");

    private ModLifecycleService Lifecycle() => new(_library, _stager, Coordinator(), _mods, _history, Paths, null, _profiles, _profiles);

    private CompatibilityChecker Checker() => new(_mods, Lifecycle(), new Facts(() => _facts), _evidence, _profiles);

    private VerificationStatus Verified(bool frameworks = true) =>
        new(VerificationState.Verified, VerifiedProfile,
            new GameVerificationRecord(1, Installation.Id, VerifiedProfile.AdapterId, Build, "b1", DateTimeOffset.UtcNow, @"C:\backup", null) { FrameworksChecked = frameworks },
            "Checked on this PC.")
        { CurrentFingerprint = Build };

    private CompatibilityReport Check(bool includeFiles = false, VerificationStatus? verification = null) =>
        Checker().Check(Game(), Known, verification ?? Verified(), includeFiles);

    private string Zip(string name, params (string Path, string Content)[] entries)
    {
        var path = Path.Combine(Root, "downloads", Guid.NewGuid().ToString("N")[..8], name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryPath, content) in entries)
        {
            using var stream = zip.CreateEntry(entryPath).Open();
            stream.Write(Encoding.UTF8.GetBytes(content));
        }

        return path;
    }

    private string Ue4ss(string version) => Zip($"UE4SS-{version}.zip",
        ("dwmapi.dll", "proxy " + version),
        (@"ue4ss/UE4SS.dll", "ue4ss " + version),
        (@"ue4ss/UE4SS-settings.ini", "[General]"),
        (@"ue4ss/Mods/mods.txt", "BPModLoaderMod : 1"));

    private string LuaMod() => Zip("CoolLua.zip", (@"CoolLua/Scripts/main.lua", "print('cool')"), (@"CoolLua/enabled.txt", ""));

    private string Pak(string name) => Zip(name + ".zip", (name + "_P.pak", name));

    private async Task<InstallPreview> Preview(string zip)
    {
        var session = await _installer.PrepareAsync(zip, new InstallTargetGame(Installation.Id, GameRoot, "b1", VerifiedProfile) { FrameworksAllowed = true }, CancellationToken.None);
        return _installer.Preview(session, [], []);
    }

    private async Task<long> Install(string zip)
    {
        var preview = await Preview(zip);
        Assert.False(preview.IsDryRunOnly, string.Join(" ", preview.Decision.Blockers));
        _installer.Install(preview, preview.Approval! with { CodeConsent = true });
        return preview.Registration!.ModVersionId;
    }

    private async Task Run(LifecycleAction action, long id)
    {
        var plan = await Lifecycle().PlanAsync(Game(), action, [id], CancellationToken.None);
        Assert.True(plan.CanApply, string.Join(" ", plan.Blockers.Concat(plan.Changes.Select(c => c.Refusal ?? c.Skip ?? string.Empty))));
        await Lifecycle().ApplyAsync(plan, CancellationToken.None);
    }

    private static CompatibilityCheck Area(ModCompatibility? mod, CompatibilityArea area) =>
        Assert.Single(Assert.IsType<ModCompatibility>(mod).Checks, c => c.Area == area);

    // ───────────────────────────── Mod against the game build ─────────────────────────────

    [Fact]
    public async Task A_mod_confirmed_on_this_build_is_ok_and_one_never_checked_is_not_confirmed()
    {
        var a = await Install(Pak("A"));
        var b = await Install(Pak("B"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, "owner");

        var report = Check();

        var confirmed = Area(report.For(a), CompatibilityArea.GameBuild);
        Assert.Equal(CompatibilityLevel.Ok, confirmed.Level);
        Assert.Equal("You confirmed it works on this game build.", confirmed.Text);
        var unknown = Area(report.For(b), CompatibilityArea.GameBuild);
        Assert.Equal(CompatibilityLevel.Unknown, unknown.Level);
        Assert.Equal("Not confirmed on this game build yet.", unknown.Text);
        Assert.Equal("After you check it in game, choose \"It works in game\".", unknown.Fix);
    }

    [Fact]
    public async Task A_game_update_turns_a_confirmation_into_a_warning()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, "fp-0", CompatibilityState.Tested, "owner");

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);

        Assert.Equal(CompatibilityLevel.Warning, check.Level);
        Assert.Equal("Confirmed only on an earlier game build. The game has been updated since.", check.Text);
    }

    [Fact]
    public async Task A_mod_marked_as_not_working_is_a_warning_and_a_doctor_finding()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Incompatible, "owner");

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, _evidence, null, null, _ => long.MaxValue, null, Checker());
        var report = await doctor.ExamineAsync(Game(), Known, Verified(), CancellationToken.None);

        Assert.Equal(CompatibilityLevel.Warning, check.Level);
        Assert.Equal("build-broken", check.Id);
        Assert.Equal("You marked it as not working on this game build.", check.Text);
        var finding = Assert.Single(report.Findings, f => f.Id == "compatibility-broken");
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Contains(finding.Evidence, e => e.StartsWith("A", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Without_a_verified_build_the_build_is_not_known()
    {
        var a = await Install(Pak("A"));

        var check = Area(Checker().Check(Game(), Known, null, includeFiles: false).For(a), CompatibilityArea.GameBuild);

        Assert.Equal(CompatibilityLevel.Unknown, check.Level);
        Assert.Equal("The game build isn't known until the verification check runs.", check.Text);
    }

    // ───────────────────────────── Requirements ─────────────────────────────

    [Fact]
    public async Task A_framework_mod_shows_its_framework_and_is_blocked_without_it()
    {
        var framework = await Install(Ue4ss("3.0"));
        var lua = await Install(LuaMod());

        var met = Area(Check().For(lua), CompatibilityArea.Requirements);
        Assert.Equal(CompatibilityLevel.Ok, met.Level);
        Assert.Equal("Needs UE4SS: installed and enabled.", met.Text);

        _mods.SetEnabled(Installation.Id, framework, false); // As if something disabled it outside the normal checks.
        var unmet = Area(Check().For(lua), CompatibilityArea.Requirements);

        Assert.Equal(CompatibilityLevel.Blocked, unmet.Level);
        Assert.Equal("Needs UE4SS, which is not enabled.", unmet.Text);
        Assert.Equal("Enable UE4SS on My Mods first.", unmet.Fix);
    }

    [Fact]
    public async Task A_declared_requirement_that_is_not_installed_blocks_the_mod()
    {
        var a = await Install(Pak("A"));
        var b = await Install(Pak("B"));
        ((IModRelationStore)_profiles).Add(Installation.Id, ModId(a), ModId(b), ModRelationKind.Requires);
        await Run(LifecycleAction.Disable, a);
        await Run(LifecycleAction.Disable, b);
        _mods.SetEnabled(Installation.Id, a, true);

        var check = Area(Check().For(a), CompatibilityArea.Requirements);

        Assert.Equal(CompatibilityLevel.Blocked, check.Level);
        Assert.Equal("Needs B, which is not enabled.", check.Text);
    }

    [Fact]
    public async Task A_plain_mod_needs_nothing()
    {
        var a = await Install(Pak("A"));

        var check = Area(Check().For(a), CompatibilityArea.Requirements);

        Assert.Equal(CompatibilityLevel.Ok, check.Level);
        Assert.Equal("Needs no framework or other mod.", check.Text);
    }

    // ───────────────────────────── Files ─────────────────────────────

    [Fact]
    public async Task Files_are_checked_only_when_asked_and_missing_ones_block_the_mod()
    {
        var framework = await Install(Ue4ss("3.0"));
        Assert.DoesNotContain(Check().For(framework)!.Checks, c => c.Area == CompatibilityArea.Files);

        var fine = Area(Check(includeFiles: true).For(framework), CompatibilityArea.Files);
        Assert.Equal(CompatibilityLevel.Ok, fine.Level);
        Assert.Equal("All 4 files are in place and unchanged.", fine.Text);

        File.Delete(Full(@"b1\Binaries\Win64\dwmapi.dll"));
        var broken = Area(Check(includeFiles: true).For(framework), CompatibilityArea.Files);

        Assert.Equal(CompatibilityLevel.Blocked, broken.Level);
        Assert.Equal("1 file is missing or changed: b1\\Binaries\\Win64\\dwmapi.dll.", broken.Text);
        Assert.Equal("Use Repair on this mod.", broken.Fix);
    }

    // ───────────────────────────── Framework versions confirmed on this build ─────────────────────────────

    [Fact]
    public async Task Framework_versions_confirmed_on_this_build_are_known_good()
    {
        var old = await Install(Ue4ss("3.0"));
        Assert.Equal(CompatibilityLevel.Unknown, Area(Check().For(old), CompatibilityArea.Versions).Level);
        Assert.Equal("No UE4SS version is confirmed on this game build yet.", Area(Check().For(old), CompatibilityArea.Versions).Text);

        _evidence.Record(old, Installation.Id, Build, CompatibilityState.Tested, "owner");
        var good = Area(Check().For(old), CompatibilityArea.Versions);
        Assert.Equal(CompatibilityLevel.Ok, good.Level);
        Assert.Equal("This UE4SS version is confirmed on this game build.", good.Text);

        await Run(LifecycleAction.Disable, old); // Kept, disabled: as after an update.
        var newer = await Install(Ue4ss("4.0"));
        var other = Area(Check().For(newer), CompatibilityArea.Versions);

        // A03a: 3.0 is disabled, so it is history, not the version in use now (the old wording said "is the ... version").
        Assert.Equal(CompatibilityLevel.Warning, other.Level);
        Assert.Equal("version-history", other.Id);
        Assert.Equal("UE4SS-3.0 was confirmed on this game build and is disabled now. This one isn't confirmed yet.", other.Text);
        Assert.Equal("Check it in game and choose \"It works in game\", or switch back to the disabled version on My Mods.", other.Fix);
    }

    [Fact]
    public async Task An_archive_about_to_be_installed_is_compared_with_the_confirmed_framework_versions()
    {
        var old = await Install(Ue4ss("3.0"));
        _evidence.Record(old, Installation.Id, Build, CompatibilityState.Tested, "owner");
        await Run(LifecycleAction.Disable, old); // Kept, disabled: as after an update.
        var preview = await Preview(Ue4ss("4.0"));

        var check = Checker().ForNewFiles(Game(), preview.Plan!.Steps.Select(s => s.RelativePath).ToList(), Verified());
        var plain = Checker().ForNewFiles(Game(), [@"b1\Content\Paks\~mods\A_P.pak"], Verified());

        Assert.NotNull(check);
        Assert.Equal(CompatibilityLevel.Warning, check.Level);
        // A03a: 3.0 is disabled, so it is named as disabled history, not as the version in use now.
        Assert.Equal("UE4SS-3.0 was confirmed on this game build and is disabled now. This one isn't confirmed yet.", check.Text);
        Assert.Null(plain);
    }

    [Fact]
    public async Task The_store_names_versions_confirmed_on_a_build_and_uninstall_removes_their_notes()
    {
        var old = await Install(Ue4ss("3.0"));
        _evidence.Record(old, Installation.Id, Build, CompatibilityState.Tested, "owner");
        _evidence.Record(old, Installation.Id, "fp-0", CompatibilityState.Incompatible, "owner");
        await Run(LifecycleAction.Disable, old);

        var confirmed = Assert.Single(_evidence.ListForBuild(Installation.Id, Build));

        Assert.Equal(old, confirmed.ModVersionId);
        Assert.Equal("UE4SS-3.0", confirmed.DisplayName);
        Assert.Equal(CompatibilityState.Tested, confirmed.State);
        Assert.Equal(CompatibilityState.Incompatible, Assert.Single(_evidence.ListForBuild(Installation.Id, "fp-0")).State);

        // Notes belong to the registration (SqliteModRepository.RemoveInstalled), so an uninstalled version is no longer known-good.
        await Run(LifecycleAction.Uninstall, old);
        Assert.Empty(_evidence.ListForBuild(Installation.Id, Build));
    }

    // ───────────────────────────── This PC ─────────────────────────────

    [Fact]
    public void This_pc_is_checked_for_windows_the_verification_check_and_free_space()
    {
        var report = Check();

        Assert.Equal(CompatibilityLevel.Ok, Assert.Single(report.System, c => c.Id == "system-windows").Level);
        Assert.Equal("64-bit Windows 10.0.22631.", Assert.Single(report.System, c => c.Id == "system-windows").Text);
        Assert.Equal(CompatibilityLevel.Ok, Assert.Single(report.System, c => c.Id == "system-verified").Level);
        Assert.Equal(CompatibilityLevel.Ok, Assert.Single(report.System, c => c.Id == "system-space").Level);
    }

    [Fact]
    public async Task Problems_with_this_pc_are_reported_with_what_to_do()
    {
        await Install(Ue4ss("3.0"));
        _facts = new SystemFacts(false, new Version(6, 1), 100L * 1024 * 1024);

        var report = Checker().Check(Game(), Known, Verified(frameworks: false), includeFiles: false);

        var windows = Assert.Single(report.System, c => c.Id == "system-windows");
        Assert.Equal(CompatibilityLevel.Blocked, windows.Level);
        Assert.Equal("ObsidianMM and this game need 64-bit Windows 10 or 11. This PC has Windows 6.1.", windows.Text);
        Assert.Equal(CompatibilityLevel.Warning, Assert.Single(report.System, c => c.Id == "system-space").Level);
        var frameworks = Assert.Single(report.System, c => c.Id == "system-frameworks");
        Assert.Equal(CompatibilityLevel.Warning, frameworks.Level);
        Assert.Equal("Run the verification check on My Mods again.", frameworks.Fix);

        var unverified = Checker().Check(Game(), Known, null, includeFiles: false);
        var verified = Assert.Single(unverified.System, c => c.Id == "system-verified");
        Assert.Equal(CompatibilityLevel.Warning, verified.Level);
        Assert.Equal("This game build isn't verified on this PC.", verified.Text);
    }

    [Fact]
    public async Task The_check_changes_nothing()
    {
        await Install(Ue4ss("3.0"));
        await Install(LuaMod());
        var before = Snapshot();

        Check(includeFiles: true);

        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public async Task A_framework_version_that_is_not_the_confirmed_one_is_a_doctor_finding()
    {
        var old = await Install(Ue4ss("3.0"));
        _evidence.Record(old, Installation.Id, Build, CompatibilityState.Tested, "owner");
        await Run(LifecycleAction.Disable, old); // Kept, disabled: as after an update.
        await Install(Ue4ss("4.0"));
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, _evidence, null, null, _ => long.MaxValue, null, Checker());

        var report = await doctor.ExamineAsync(Game(), Known, Verified(), CancellationToken.None);

        var finding = Assert.Single(report.Findings, f => f.Id == "framework-version");
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Equal(FindingAction.OpenMyMods, finding.Action);
        Assert.Contains(finding.Evidence, e => e.Contains("UE4SS-3.0", StringComparison.Ordinal));
    }

    private long ModId(long versionId) => _mods.ListInstalled(Installation.Id).Single(m => m.ModVersionId == versionId).ModId;

    private sealed class Facts(Func<SystemFacts> read) : ISystemFacts
    {
        public SystemFacts Read(string gameRoot) => read();
    }
}
