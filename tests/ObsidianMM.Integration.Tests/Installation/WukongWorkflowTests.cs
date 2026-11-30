using System.IO.Compression;
using System.Text;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Games.Steam;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Games;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Installation;

/// <summary>
/// Phase 11: the verification check and the full local workflow with the real (unverified) Black Myth: Wukong profile,
/// on a temporary fixture copy of the Wukong folder layout. The hand-placed <c>UserOwn_P.pak</c> must survive everything.
/// </summary>
public sealed class WukongWorkflowTests : DeploymentFixture
{
    private const string Unmanaged = DeployRoot + @"\UserOwn_P.pak";
    private const string UnmanagedContent = "installed by hand, not by ObsidianMM";

    private readonly SqliteModRepository _mods;
    private readonly SqliteGameVerificationStore _store;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly FakeBuildReader _build = new() { BuildId = "17000001" };

    public WukongWorkflowTests()
    {
        _mods = new SqliteModRepository(Database);
        _store = new SqliteGameVerificationStore(Database);
        _history = new SqliteLifecycleHistory(Database);
        _library = new FileContentLibrary(Paths);
        _stager = new ArchiveStager(Paths, new NoOpScanner("fixture"));
        _mods.CleanupOrphans();
    }

    private KnownInstallation Known => new(Installation.Id, GameProfiles.BlackMythWukong.AdapterId, GameRoot, DetectionSource.Steam, "17000001");

    private GameVerificationService Verifier(long freeSpace = long.MaxValue) => new(
        Coordinator(), _library, _mods, _store, Probe, _build, Paths, GameProfiles.Find, _ => freeSpace);

    private InstallService Installer() => new(_library, _stager, new UnrealPackageClassifier(), Coordinator(), new ConflictScanner(Store), _mods,
        new SqliteInstallSettingsStore(Database), Paths, _history);

    private ModLifecycleService Lifecycle() => new(_library, _stager, Coordinator(), _mods, _history, Paths);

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

    private string ModsDir => Full(DeployRoot);

    // ───────────────────────────── Verification check ─────────────────────────────

    [Fact]
    public void Unchecked_wukong_install_is_not_verified_and_stays_a_dry_run()
    {
        var status = Verifier().GetStatus(Known);

        Assert.Equal(VerificationState.NotVerified, status.State);
        Assert.False(status.EffectiveProfile.IsVerified);
        Assert.False(GameProfiles.BlackMythWukong.IsVerified); // the bundled profile itself is never flipped
    }

    [Fact]
    public void Preview_describes_the_check_and_changes_nothing()
    {
        var before = Snapshot();

        var preview = Verifier().Preview(Known);

        Assert.True(preview.CanRun);
        Assert.Contains(preview.Lines, l => l.Contains("Back up the 1 file(s)", StringComparison.Ordinal));
        Assert.Contains(preview.Lines, l => l.Contains("17000001", StringComparison.Ordinal));
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public async Task Check_backs_up_writes_and_removes_a_probe_and_leaves_the_folder_exactly_as_before()
    {
        var before = Snapshot();

        var report = await Verifier().RunAsync(Known, CancellationToken.None);

        Assert.True(report.Passed, string.Join(" | ", report.Steps.Select(s => $"{s.Name}: {s.Detail}")));
        Assert.All(report.Steps, s => Assert.True(s.Passed));
        Assert.Equal(new[] { "Game files", "Game build", "Game closed", "Backup", "Write test", "Clean-up test", "Folder unchanged", "Framework folder" },
            report.Steps.Select(s => s.Name));
        Assert.True(report.Record!.FrameworksChecked);
        Assert.True(Verifier().GetStatus(Known).AllowsFrameworks);
        AssertSameFolder(before, Snapshot());
        Assert.Empty(_mods.ListInstalled(Installation.Id));
        Assert.Equal(0, OwnerRows());

        var record = Assert.IsType<GameVerificationRecord>(report.Record);
        Assert.Equal("17000001", record.BuildId);
        Assert.Equal(UnmanagedContent, File.ReadAllText(Path.Combine(record.BackupPath, "files", "UserOwn_P.pak")));
        Assert.True(File.Exists(Path.Combine(record.BackupPath, "manifest.json")));

        var status = Verifier().GetStatus(Known);
        Assert.Equal(VerificationState.Verified, status.State);
        Assert.True(status.EffectiveProfile.IsVerified);
    }

    [Fact]
    public async Task Check_does_not_leave_a_mods_folder_it_had_to_create()
    {
        File.Move(Full(Unmanaged), Path.Combine(Root, "parked.pak"));
        Directory.Delete(ModsDir);

        var report = await Verifier().RunAsync(Known, CancellationToken.None);

        Assert.True(report.Passed, string.Join(" | ", report.Steps.Select(s => s.Detail)));
        Assert.False(Directory.Exists(ModsDir));
    }

    [Fact]
    public async Task Running_game_blocks_the_check_and_nothing_is_recorded()
    {
        Probe.Running = true;
        var before = Snapshot();

        Assert.False(Verifier().Preview(Known).CanRun);
        var report = await Verifier().RunAsync(Known, CancellationToken.None);

        Assert.False(report.Passed);
        Assert.Equal("Game closed", report.Steps[^1].Name);
        Assert.Null(_store.GetActive(Installation.Id));
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public void Too_little_disk_space_blocks_the_check()
    {
        Assert.Contains(Verifier(freeSpace: 1024).Preview(Known).Blockers, b => b.Contains("disk space", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Missing_game_executable_fails_the_check()
    {
        File.Delete(Full(@"b1\Binaries\Win64\b1-Win64-Shipping.exe"));

        var report = await Verifier().RunAsync(Known, CancellationToken.None);

        Assert.False(report.Passed);
        Assert.Equal("Game files", Assert.Single(report.Steps).Name);
    }

    [Fact]
    public async Task Game_update_makes_the_verification_outdated()
    {
        await Verifier().RunAsync(Known, CancellationToken.None);

        _build.BuildId = "17000002";

        var status = Verifier().GetStatus(Known);
        Assert.Equal(VerificationState.Outdated, status.State);
        Assert.False(status.EffectiveProfile.IsVerified);
    }

    [Fact]
    public async Task Changed_executable_makes_the_verification_outdated_even_without_a_build_id()
    {
        _build.BuildId = null;
        var known = Known with { BuildId = null };
        await Verifier().RunAsync(known, CancellationToken.None);
        Assert.Equal(VerificationState.Verified, Verifier().GetStatus(known).State);

        File.AppendAllText(Full(@"b1\Binaries\Win64\b1-Win64-Shipping.exe"), " patched");

        Assert.Equal(VerificationState.Outdated, Verifier().GetStatus(known).State);
    }

    [Fact]
    public async Task Revoke_and_load_confirmation()
    {
        Assert.Throws<InvalidOperationException>(() => Verifier().ConfirmLoad(Known));
        await Verifier().RunAsync(Known, CancellationToken.None);

        Verifier().ConfirmLoad(Known);
        Assert.NotNull(Verifier().GetStatus(Known).Record!.LoadConfirmedUtc);
        Assert.Contains("confirmed that mods load", Verifier().GetStatus(Known).Message, StringComparison.Ordinal);

        Verifier().Revoke(Known);
        Assert.Equal(VerificationState.NotVerified, Verifier().GetStatus(Known).State);
    }

    [Fact]
    public async Task Leftover_probe_from_a_crash_is_cleaned_on_the_next_check()
    {
        // A crash after the probe was deployed leaves it registered and owning a file.
        var source = Path.Combine(Root, "probe.txt");
        File.WriteAllText(source, "probe");
        var stored = _library.Import(source);
        var sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("probe")));
        var target = DeployRoot + @"\ObsidianMM-check-leftover.txt";
        var registration = _mods.RegisterPending(Installation.Id, GameVerificationService.ProbeModName, stored, "probe.txt",
            [new Core.Classification.TargetFile("probe.txt", target, sha, 5)]);
        _mods.MarkInstalled(Installation.Id, registration.ModVersionId);
        var coordinator = Coordinator();
        coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot,
            [new DeploymentFile(target, source, sha, 5, registration.ModFileIdsByTarget[target])]));
        Assert.True(File.Exists(Full(target)));

        var report = await Verifier().RunAsync(Known, CancellationToken.None);

        Assert.True(report.Passed, string.Join(" | ", report.Steps.Select(s => s.Detail)));
        Assert.False(File.Exists(Full(target)));
        Assert.Empty(_mods.ListInstalled(Installation.Id));
        Assert.Equal(UnmanagedContent, File.ReadAllText(Full(Unmanaged)));
    }

    // ───────────────────────────── Full local workflow ─────────────────────────────

    [Fact]
    public async Task Full_local_workflow_on_the_wukong_layout_after_verification()
    {
        // Before the check: dry run only.
        var unverified = Verifier().GetStatus(Known).EffectiveProfile;
        var installer = Installer();
        var dry = installer.Preview(
            await installer.PrepareAsync(Zip("Cloak.zip", (@"Cloak\Cloak_P.pak", "cloak")), new InstallTargetGame(Installation.Id, GameRoot, "17000001", unverified), CancellationToken.None),
            [], []);
        Assert.True(dry.IsDryRunOnly);
        installer.Cancel(dry.Session, dry);

        // Owner-approved check, then a real install through the normal pipeline.
        Assert.True((await Verifier().RunAsync(Known, CancellationToken.None)).Passed);
        var profile = Verifier().GetStatus(Known).EffectiveProfile;
        Assert.True(profile.IsVerified);
        var target = new InstallTargetGame(Installation.Id, GameRoot, "17000001", profile);

        var session = await installer.PrepareAsync(Zip("Cloak2.zip", (@"Cloak\Cloak_P.pak", "cloak")), target, CancellationToken.None);
        var preview = installer.Preview(session, [], []);
        Assert.False(preview.IsDryRunOnly, string.Join(" ", preview.Decision.Blockers));
        installer.Install(preview, preview.Approval!);
        Assert.Equal("cloak", File.ReadAllText(Full(DeployRoot + @"\Cloak_P.pak")));
        var id = Assert.Single(_mods.ListInstalled(Installation.Id)).ModVersionId;

        // Lifecycle on the verified install.
        var game = new LifecycleGame(Installation.Id, GameRoot, profile);
        async Task Apply(LifecycleAction action)
        {
            var plan = await Lifecycle().PlanAsync(game, action, [id], CancellationToken.None);
            Assert.True(plan.CanApply, string.Join(" ", plan.Blockers));
            Assert.True((await Lifecycle().ApplyAsync(plan, CancellationToken.None)).AllSucceeded);
        }

        await Apply(LifecycleAction.Disable);
        Assert.False(File.Exists(Full(DeployRoot + @"\Cloak_P.pak")));
        await Apply(LifecycleAction.Enable);
        File.WriteAllText(Full(DeployRoot + @"\Cloak_P.pak"), "edited");
        await Apply(LifecycleAction.Repair);
        Assert.Equal("cloak", File.ReadAllText(Full(DeployRoot + @"\Cloak_P.pak")));
        await Apply(LifecycleAction.Uninstall);
        Assert.False(File.Exists(Full(DeployRoot + @"\Cloak_P.pak")));
        Assert.True((await Lifecycle().ApplyAsync(await Lifecycle().PlanUndoAsync(game, CancellationToken.None), CancellationToken.None)).AllSucceeded);
        Assert.Equal("cloak", File.ReadAllText(Full(DeployRoot + @"\Cloak_P.pak")));

        // A game update voids the check: back to dry runs.
        _build.BuildId = "17000002";
        var afterUpdate = Verifier().GetStatus(Known);
        Assert.Equal(VerificationState.Outdated, afterUpdate.State);
        var blocked = await Lifecycle().PlanAsync(new LifecycleGame(Installation.Id, GameRoot, afterUpdate.EffectiveProfile), LifecycleAction.Disable,
            [Assert.Single(_mods.ListInstalled(Installation.Id)).ModVersionId], CancellationToken.None);
        Assert.False(blocked.CanApply);

        Assert.Equal(UnmanagedContent, File.ReadAllText(Full(Unmanaged)));
        Assert.Equal("original game exe", File.ReadAllText(Full(@"b1\Binaries\Win64\b1-Win64-Shipping.exe")));
        Assert.Equal("original game data", File.ReadAllText(Full(@"b1\Content\Paks\pakchunk0-Windows.pak")));
    }

    // ───────────────────────────── Steam build ID ─────────────────────────────

    [Fact]
    public void Steam_build_id_is_read_from_the_app_manifest_two_folders_up()
    {
        var library = Path.Combine(Root, "SteamLibrary");
        var game = Path.Combine(library, "steamapps", "common", "BlackMythWukong");
        Directory.CreateDirectory(game);
        File.WriteAllText(Path.Combine(library, "steamapps", "appmanifest_2358720.acf"),
            "\"AppState\"\n{\n  \"appid\" \"2358720\"\n  \"installdir\" \"BlackMythWukong\"\n  \"buildid\" \"18123456\"\n}\n");

        Assert.Equal("18123456", new SteamBuildReader().ReadBuildId(GameProfiles.BlackMythWukong, game));
        Assert.Null(new SteamBuildReader().ReadBuildId(GameProfiles.BlackMythWukong, GameRoot)); // not a Steam layout
    }

    private sealed class FakeBuildReader : IGameBuildReader
    {
        public string? BuildId { get; set; }

        public string? ReadBuildId(GameProfile profile, string gameRoot) => BuildId;
    }
}
