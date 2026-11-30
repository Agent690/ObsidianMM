using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Storage;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Installation;

/// <summary>
/// End-to-end installs into a temporary fixture game folder: archive → library → staging → classification → policy →
/// exact plan → approval → deployment → database. Uses a "verified" copy of the Wukong profile; the real profile stays
/// unverified and must block (tested separately). Nothing here touches a real game.
/// </summary>
public sealed class InstallServiceTests : DeploymentFixture
{
    private static readonly GameProfile VerifiedFixtureProfile = GameProfiles.BlackMythWukong with { AdapterId = "fixture-game", IsVerified = true };

    private readonly FakeScanner _scanner = new();
    private readonly SqliteModRepository _mods;
    private readonly SqliteInstallSettingsStore _settings;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;

    public InstallServiceTests()
    {
        _mods = new SqliteModRepository(Database);
        _settings = new SqliteInstallSettingsStore(Database);
        _library = new FileContentLibrary(Paths);
        _stager = new ArchiveStager(Paths, _scanner);
        // The fixture seeds a placeholder mod version with no files and no profile entry; clear it so counts are exact.
        _mods.CleanupOrphans();
    }

    private InstallService Service() => new(_library, _stager, new UnrealPackageClassifier(), Coordinator(),
        new ConflictScanner(Store), _mods, _settings, Paths);

    private InstallTargetGame Game(GameProfile? profile = null, string? build = "build-1") =>
        new(Installation.Id, GameRoot, build, profile ?? VerifiedFixtureProfile);

    private string Zip(string name, params (string Path, string Content)[] entries)
    {
        var path = Path.Combine(Root, "downloads", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryPath, content) in entries)
        {
            using var stream = zip.CreateEntry(entryPath).Open();
            stream.Write(Encoding.UTF8.GetBytes(content));
        }

        return path;
    }

    private static string Sha(string content) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    private long Count(string table)
    {
        using var connection = Database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {table};";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private int StagingFolders() => Directory.Exists(Paths.StagingDirectory) ? Directory.GetDirectories(Paths.StagingDirectory).Length : 0;

    // ───────────────────────────── Safe Install (default) ─────────────────────────────

    [Fact]
    public async Task Safe_install_previews_the_exact_plan_and_installs_only_after_approval()
    {
        var service = Service();
        var before = Snapshot();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "cool mod")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.True(preview.Decision.Allowed);
        Assert.True(preview.Decision.RequiresConfirmation);
        Assert.False(preview.Decision.AutoApproved);
        Assert.False(preview.IsDryRunOnly);
        var step = Assert.Single(preview.Plan!.Steps);
        Assert.Equal(StepAction.Add, step.Action);
        Assert.Equal($@"{DeployRoot}\Cool_P.pak", step.RelativePath);
        AssertSameFolder(before, Snapshot()); // previewing never writes to the game folder

        var result = service.Install(preview, preview.Approval!);

        Assert.Equal(1, result.FilesWritten);
        Assert.Equal("cool mod", File.ReadAllText(Full($@"{DeployRoot}\Cool_P.pak")));
        var installed = Assert.Single(_mods.ListInstalled(Installation.Id));
        Assert.Equal("Cool", installed.Name);
        Assert.True(installed.Enabled);
        Assert.Equal(session.Archive.Sha256, installed.ArchiveSha256);
        Assert.Equal(1, OwnerRows());
        Assert.Equal(0, StagingFolders()); // staging copy discarded after install
        Assert.Equal(ArchiveIntegrity.Verified, _library.Verify(session.Archive)); // library keeps the original
    }

    [Fact]
    public async Task Iostore_set_installs_all_three_files()
    {
        var service = Service();
        var session = await service.PrepareAsync(
            Zip("Io.zip", (@"Io\Io_P.pak", "p"), (@"Io\Io_P.utoc", "t"), (@"Io\Io_P.ucas", "c")), Game(), CancellationToken.None);
        var preview = service.Preview(session, [], []);

        service.Install(preview, preview.Approval!);

        Assert.Equal(3, OwnerRows());
        Assert.Equal(3, Assert.Single(_mods.ListInstalled(Installation.Id)).FileCount);
    }

    [Fact]
    public async Task Installation_is_staged_from_the_library_copy_not_the_download()
    {
        var service = Service();
        var download = Zip("Cool.zip", ("Cool_P.pak", "cool mod"));
        var session = await service.PrepareAsync(download, Game(), CancellationToken.None);

        File.Delete(download); // the download can go away; the library copy is what gets installed
        var preview = service.Preview(session, [], []);
        service.Install(preview, preview.Approval!);

        Assert.Equal(Sha("cool mod"), Sha(File.ReadAllText(Full($@"{DeployRoot}\Cool_P.pak"))));
    }

    // ───────────────────────────── Mandatory gates ─────────────────────────────

    [Fact]
    public async Task Unverified_game_profile_is_dry_run_only_and_cannot_install()
    {
        var service = Service();
        var before = Snapshot();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(GameProfiles.BlackMythWukong), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.False(preview.Decision.Allowed);
        Assert.True(preview.IsDryRunOnly);
        Assert.Contains(preview.Decision.Blockers, b => b.Contains("not been verified", StringComparison.Ordinal));
        Assert.NotNull(preview.Plan); // the exact plan is still shown as a dry run
        Assert.Single(preview.Plan!.Steps);
        Assert.Null(preview.Approval);
        Assert.Equal(0, Count("ModVersions")); // nothing registered for a dry run
        Assert.Throws<InvalidOperationException>(() => service.Install(preview, new InstallApproval(preview.Plan.PlanHash, session.Archive.Sha256, "build-1", InstallSettings.Default.PolicyRevision)));
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public async Task Unmanaged_file_at_the_target_blocks()
    {
        var service = Service();
        var session = await service.PrepareAsync(Zip("Own.zip", ("UserOwn_P.pak", "different")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.False(preview.Decision.Allowed);
        Assert.Contains(preview.Decision.Blockers, b => b.Contains("UserOwn_P.pak", StringComparison.Ordinal));
        Assert.Equal("installed by hand, not by ObsidianMM", File.ReadAllText(Full($@"{DeployRoot}\UserOwn_P.pak")));
        Assert.Equal(0, Count("ModVersions"));
    }

    [Fact]
    public async Task Script_and_native_code_packages_are_blocked()
    {
        var service = Service();
        var session = await service.PrepareAsync(
            Zip("Script.zip", (@"Mods\Cool\Scripts\main.lua", "print(1)"), (@"Mods\Cool\enabled.txt", "")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.False(preview.Decision.Allowed);
        Assert.True(preview.IsDryRunOnly);
        Assert.Equal(0, Count("ModVersions"));
    }

    [Fact]
    public async Task Unknown_layout_is_blocked()
    {
        var service = Service();
        var session = await service.PrepareAsync(Zip("Odd.zip", (@"Mod\Cool_P.pak", "p"), (@"Mod\Cool_P.utoc", "t")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.False(preview.Decision.Allowed);
        Assert.Empty(preview.Files);
        Assert.Null(preview.Plan);
    }

    [Fact]
    public async Task Maximum_security_blocks_when_the_scan_did_not_complete_cleanly()
    {
        _settings.Save(new InstallSettings(InstallMode.SafeInstall, SecurityProfile.Maximum));
        _scanner.Verdict = ScanVerdict.Unavailable;
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.False(preview.Decision.Allowed);
        Assert.Contains(preview.Decision.Blockers, b => b.Contains("Maximum security", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Balanced_security_allows_an_unscanned_install_only_with_review()
    {
        _scanner.Verdict = ScanVerdict.Unavailable;
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.True(preview.Decision.Allowed);
        Assert.True(preview.Decision.RequiresConfirmation);
        Assert.Contains(preview.Decision.ReviewItems, r => r.StartsWith("Not scanned", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Threat_rejects_the_archive_before_anything_is_planned()
    {
        _scanner.Verdict = ScanVerdict.ThreatDetected;
        var service = Service();

        var ex = await Assert.ThrowsAsync<ArchiveRejectedException>(() =>
            service.PrepareAsync(Zip("Bad.zip", ("Bad_P.pak", "x")), Game(), CancellationToken.None));

        Assert.Equal(RejectReason.MalwareDetected, ex.Reason);
        Assert.Equal(0, StagingFolders());
        Assert.Equal(0, Count("ModVersions"));
    }

    [Fact]
    public async Task Running_game_refuses_install_and_leaves_nothing_registered()
    {
        var service = Service();
        var before = Snapshot();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);
        var preview = service.Preview(session, [], []);
        Probe.Running = true;

        var ex = Assert.Throws<DeploymentRefusedException>(() => service.Install(preview, preview.Approval!));

        Assert.Equal(RefusalReason.GameRunning, ex.Reason);
        AssertSameFolder(before, Snapshot());
        Assert.Equal(0, Count("ModVersions"));
        Assert.Empty(_mods.ListInstalled(Installation.Id));
    }

    // ───────────────────────────── Approval binding ─────────────────────────────

    [Fact]
    public async Task Approval_for_a_different_plan_is_refused()
    {
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);
        var preview = service.Preview(session, [], []);

        var forged = preview.Approval! with { PlanHash = new string('0', 64) };

        var ex = Assert.Throws<DeploymentRefusedException>(() => service.Install(preview, forged));
        Assert.Equal(RefusalReason.StalePlan, ex.Reason);
        Assert.False(File.Exists(Full($@"{DeployRoot}\Cool_P.pak")));
    }

    [Fact]
    public async Task Approval_for_a_different_game_build_is_refused()
    {
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);
        var preview = service.Preview(session, [], []);

        Assert.Throws<DeploymentRefusedException>(() => service.Install(preview, preview.Approval! with { GameBuildId = "build-2" }));
    }

    [Fact]
    public async Task Changing_settings_after_preview_voids_the_approval()
    {
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);
        var preview = service.Preview(session, [], []);

        _settings.Save(new InstallSettings(InstallMode.SafeInstall, SecurityProfile.Maximum));

        var ex = Assert.Throws<DeploymentRefusedException>(() => service.Install(preview, preview.Approval!));
        Assert.Equal(RefusalReason.StalePlan, ex.Reason);
        Assert.False(File.Exists(Full($@"{DeployRoot}\Cool_P.pak")));
    }

    [Fact]
    public async Task Game_folder_change_after_preview_makes_the_plan_stale()
    {
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);
        var preview = service.Preview(session, [], []);

        File.WriteAllText(Full($@"{DeployRoot}\Cool_P.pak"), "dropped in by hand after the preview");

        Assert.Throws<DeploymentRefusedException>(() => service.Install(preview, preview.Approval!));
        Assert.Equal("dropped in by hand after the preview", File.ReadAllText(Full($@"{DeployRoot}\Cool_P.pak")));
        Assert.Equal(0, Count("ModVersions"));
    }

    // ───────────────────────────── Options and Advanced Manual ─────────────────────────────

    private string OptionsZip() => Zip("Options.zip", (@"Option A\Cool_P.pak", "a"), (@"Option B\Cool_P.pak", "b"));

    [Fact]
    public async Task Options_need_a_choice_and_install_the_chosen_one()
    {
        var service = Service();
        var session = await service.PrepareAsync(OptionsZip(), Game(), CancellationToken.None);
        Assert.Equal(ClassificationStatus.NeedsChoice, session.Classification.Status);

        var none = service.Preview(session, [], []);
        Assert.False(none.Decision.Allowed);
        Assert.True(none.IsDryRunOnly);

        var b = session.Classification.Variants.Single(v => v.Name.Contains('B', StringComparison.Ordinal));
        var preview = service.Preview(session, [b.Id], []);
        Assert.True(preview.Decision.Allowed);
        Assert.Contains(preview.Decision.ReviewItems, r => r.Contains("chose", StringComparison.Ordinal));
        service.Install(preview, preview.Approval!);

        Assert.Equal("b", File.ReadAllText(Full($@"{DeployRoot}\Cool_P.pak")));
    }

    [Fact]
    public async Task Leaving_files_out_is_only_allowed_in_advanced_manual()
    {
        var service = Service();
        var session = await service.PrepareAsync(Zip("Two.zip", ("One_P.pak", "1"), ("Two_P.pak", "2")), Game(), CancellationToken.None);
        var two = $@"{DeployRoot}\Two_P.pak";

        var safe = service.Preview(session, [], [two]);
        Assert.False(safe.Decision.Allowed);
        Assert.Contains(safe.Decision.Blockers, b => b.Contains("Advanced Manual", StringComparison.Ordinal));

        _settings.Save(new InstallSettings(InstallMode.AdvancedManual, SecurityProfile.Balanced));
        var manual = service.Preview(session, [], [two]);
        Assert.True(manual.Decision.Allowed);
        Assert.True(manual.Decision.RequiresConfirmation);
        Assert.Contains(manual.Decision.ReviewItems, r => r.Contains("left out", StringComparison.Ordinal));
        service.Install(manual, manual.Approval!);

        Assert.True(File.Exists(Full($@"{DeployRoot}\One_P.pak")));
        Assert.False(File.Exists(Full(two)));
    }

    [Fact]
    public async Task Advanced_manual_does_not_lift_mandatory_protections()
    {
        _settings.Save(new InstallSettings(InstallMode.AdvancedManual, SecurityProfile.Balanced));
        var service = Service();
        var session = await service.PrepareAsync(Zip("Own.zip", ("UserOwn_P.pak", "x")), Game(GameProfiles.BlackMythWukong), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.False(preview.Decision.Allowed);
        Assert.Contains(preview.Decision.Blockers, b => b.Contains("not been verified", StringComparison.Ordinal));
        Assert.Contains(preview.Decision.Blockers, b => b.Contains("UserOwn_P.pak", StringComparison.Ordinal));
    }

    // ───────────────────────────── Smart Auto ─────────────────────────────

    [Fact]
    public async Task Smart_auto_without_a_rule_still_asks()
    {
        _settings.Save(new InstallSettings(InstallMode.SmartAuto, SecurityProfile.Balanced));
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.True(preview.Decision.Allowed);
        Assert.False(preview.Decision.AutoApproved);
        Assert.True(preview.Decision.RequiresConfirmation);
    }

    [Fact]
    public async Task Smart_auto_with_a_scoped_rule_and_clean_scan_auto_approves()
    {
        _settings.Save(new InstallSettings(InstallMode.SmartAuto, SecurityProfile.Balanced));
        _settings.EnableSmartAuto(Installation.Id, [PackageKind.PakMod]);
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.True(preview.Decision.AutoApproved);
        Assert.False(preview.Decision.RequiresConfirmation);
        service.Install(preview, preview.Approval!);
        Assert.Single(_mods.ListInstalled(Installation.Id));
    }

    [Fact]
    public async Task Smart_auto_rule_does_not_cover_other_package_kinds()
    {
        _settings.Save(new InstallSettings(InstallMode.SmartAuto, SecurityProfile.Balanced));
        _settings.EnableSmartAuto(Installation.Id, [PackageKind.PakMod]);
        var service = Service();
        var session = await service.PrepareAsync(
            Zip("Io.zip", ("Io_P.pak", "p"), ("Io_P.utoc", "t"), ("Io_P.ucas", "c")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.False(preview.Decision.AutoApproved);
        Assert.True(preview.Decision.RequiresConfirmation);
    }

    [Theory]
    [InlineData(ScanVerdict.Unavailable)]
    [InlineData(ScanVerdict.Failed)]
    [InlineData(ScanVerdict.NotChecked)]
    public async Task Smart_auto_never_auto_approves_without_a_clean_scan(ScanVerdict verdict)
    {
        _settings.Save(new InstallSettings(InstallMode.SmartAuto, SecurityProfile.Balanced));
        _settings.EnableSmartAuto(Installation.Id, [PackageKind.PakMod]);
        _scanner.Verdict = verdict;
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.True(preview.Decision.Allowed);
        Assert.False(preview.Decision.AutoApproved);
    }

    [Fact]
    public async Task Revoked_smart_auto_rule_stops_auto_approval()
    {
        _settings.Save(new InstallSettings(InstallMode.SmartAuto, SecurityProfile.Balanced));
        _settings.EnableSmartAuto(Installation.Id, [PackageKind.PakMod]);
        _settings.RevokeSmartAuto(Installation.Id);
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);

        var preview = service.Preview(session, [], []);

        Assert.Null(_settings.GetRule(Installation.Id));
        Assert.False(preview.Decision.AutoApproved);
    }

    [Fact]
    public async Task Smart_auto_rule_is_ignored_outside_smart_auto_mode()
    {
        _settings.EnableSmartAuto(Installation.Id, [PackageKind.PakMod]); // mode stays Safe Install
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);

        Assert.False(service.Preview(session, [], []).Decision.AutoApproved);
    }

    [Fact]
    public void Smart_auto_rules_cannot_cover_script_or_framework_packages()
    {
        Assert.Throws<ArgumentException>(() => _settings.EnableSmartAuto(Installation.Id, [PackageKind.ScriptMod]));
        Assert.Throws<ArgumentException>(() => _settings.EnableSmartAuto(Installation.Id, [PackageKind.PakMod, PackageKind.Framework]));
        Assert.Null(_settings.GetRule(Installation.Id));
    }

    // ───────────────────────────── Cancel, orphans, settings ─────────────────────────────

    [Fact]
    public async Task Cancel_removes_the_pending_registration_and_staging_but_keeps_the_library_copy()
    {
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);
        var preview = service.Preview(session, [], []);
        Assert.Equal(1, Count("ModVersions"));

        service.Cancel(session, preview);

        Assert.Equal(0, Count("ModVersions"));
        Assert.Equal(0, Count("ModFiles"));
        Assert.Equal(0, Count("Mods"));
        Assert.Equal(0, StagingFolders());
        Assert.Equal(ArchiveIntegrity.Verified, _library.Verify(session.Archive));
    }

    [Fact]
    public async Task Orphaned_pending_registrations_are_cleaned_but_installed_mods_are_kept()
    {
        var service = Service();
        var installed = await service.PrepareAsync(Zip("Keep.zip", ("Keep_P.pak", "k")), Game(), CancellationToken.None);
        var keep = service.Preview(installed, [], []);
        service.Install(keep, keep.Approval!);

        var abandoned = await service.PrepareAsync(Zip("Gone.zip", ("Gone_P.pak", "g")), Game(), CancellationToken.None);
        service.Preview(abandoned, [], []); // app "closes" here without install or cancel

        Assert.Equal(1, _mods.CleanupOrphans());
        Assert.Single(_mods.ListInstalled(Installation.Id));
        Assert.Equal(1, Count("ModVersions"));
        Assert.Equal(1, OwnerRows());
    }

    [Fact]
    public async Task Installed_versions_cannot_be_discarded_as_pending()
    {
        var service = Service();
        var session = await service.PrepareAsync(Zip("Cool.zip", ("Cool_P.pak", "x")), Game(), CancellationToken.None);
        var preview = service.Preview(session, [], []);
        service.Install(preview, preview.Approval!);

        Assert.Throws<InvalidOperationException>(() => _mods.DiscardPending(preview.Registration!.ModVersionId));
        Assert.Single(_mods.ListInstalled(Installation.Id));
    }

    [Fact]
    public void Settings_default_to_safe_install_and_balanced_and_persist()
    {
        Assert.Equal(InstallSettings.Default, _settings.Load());

        _settings.Save(new InstallSettings(InstallMode.AdvancedManual, SecurityProfile.Maximum));

        Assert.Equal(new InstallSettings(InstallMode.AdvancedManual, SecurityProfile.Maximum), new SqliteInstallSettingsStore(Database).Load());
    }

    [Fact]
    public void Damaged_settings_fall_back_to_safe_defaults()
    {
        using (var connection = Database.Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "INSERT INTO Settings (key, value, updated_utc) VALUES ('install.mode', 'YOLO', 'now'), ('install.security', '99', 'now');";
            command.ExecuteNonQuery();
        }

        Assert.Equal(InstallSettings.Default, _settings.Load());
    }

    [Fact]
    public async Task Sharing_an_identical_file_with_another_mod_needs_review_and_adds_an_owner()
    {
        var service = Service();
        var first = await service.PrepareAsync(Zip("A.zip", ("Shared_P.pak", "same")), Game(), CancellationToken.None);
        var a = service.Preview(first, [], []);
        service.Install(a, a.Approval!);

        var second = await service.PrepareAsync(Zip("B.zip", ("Shared_P.pak", "same"), ("B_P.pak", "b")), Game(), CancellationToken.None);
        var b = service.Preview(second, [], []);

        Assert.True(b.Decision.Allowed);
        Assert.NotEmpty(b.Decision.ReviewItems);
        Assert.Contains(b.Plan!.Steps, s => s.Action == StepAction.AddOwner);
        service.Install(b, b.Approval!);
        Assert.Equal(3, OwnerRows());
        Assert.Equal(2, _mods.ListInstalled(Installation.Id).Count);
    }

    private sealed class FakeScanner : IMalwareScanner
    {
        public ScanVerdict Verdict { get; set; } = ScanVerdict.NoThreatsDetected;

        public string Name => "fixture scanner";

        public Task<ScanReport> ScanAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(new ScanReport(Verdict, Name, "fixture", DateTimeOffset.UtcNow));
    }
}
