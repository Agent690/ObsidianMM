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
/// A03a (design review V2, sections 3 and 7): compatibility evidence freshness. These tests run on a temporary
/// fixture copy of the Wukong layout with a disposable database. They cover invalidated evidence, a game build
/// changing A→B→A, invalidation with an unknown build, the latest note on another build hiding a note on the
/// exact build, trusted sources, and the review and negative states. They go through the real compatibility
/// report, the install preview check and the Doctor suggestions.
/// </summary>
public sealed class A03aEvidenceFreshnessTests : DeploymentFixture
{
    private const string Build = "fp-1";
    private const string OtherBuild = "fp-2";
    private static readonly GameProfile VerifiedProfile = GameProfiles.BlackMythWukong with { IsVerified = true };

    private readonly SqliteModRepository _mods;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly SqliteProfileStore _profiles;
    private readonly SqliteUpdateStore _evidence;
    private readonly InstallService _installer;
    private readonly SystemFacts _facts = new(true, new Version(10, 0, 22631), 100L * 1024 * 1024 * 1024);

    public A03aEvidenceFreshnessTests()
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

    // ───────────────────────────── Invalidated evidence (report path) ─────────────────────────────

    [Fact]
    public async Task A03a_invalidated_evidence_on_the_current_build_is_not_reported_as_confirmed()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, "owner");

        // The game moves to another build and back again: A→B→A.
        _evidence.InvalidateOtherBuilds(Installation.Id, OtherBuild);
        _evidence.InvalidateOtherBuilds(Installation.Id, Build);

        // Precondition: the stored note is the one for this build, and it is marked invalidated.
        var stored = Assert.Single(_evidence.ListLatest(Installation.Id), r => r.ModVersionId == a);
        Assert.Equal(Build, stored.GameBuild);
        Assert.True(stored.Invalidated);

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);

        Assert.NotEqual("build-confirmed", check.Id);
        Assert.NotEqual(CompatibilityLevel.Ok, check.Level);
        Assert.NotEqual("You confirmed it works on this game build.", check.Text);
    }

    [Fact]
    public async Task A03a_report_and_doctor_agree_after_the_build_goes_A_to_B_to_A()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, "owner");
        _evidence.InvalidateOtherBuilds(Installation.Id, OtherBuild);
        _evidence.InvalidateOtherBuilds(Installation.Id, Build);

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, _evidence, null, null, _ => long.MaxValue, null, Checker());
        var report = await doctor.ExamineAsync(Game(), Known, Verified(), CancellationToken.None);
        var stale = report.Findings.Any(f => f.Id == "compatibility-stale");

        // The Doctor calls the note out of date while the report calls the mod confirmed. Both can't be true.
        Assert.False(stale && check.Id == "build-confirmed",
            $"Doctor reported compatibility-stale while the report showed {check.Id} ({check.Level}).");
    }

    // ───────────────────────────── Unknown or blank build ─────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A03a_invalidating_with_an_unknown_build_keeps_every_note(string? currentBuild)
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, "owner");

        var invalidated = _evidence.InvalidateOtherBuilds(Installation.Id, currentBuild);

        Assert.Equal(0, invalidated);
        var stored = Assert.Single(_evidence.ListLatest(Installation.Id), r => r.ModVersionId == a);
        Assert.False(stored.Invalidated);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A03a_an_unknown_build_does_not_turn_a_confirmed_mod_stale_in_the_doctor(string? currentBuild)
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, "owner");

        _evidence.InvalidateOtherBuilds(Installation.Id, currentBuild);
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, _evidence, null, null, _ => long.MaxValue, null, Checker());
        var report = await doctor.ExamineAsync(Game(), Known, Verified(), CancellationToken.None);

        Assert.DoesNotContain(report.Findings, f => f.Id == "compatibility-stale");
        var check = Area(Check().For(a), CompatibilityArea.GameBuild);
        Assert.Equal("build-confirmed", check.Id);
        Assert.Equal(CompatibilityLevel.Ok, check.Level);
    }

    // ───────────────────────────── Latest note per version across builds ─────────────────────────────

    [Theory]
    [InlineData(CompatibilityState.ReviewRequired, "owner")]
    [InlineData(CompatibilityState.Incompatible, "owner")]
    [InlineData(CompatibilityState.Tested, "imported")]
    public async Task A03a_latest_note_overrides_older_exact_build_framework_pass(CompatibilityState state, string source)
    {
        var version = await Install(Ue4ss("3.0"));
        _evidence.Record(version, Installation.Id, Build, CompatibilityState.Tested, "owner");
        _evidence.Record(version, Installation.Id, OtherBuild, state, source);

        var report = Check().For(version);
        Assert.NotEqual(CompatibilityLevel.Ok, Area(report, CompatibilityArea.GameBuild).Level);
        Assert.NotEqual(CompatibilityLevel.Ok, Area(report, CompatibilityArea.Versions).Level);
    }

    [Fact]
    public async Task A03a_newer_pass_on_another_build_does_not_resurrect_older_current_failure()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Incompatible, "owner");
        _evidence.Record(a, Installation.Id, OtherBuild, CompatibilityState.Tested, "owner");

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);
        Assert.NotEqual("build-broken", check.Id);
        Assert.NotEqual(CompatibilityLevel.Ok, check.Level);
    }

    [Fact]
    public async Task A03a_new_explicit_owner_note_on_returning_build_confirms_again()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, "owner");
        _evidence.InvalidateOtherBuilds(Installation.Id, OtherBuild);
        _evidence.InvalidateOtherBuilds(Installation.Id, Build);
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, "owner");
        var check = Area(Check().For(a), CompatibilityArea.GameBuild);
        Assert.Equal("build-confirmed", check.Id);
        Assert.Equal(CompatibilityLevel.Ok, check.Level);
    }

    // Trusted sources

    [Theory]
    [InlineData("imported")]
    [InlineData("nexus-endorsement")]
    [InlineData("unknown")]
    public async Task A03a_a_pass_from_an_untrusted_source_does_not_confirm_a_mod(string source)
    {
        var a = await Install(Pak("A"));

        // The store may refuse the note outright. If it keeps it, the note must not count as confirmed.
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, source);

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);

        Assert.NotEqual("build-confirmed", check.Id);
        Assert.NotEqual(CompatibilityLevel.Ok, check.Level);
    }

    [Theory]
    [InlineData("imported")]
    [InlineData("nexus-endorsement")]
    public async Task A03a_a_framework_pass_from_an_untrusted_source_does_not_confirm_that_version(string source)
    {
        var ue4ss = await Install(Ue4ss("3.0"));

        _evidence.Record(ue4ss, Installation.Id, Build, CompatibilityState.Tested, source);

        var check = Area(Check().For(ue4ss), CompatibilityArea.Versions);

        Assert.NotEqual("version-confirmed", check.Id);
        Assert.NotEqual(CompatibilityLevel.Ok, check.Level);
    }

    [Fact]
    public async Task A03a_a_pass_recorded_by_the_owner_confirms_the_mod()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, "owner");

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);

        Assert.Equal("build-confirmed", check.Id);
        Assert.Equal(CompatibilityLevel.Ok, check.Level);
    }

    // ───────────────────────────── Install preview and Doctor suggestion ─────────────────────────────

    [Fact]
    public async Task A03a_install_preview_does_not_suggest_a_framework_version_whose_note_was_invalidated()
    {
        var old = await Install(Ue4ss("3.0"));
        _evidence.Record(old, Installation.Id, Build, CompatibilityState.Tested, "owner");
        _evidence.InvalidateOtherBuilds(Installation.Id, OtherBuild);
        _evidence.InvalidateOtherBuilds(Installation.Id, Build);
        Assert.True(Assert.Single(_evidence.ListLatest(Installation.Id), r => r.ModVersionId == old).Invalidated);
        await Run(LifecycleAction.Disable, old); // Kept, disabled: as after an update.

        var preview = await Preview(Ue4ss("4.0"));
        var check = Checker().ForNewFiles(Game(), preview.Plan!.Steps.Select(s => s.RelativePath).ToList(), Verified());

        Assert.NotNull(check);
        Assert.NotEqual("version-other", check.Id);
        Assert.DoesNotContain("UE4SS-3.0", check.Text, StringComparison.Ordinal);
        Assert.Equal("version-none", check.Id);
        Assert.Equal("No UE4SS version is confirmed on this game build yet.", check.Text);
    }

    [Fact]
    public async Task A03a_doctor_does_not_suggest_a_framework_version_whose_note_was_invalidated()
    {
        var old = await Install(Ue4ss("3.0"));
        _evidence.Record(old, Installation.Id, Build, CompatibilityState.Tested, "owner");
        _evidence.InvalidateOtherBuilds(Installation.Id, OtherBuild);
        _evidence.InvalidateOtherBuilds(Installation.Id, Build);
        await Run(LifecycleAction.Disable, old); // Kept, disabled: as after an update.
        await Install(Ue4ss("4.0"));
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, _evidence, null, null, _ => long.MaxValue, null, Checker());

        var report = await doctor.ExamineAsync(Game(), Known, Verified(), CancellationToken.None);

        Assert.DoesNotContain(report.Findings, f =>
            f.Id == "framework-version" && f.Evidence.Any(e => e.Contains("UE4SS-3.0", StringComparison.Ordinal)));
    }

    // ───────────────────────────── Review and negative states (characterization) ─────────────────────────────

    [Fact]
    public async Task A03a_a_review_note_on_the_current_build_asks_for_review()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.ReviewRequired, "owner");

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);

        Assert.Equal("build-review", check.Id);
        Assert.Equal(CompatibilityLevel.Unknown, check.Level);
        Assert.Equal("Needs review on this game build.", check.Text);
    }

    [Fact]
    public async Task A03a_a_failure_note_on_the_current_build_is_a_warning_in_the_report_and_the_doctor()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Incompatible, "owner");

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, _evidence, null, null, _ => long.MaxValue, null, Checker());
        var report = await doctor.ExamineAsync(Game(), Known, Verified(), CancellationToken.None);

        Assert.Equal("build-broken", check.Id);
        Assert.Equal(CompatibilityLevel.Warning, check.Level);
        var finding = Assert.Single(report.Findings, f => f.Id == "compatibility-broken");
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
    }

    [Fact]
    public async Task A03a_a_mod_with_no_note_is_not_confirmed()
    {
        var a = await Install(Pak("A"));

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);

        Assert.Equal("build-unknown", check.Id);
        Assert.Equal(CompatibilityLevel.Unknown, check.Level);
        Assert.Equal("Not confirmed on this game build yet.", check.Text);
    }

    // ───────────────────────────── Unknown stored build and installation isolation (store) ─────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    [InlineData("\u00a0")]
    public async Task A03a_invalidating_keeps_notes_with_an_unknown_stored_build_and_other_installations(string? storedBuild)
    {
        var unknown = await Install(Pak("A"));
        var known = await Install(Pak("B"));
        var second = SecondInstallation();
        _evidence.Record(unknown, Installation.Id, storedBuild, CompatibilityState.Tested, CompatibilityEvidence.OwnerSource);
        _evidence.Record(known, Installation.Id, Build, CompatibilityState.Tested, CompatibilityEvidence.OwnerSource);
        _evidence.Record(known, second, Build, CompatibilityState.Tested, CompatibilityEvidence.OwnerSource);

        var invalidated = _evidence.InvalidateOtherBuilds(Installation.Id, OtherBuild);

        // Only the note made on a known other build of this installation changes.
        Assert.Equal(1, invalidated);
        var first = _evidence.ListLatest(Installation.Id);
        Assert.True(Assert.Single(first, r => r.ModVersionId == known).Invalidated);
        var kept = Assert.Single(first, r => r.ModVersionId == unknown);
        Assert.False(kept.Invalidated);
        Assert.NotEqual(CompatibilityStanding.Earlier, CompatibilityEvidence.Classify(kept, OtherBuild));
        Assert.Equal(CompatibilityStanding.None, CompatibilityEvidence.Classify(kept, OtherBuild));

        var other = Assert.Single(_evidence.ListLatest(second), r => r.ModVersionId == known);
        Assert.False(other.Invalidated);
        Assert.Equal(Build, other.GameBuild);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A03a_an_owner_note_with_an_unknown_stored_build_is_not_reported_as_earlier(string? storedBuild)
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, storedBuild, CompatibilityState.Tested, CompatibilityEvidence.OwnerSource);

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, _evidence, null, null, _ => long.MaxValue, null, Checker());
        var report = await doctor.ExamineAsync(Game(), Known, Verified(), CancellationToken.None);

        Assert.NotEqual("build-earlier", check.Id);
        Assert.NotEqual("build-confirmed", check.Id);
        Assert.NotEqual(CompatibilityLevel.Ok, check.Level);
        Assert.DoesNotContain(report.Findings, f => f.Id == "compatibility-stale");
    }

    // ───────────────────────────── Invalidated negative (store) ─────────────────────────────

    [Fact]
    public async Task A03a_an_invalidated_failure_note_is_kept_but_no_longer_reported_as_broken()
    {
        var a = await Install(Pak("A"));
        _evidence.Record(a, Installation.Id, Build, CompatibilityState.Incompatible, CompatibilityEvidence.OwnerSource);
        _evidence.InvalidateOtherBuilds(Installation.Id, OtherBuild);
        _evidence.InvalidateOtherBuilds(Installation.Id, Build);

        var latest = Assert.Single(_evidence.ListLatest(Installation.Id), r => r.ModVersionId == a);
        Assert.True(latest.Invalidated);
        Assert.Equal(CompatibilityState.Incompatible, latest.State);
        Assert.Equal(Build, latest.GameBuild);
        Assert.Equal(CompatibilityStanding.None, CompatibilityEvidence.Classify(latest, Build));

        var check = Area(Check().For(a), CompatibilityArea.GameBuild);
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, _evidence, null, null, _ => long.MaxValue, null, Checker());
        var report = await doctor.ExamineAsync(Game(), Known, Verified(), CancellationToken.None);

        Assert.NotEqual("build-broken", check.Id);
        Assert.DoesNotContain(report.Findings, f => f.Id == "compatibility-broken");
    }

    // ───────────────────────────── Equal timestamps (store) ─────────────────────────────

    [Theory]
    [InlineData(CompatibilityState.Tested, CompatibilityState.Incompatible)]
    [InlineData(CompatibilityState.Incompatible, CompatibilityState.Tested)]
    public async Task A03a_with_equal_timestamps_the_note_recorded_last_wins(CompatibilityState first, CompatibilityState last)
    {
        var a = await Install(Pak("A"));
        var frozen = new SqliteUpdateStore(Database, new FixedTime(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)));
        frozen.Record(a, Installation.Id, Build, first, CompatibilityEvidence.OwnerSource);
        frozen.Record(a, Installation.Id, Build, last, CompatibilityEvidence.OwnerSource);

        var latest = Assert.Single(frozen.ListLatest(Installation.Id), r => r.ModVersionId == a);
        Assert.Equal(last, latest.State);
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), latest.RecordedUtc);
        var onBuild = Assert.Single(frozen.ListForBuild(Installation.Id, Build), v => v.ModVersionId == a);
        Assert.Equal(last, onBuild.State);
    }

    // ───────────────────────────── Doctor: unknown or review, agreeing with the report, no writes ─────────────────────────────

    public enum UnknownCase
    {
        RejectedSource,
        ReviewNote,
        InvalidatedFailure,
        CurrentBuildUnavailable,
    }

    [Theory]
    [InlineData(UnknownCase.RejectedSource)]
    [InlineData(UnknownCase.ReviewNote)]
    [InlineData(UnknownCase.InvalidatedFailure)]
    [InlineData(UnknownCase.CurrentBuildUnavailable)]
    public async Task A03a_the_doctor_reports_unknown_or_review_agrees_with_the_report_and_writes_nothing(UnknownCase @case)
    {
        var a = await Install(Pak("A"));
        var verification = Verified();
        switch (@case)
        {
            case UnknownCase.RejectedSource:
                _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, "imported");
                break;
            case UnknownCase.ReviewNote:
                _evidence.Record(a, Installation.Id, Build, CompatibilityState.ReviewRequired, CompatibilityEvidence.OwnerSource);
                break;
            case UnknownCase.InvalidatedFailure:
                _evidence.Record(a, Installation.Id, Build, CompatibilityState.Incompatible, CompatibilityEvidence.OwnerSource);
                _evidence.InvalidateOtherBuilds(Installation.Id, OtherBuild);
                _evidence.InvalidateOtherBuilds(Installation.Id, Build);
                break;
            case UnknownCase.CurrentBuildUnavailable:
                _evidence.Record(a, Installation.Id, Build, CompatibilityState.Tested, CompatibilityEvidence.OwnerSource);
                verification = verification with { CurrentFingerprint = null };
                break;
        }

        var before = _evidence.ListLatest(Installation.Id);
        var counting = new CountingStore(_evidence);
        var checker = Checker(counting);
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, counting, null, null, _ => long.MaxValue, null, checker);

        var report = await doctor.ExamineAsync(Game(), Known, verification, CancellationToken.None);
        var check = Area(checker.Check(Game(), Known, verification, false).For(a), CompatibilityArea.GameBuild);

        Assert.Equal(0, counting.Writes);
        Assert.Equal(before, _evidence.ListLatest(Installation.Id));
        Assert.DoesNotContain(report.Findings, f => f.Id == "compatibility-broken");
        Assert.DoesNotContain(report.Findings, f => f.Id == "compatibility-stale");
        Assert.Contains(report.Findings, f => f.Id is "compatibility-unknown" or "compatibility-review");
        Assert.NotEqual("build-confirmed", check.Id);
        Assert.NotEqual("build-broken", check.Id);
        Assert.NotEqual(CompatibilityLevel.Ok, check.Level);
    }

    // ───────────────────────────── A disabled confirmed framework version is history ─────────────────────────────

    private const string CurrentProviderWording = "is the UE4SS version confirmed on this game build";

    [Fact]
    public async Task A03a_install_preview_describes_a_disabled_confirmed_framework_version_as_history()
    {
        var old = await Install(Ue4ss("3.0"));
        _evidence.Record(old, Installation.Id, Build, CompatibilityState.Tested, CompatibilityEvidence.OwnerSource);
        await Run(LifecycleAction.Disable, old); // Kept, disabled: as after an update.

        var preview = await Preview(Ue4ss("4.0"));
        var check = Checker().ForNewFiles(Game(), preview.Plan!.Steps.Select(s => s.RelativePath).ToList(), Verified());

        Assert.NotNull(check);
        Assert.NotEqual(CompatibilityLevel.Ok, check.Level);
        Assert.Contains("UE4SS-3.0", check.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(CurrentProviderWording, check.Text, StringComparison.Ordinal);
        Assert.Contains("disabled", check.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A03a_disabled_framework_own_report_does_not_claim_current_confirmation()
    {
        var framework = await Install(Ue4ss("3.0"));
        _evidence.Record(framework, Installation.Id, Build, CompatibilityState.Tested, "owner");
        await Run(LifecycleAction.Disable, framework);
        var report = Check().For(framework);
        foreach (var area in new[] { CompatibilityArea.GameBuild, CompatibilityArea.Versions })
        {
            var check = Area(report, area);
            Assert.NotEqual(CompatibilityLevel.Ok, check.Level);
            Assert.Contains("disabled", check.Text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task A03a_report_and_doctor_describe_a_disabled_confirmed_framework_version_as_history()
    {
        var old = await Install(Ue4ss("3.0"));
        _evidence.Record(old, Installation.Id, Build, CompatibilityState.Tested, CompatibilityEvidence.OwnerSource);
        await Run(LifecycleAction.Disable, old); // Kept, disabled: as after an update.
        var current = await Install(Ue4ss("4.0"));
        var doctor = new ModDoctor(Lifecycle(), _mods, Store, Probe, Paths, _profiles, _evidence, null, null, _ => long.MaxValue, null, Checker());

        var check = Area(Check().For(current), CompatibilityArea.Versions);
        var report = await doctor.ExamineAsync(Game(), Known, Verified(), CancellationToken.None);

        Assert.NotEqual(CompatibilityLevel.Ok, check.Level);
        Assert.DoesNotContain(CurrentProviderWording, check.Text, StringComparison.Ordinal);
        if (check.Text.Contains("UE4SS-3.0", StringComparison.Ordinal))
        {
            Assert.Contains("disabled", check.Text, StringComparison.OrdinalIgnoreCase);
        }

        var mentions = report.Findings.SelectMany(f => f.Evidence).Where(e => e.Contains("UE4SS-3.0", StringComparison.Ordinal)).ToList();
        Assert.All(mentions, e =>
        {
            Assert.DoesNotContain(CurrentProviderWording, e, StringComparison.Ordinal);
            Assert.Contains("disabled", e, StringComparison.OrdinalIgnoreCase);
        });
    }

    // ───────────────────────────── Helpers (same as CompatibilityCheckerTests) ─────────────────────────────

    private long SecondInstallation()
    {
        var root = Path.Combine(Root, "Game2");
        Directory.CreateDirectory(root);
        using var connection = Database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Installations (game_id, root_path, store, created_utc) VALUES (1, $r, 'manual', 'now') RETURNING id;";
        command.Parameters.AddWithValue("$r", root);
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private LifecycleGame Game() => new(Installation.Id, GameRoot, VerifiedProfile) { FrameworksAllowed = true };

    private KnownInstallation Known => new(Installation.Id, VerifiedProfile.AdapterId, GameRoot, DetectionSource.Manual, "b1");

    private ModLifecycleService Lifecycle() => new(_library, _stager, Coordinator(), _mods, _history, Paths, null, _profiles, _profiles);

    private CompatibilityChecker Checker(ICompatibilityStore? store = null) =>
        new(_mods, Lifecycle(), new Facts(() => _facts), store ?? _evidence, _profiles);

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
        ("dwmapi.dll", "proxy " + version), (@"ue4ss/UE4SS.dll", "ue4ss " + version), (@"ue4ss/UE4SS-settings.ini", "[General]"),
        (@"ue4ss/Mods/mods.txt", "BPModLoaderMod : 1"));

    private string Pak(string name) => Zip(name + ".zip", (name + "_P.pak", name));

    private async Task<InstallPreview> Preview(string zip)
    {
        var session = await _installer.PrepareAsync(zip,
            new InstallTargetGame(Installation.Id, GameRoot, "b1", VerifiedProfile) { FrameworksAllowed = true }, CancellationToken.None);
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

    private sealed class Facts(Func<SystemFacts> read) : ISystemFacts
    {
        public SystemFacts Read(string gameRoot) => read();
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>Passes every call to the real store and counts the ones that would change evidence.</summary>
    private sealed class CountingStore(ICompatibilityStore inner) : ICompatibilityStore
    {
        public int Writes { get; private set; }

        public void Record(long modVersionId, long installationId, string? gameBuild, CompatibilityState state, string source)
        {
            Writes++;
            inner.Record(modVersionId, installationId, gameBuild, state, source);
        }

        public IReadOnlyList<CompatibilityRecord> ListLatest(long installationId) => inner.ListLatest(installationId);

        public int InvalidateOtherBuilds(long installationId, string? currentBuild)
        {
            Writes++;
            return inner.InvalidateOtherBuilds(installationId, currentBuild);
        }

        public IReadOnlyList<ConfirmedVersion> ListForBuild(long installationId, string gameBuild) => inner.ListForBuild(installationId, gameBuild);
    }
}
