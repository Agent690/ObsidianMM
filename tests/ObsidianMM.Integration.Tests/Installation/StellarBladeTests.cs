using System.IO.Compression;
using System.Text;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Games.Steam;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Games;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;
using ObsidianMM.Integration.Tests.Games;

namespace ObsidianMM.Integration.Tests.Installation;

/// <summary>
/// Phase 18: the second adapter, Stellar Blade, on fixture layouts only. Detection, validation, classification, the per-build
/// check and the full local workflow go through the same code as Wukong; nothing here may touch the Wukong layout that the
/// shared fixture also creates.
/// </summary>
public sealed class StellarBladeTests : DeploymentFixture
{
    private const string SbMods = @"SB\Content\Paks\~mods";
    private const string Unmanaged = SbMods + @"\UserOwn_SB_P.pak";
    private const string UnmanagedContent = "placed by hand in Stellar Blade";

    private static readonly GameProfile Sb = GameProfiles.StellarBlade;

    private readonly SqliteModRepository _mods;
    private readonly SqliteGameVerificationStore _store;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly FakeBuildReader _build = new() { BuildId = "21000001" };

    public StellarBladeTests()
    {
        GameFixture.CreateStellarBladeFiles(GameRoot);
        File.WriteAllText(Full(@"SB\Binaries\Win64\SB-Win64-Shipping.exe"), "original stellar blade exe");
        File.WriteAllText(Full(@"SB\Content\Paks\pakchunk0-Windows.pak"), "original stellar blade data");
        Directory.CreateDirectory(Full(SbMods));
        File.WriteAllText(Full(Unmanaged), UnmanagedContent);

        _mods = new SqliteModRepository(Database);
        _store = new SqliteGameVerificationStore(Database);
        _history = new SqliteLifecycleHistory(Database);
        _library = new FileContentLibrary(Paths);
        _stager = new ArchiveStager(Paths, new NoOpScanner("fixture"));
        _mods.CleanupOrphans();
    }

    private KnownInstallation Known => new(Installation.Id, Sb.AdapterId, GameRoot, DetectionSource.Steam, "21000001");

    private GameVerificationService Verifier() => new(
        Coordinator(), _library, _mods, _store, Probe, _build, Paths, GameProfiles.Find, _ => long.MaxValue);

    private InstallService Installer(IProviderLinkStore? links = null) => new(_library, _stager, new UnrealPackageClassifier(), Coordinator(),
        new ConflictScanner(Store), _mods, new SqliteInstallSettingsStore(Database), Paths, _history, links);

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

    // ───────────────────────────── Profile ─────────────────────────────

    [Fact]
    public void Profile_is_bundled_unverified_and_does_not_overlap_wukong()
    {
        Assert.Contains(Sb, GameProfiles.All);
        Assert.False(Sb.IsVerified);
        Assert.Same(Sb, GameProfiles.Find("stellar-blade"));
        Assert.Same(Sb, GameProfiles.FindByNexusDomain("StellarBlade"));
        Assert.Equal(3489700, Sb.SteamAppId);
        Assert.Empty(Sb.Frameworks);

        // Every bundled profile has its own id, store ids, Nexus domain and required files, so one folder can match one game only.
        Assert.Equal(GameProfiles.All.Count, GameProfiles.All.Select(p => p.AdapterId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(GameProfiles.All.Count, GameProfiles.All.Select(p => p.SteamAppId).Distinct().Count());
        Assert.Equal(GameProfiles.All.Count, GameProfiles.All.Select(p => p.NexusDomain).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Empty(Sb.RequiredFiles.Intersect(GameProfiles.BlackMythWukong.RequiredFiles, StringComparer.OrdinalIgnoreCase));
        Assert.StartsWith(@"SB\", Sb.ModsRelativePath, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_locations_resolve_under_local_appdata_only()
    {
        var roots = SaveRoots.Resolve(Sb, GameRoot, Path.Combine(Root, "LocalAppData"));

        Assert.Equal(new[] { "appdata", "appdata-alt" }, roots.Select(r => r.Key));
        Assert.Equal(Path.Combine(Root, "LocalAppData", "SB", "Saved", "SaveGames"), roots[0].Path);
        Assert.Equal(Path.Combine(Root, "LocalAppData", "StellarBlade", "Saved", "SaveGames"), roots[1].Path);
        Assert.All(roots, r => Assert.False(r.Path.StartsWith(GameRoot, StringComparison.OrdinalIgnoreCase)));
    }

    // ───────────────────────────── Detection and validation ─────────────────────────────

    [Fact]
    public void Steam_and_epic_installs_are_detected_next_to_wukong_without_mixing_them_up()
    {
        using var fx = new GameFixture();
        var wukong = fx.AddSteamLibrary("SteamLibrary");
        var steamSb = fx.AddSteamStellarBlade("SteamLibrary", buildId: "777");
        fx.WriteLibraryFolders(Path.Combine(fx.Root, "SteamLibrary"));
        var epicSb = fx.AddEpicInstall("StellarBlade", displayName: "Stellar Blade\u2122", createFiles: GameFixture.CreateStellarBladeFiles);

        var result = fx.CreateScanner().Scan(GameProfiles.All, []);

        var sb = result.NewCandidates.Where(c => c.AdapterId == Sb.AdapterId).ToList();
        Assert.Equal(new[] { epicSb, steamSb }.Order(StringComparer.OrdinalIgnoreCase), sb.Select(c => c.RootPath).Order(StringComparer.OrdinalIgnoreCase));
        Assert.All(sb, c => Assert.True(c.Validation.IsValid, string.Join(" ", c.Validation.Problems)));
        Assert.Equal("777", sb.Single(c => c.RootPath == steamSb).BuildId);
        Assert.Equal(wukong, Assert.Single(result.NewCandidates, c => c.AdapterId == GameProfiles.BlackMythWukong.AdapterId).RootPath);
        Assert.Contains(Sb.AdapterId, result.AmbiguousAdapters); // two Stellar Blade installs: nothing is chosen for it
    }

    [Fact]
    public void A_stellar_blade_folder_is_not_a_wukong_folder_and_the_reverse()
    {
        var sbRoot = GameFixture.CreateStellarBladeFiles(Path.Combine(Root, "OnlySB"));
        var wukongRoot = GameFixture.CreateGameFiles(Path.Combine(Root, "OnlyWukong"));

        Assert.True(InstallValidator.Validate(Sb, sbRoot).IsValid);
        Assert.False(InstallValidator.Validate(GameProfiles.BlackMythWukong, sbRoot).IsValid);
        Assert.False(InstallValidator.Validate(Sb, wukongRoot).IsValid);
        Assert.Equal(sbRoot, InstallValidator.Validate(Sb, Path.Combine(sbRoot, "SB", "Binaries")).SuggestedRoot);
    }

    [Fact]
    public void Steam_build_id_is_read_from_the_stellar_blade_manifest()
    {
        using var fx = new GameFixture();
        var game = fx.AddSteamStellarBlade("Lib", buildId: "19000123");

        Assert.Equal("19000123", new SteamBuildReader().ReadBuildId(Sb, game));
        Assert.Null(new SteamBuildReader().ReadBuildId(GameProfiles.BlackMythWukong, game));
    }

    // ───────────────────────────── Classification ─────────────────────────────

    private static ClassificationResult Classify(params string[] paths) => new UnrealPackageClassifier().Classify(new StagingResult(
        "id", @"C:\staging\id", ArchiveFormat.Zip,
        paths.Select((p, i) => new StagedFile(p, 100 + i, Convert.ToHexStringLower(BitConverter.GetBytes(i)).PadRight(64, '0'),
            FileTypePolicy.Classify(p))).ToList(),
        [], ScanReport.NotChecked("test")), Sb);

    [Theory]
    [InlineData(@"Cool_P.pak", SbMods + @"\Cool_P.pak")]
    [InlineData(@"Cool\SB\Content\Paks\~mods\Cool_P.pak", SbMods + @"\Cool_P.pak")]
    [InlineData(@"~mods\Sub\Cool_P.pak", SbMods + @"\Sub\Cool_P.pak")]
    public void Paks_go_into_the_stellar_blade_mods_folder(string inArchive, string expected)
    {
        var c = Classify(inArchive);

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal(expected, Assert.Single(c.Files).TargetRelativePath);
        Assert.Equal(Sb.AdapterId, c.AdapterId);
    }

    [Fact]
    public void Iostore_sets_and_option_folders_work_with_the_sb_project_folder()
    {
        var io = Classify(@"Mod\Suit_P.pak", @"Mod\Suit_P.utoc", @"Mod\Suit_P.ucas");
        Assert.Equal(PackageKind.IoStoreMod, io.Kind);
        Assert.All(io.Files, f => Assert.StartsWith(SbMods + @"\", f.TargetRelativePath, StringComparison.Ordinal));

        var options = Classify(@"OptionA\SB\Content\Paks\~mods\X_P.pak", @"OptionB\SB\Content\Paks\~mods\X_P.pak");
        Assert.Equal(new[] { "OptionA", "OptionB" }, options.Variants.Select(v => v.Name));
    }

    [Fact]
    public void Paks_for_the_main_folder_go_into_mods_with_a_warning()
    {
        var c = Classify(@"Mod\SB\Content\Paks\Cool_P.pak");

        Assert.Equal(SbMods + @"\Cool_P.pak", Assert.Single(c.Files).TargetRelativePath);
        Assert.Contains(c.Warnings, w => w.Contains("main Paks folder", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(@"SB\Content\Paks\LogicMods\Pet.pak")]
    [InlineData(@"SB\Binaries\Win64\ue4ss\Mods\Cheat\Scripts\main.lua")]
    [InlineData(@"SB\Binaries\Win64\dwmapi.dll")]
    public void Scripts_blueprints_and_native_code_are_refused_because_no_framework_is_offered(string path)
    {
        var c = Classify(path);

        Assert.False(c.CanInstall);
        Assert.Empty(c.Files);
    }

    // ───────────────────────────── Per-build check and full workflow ─────────────────────────────

    [Fact]
    public async Task Check_passes_on_the_stellar_blade_layout_without_a_framework_step_and_leaves_both_games_unchanged()
    {
        var before = Snapshot();

        Assert.Equal(VerificationState.NotVerified, Verifier().GetStatus(Known).State);
        var report = await Verifier().RunAsync(Known, CancellationToken.None);

        Assert.True(report.Passed, string.Join(" | ", report.Steps.Select(s => $"{s.Name}: {s.Detail}")));
        Assert.DoesNotContain(report.Steps, s => s.Name == "Framework folder");
        Assert.False(Verifier().GetStatus(Known).AllowsFrameworks);
        Assert.Equal(UnmanagedContent, File.ReadAllText(Path.Combine(report.Record!.BackupPath, "files", "UserOwn_SB_P.pak")));
        AssertSameFolder(before, Snapshot());
        Assert.False(GameProfiles.StellarBlade.IsVerified);
    }

    [Fact]
    public async Task Missing_stellar_blade_executable_fails_the_check()
    {
        File.Delete(Full(@"SB\Binaries\Win64\SB-Win64-Shipping.exe"));

        var report = await Verifier().RunAsync(Known, CancellationToken.None);

        Assert.False(report.Passed);
        Assert.Equal("Game files", Assert.Single(report.Steps).Name);
    }

    [Fact]
    public async Task Full_local_workflow_on_the_stellar_blade_layout_after_verification()
    {
        var installer = Installer();
        var unverified = Verifier().GetStatus(Known).EffectiveProfile;
        var dry = installer.Preview(await installer.PrepareAsync(Zip("Suit.zip", (@"Suit\Suit_P.pak", "suit")),
            new InstallTargetGame(Installation.Id, GameRoot, "21000001", unverified), CancellationToken.None), [], []);
        Assert.True(dry.IsDryRunOnly);
        installer.Cancel(dry.Session, dry);
        Assert.False(File.Exists(Full(SbMods + @"\Suit_P.pak")));

        Assert.True((await Verifier().RunAsync(Known, CancellationToken.None)).Passed);
        var profile = Verifier().GetStatus(Known).EffectiveProfile;
        var target = new InstallTargetGame(Installation.Id, GameRoot, "21000001", profile);
        var preview = installer.Preview(await installer.PrepareAsync(Zip("Suit2.zip", (@"Suit\Suit_P.pak", "suit")), target, CancellationToken.None), [], []);
        Assert.False(preview.IsDryRunOnly, string.Join(" ", preview.Decision.Blockers));
        installer.Install(preview, preview.Approval!);
        Assert.Equal("suit", File.ReadAllText(Full(SbMods + @"\Suit_P.pak")));
        Assert.DoesNotContain(Directory.EnumerateFiles(Full(DeployRoot)), f => f.EndsWith("Suit_P.pak", StringComparison.OrdinalIgnoreCase)); // not in Wukong's folder
        var id = Assert.Single(_mods.ListInstalled(Installation.Id)).ModVersionId;

        var game = new LifecycleGame(Installation.Id, GameRoot, profile);
        async Task Apply(LifecycleAction action)
        {
            var plan = await Lifecycle().PlanAsync(game, action, [id], CancellationToken.None);
            Assert.True(plan.CanApply, string.Join(" ", plan.Blockers));
            Assert.True((await Lifecycle().ApplyAsync(plan, CancellationToken.None)).AllSucceeded);
        }

        await Apply(LifecycleAction.Disable);
        Assert.False(File.Exists(Full(SbMods + @"\Suit_P.pak")));
        await Apply(LifecycleAction.Enable);
        File.WriteAllText(Full(SbMods + @"\Suit_P.pak"), "edited");
        await Apply(LifecycleAction.Repair);
        Assert.Equal("suit", File.ReadAllText(Full(SbMods + @"\Suit_P.pak")));
        await Apply(LifecycleAction.Uninstall);
        Assert.False(File.Exists(Full(SbMods + @"\Suit_P.pak")));
        Assert.True((await Lifecycle().ApplyAsync(await Lifecycle().PlanUndoAsync(game, CancellationToken.None), CancellationToken.None)).AllSucceeded);
        Assert.Equal("suit", File.ReadAllText(Full(SbMods + @"\Suit_P.pak")));

        // A game update voids the check.
        _build.BuildId = "21000002";
        var after = Verifier().GetStatus(Known);
        Assert.Equal(VerificationState.Outdated, after.State);
        var blocked = await Lifecycle().PlanAsync(new LifecycleGame(Installation.Id, GameRoot, after.EffectiveProfile), LifecycleAction.Disable, [id], CancellationToken.None);
        Assert.False(blocked.CanApply);

        Assert.Equal(UnmanagedContent, File.ReadAllText(Full(Unmanaged)));
        Assert.Equal("original stellar blade exe", File.ReadAllText(Full(@"SB\Binaries\Win64\SB-Win64-Shipping.exe")));
        Assert.Equal("original stellar blade data", File.ReadAllText(Full(@"SB\Content\Paks\pakchunk0-Windows.pak")));
        Assert.Equal("installed by hand, not by ObsidianMM", File.ReadAllText(Full(DeployRoot + @"\UserOwn_P.pak"))); // Wukong's folder untouched
    }

    [Fact]
    public async Task A_nexus_file_for_wukong_is_refused_for_stellar_blade_and_the_right_game_is_allowed()
    {
        Assert.True((await Verifier().RunAsync(Known, CancellationToken.None)).Passed);
        var target = new InstallTargetGame(Installation.Id, GameRoot, "21000001", Verifier().GetStatus(Known).EffectiveProfile);
        var archive = Zip("FromNexus.zip", (@"Mod\Thing_P.pak", "thing"));

        var wrong = Installer(new FixedLinks("blackmythwukong"));
        var refused = wrong.Preview(await wrong.PrepareAsync(archive, target, CancellationToken.None), [], []);
        Assert.False(refused.Decision.Allowed);
        Assert.Contains(refused.Decision.Blockers, b => b.Contains("another game (\"blackmythwukong\")", StringComparison.Ordinal)
            && b.Contains("Stellar Blade", StringComparison.Ordinal));
        Assert.True(refused.IsDryRunOnly);
        wrong.Cancel(refused.Session, refused);

        var right = Installer(new FixedLinks("stellarblade"));
        var allowed = right.Preview(await right.PrepareAsync(archive, target, CancellationToken.None), [], []);
        Assert.DoesNotContain(allowed.Decision.Blockers, b => b.Contains("another game", StringComparison.Ordinal));
        right.Cancel(allowed.Session, allowed);
        Assert.False(File.Exists(Full(SbMods + @"\Thing_P.pak")));
    }

    [Fact]
    public void The_chosen_game_is_stored_and_can_be_cleared()
    {
        var store = new SqliteActiveGameStore(Database);
        Assert.Null(store.ActiveInstallationId);

        store.ActiveInstallationId = Installation.Id;
        Assert.Equal(Installation.Id, new SqliteActiveGameStore(Database).ActiveInstallationId);

        store.ActiveInstallationId = null;
        Assert.Null(store.ActiveInstallationId);
    }

    private sealed class FakeBuildReader : IGameBuildReader
    {
        public string? BuildId { get; set; }

        public string? ReadBuildId(GameProfile profile, string gameRoot) => BuildId;
    }

    /// <summary>Says every archive came from the given Nexus game domain.</summary>
    private sealed class FixedLinks(string domain) : IProviderLinkStore
    {
        public (ProviderFileRef File, string? VersionLabel)? ForArchive(string archiveSha256) => (new ProviderFileRef(ProviderFileRef.Nexus, domain, 7, 70), "1.0");

        public void Link(long modVersionId, ProviderFileRef file, string? versionLabel)
        {
        }

        public ProviderFileRef? ForVersion(long modVersionId) => null;

        public IReadOnlyList<LinkedVersion> ListLinked(long installationId) => [];

        public void SetPinned(long modVersionId, bool pinned)
        {
        }
    }
}
