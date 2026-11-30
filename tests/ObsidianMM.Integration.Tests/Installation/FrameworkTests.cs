using System.IO.Compression;
using System.Text;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Games;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Installation;

/// <summary>
/// Phase 15: frameworks and their mods on a temporary fixture copy of the Wukong layout. Frameworks go next to the game
/// executable, which must never change; installs need the framework folder check and explicit consent; mods that need a
/// framework are installed, enabled and removed in the right order; everything can be disabled, uninstalled and undone.
/// </summary>
public sealed class FrameworkTests : DeploymentFixture
{
    private const string Win64 = @"b1\Binaries\Win64";
    private const string Exe = Win64 + @"\b1-Win64-Shipping.exe";
    private const string ExeContent = "original game exe";
    private static readonly GameProfile VerifiedProfile = GameProfiles.BlackMythWukong with { IsVerified = true };

    private readonly SqliteModRepository _mods;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly SqliteInstallSettingsStore _settings;
    private readonly InstallService _installer;

    public FrameworkTests()
    {
        _mods = new SqliteModRepository(Database);
        _history = new SqliteLifecycleHistory(Database);
        _library = new FileContentLibrary(Paths);
        _stager = new ArchiveStager(Paths, new NoOpScanner("fixture"));
        _settings = new SqliteInstallSettingsStore(Database);
        _installer = new InstallService(_library, _stager, new UnrealPackageClassifier(), Coordinator(), new ConflictScanner(Store), _mods,
            _settings, Paths, _history);
        _mods.CleanupOrphans();
    }

    private InstallTargetGame Target(bool frameworksAllowed = true) =>
        new(Installation.Id, GameRoot, "b1", VerifiedProfile) { FrameworksAllowed = frameworksAllowed };

    private LifecycleGame Game(bool frameworksAllowed = true) =>
        new(Installation.Id, GameRoot, VerifiedProfile) { FrameworksAllowed = frameworksAllowed };

    private ModLifecycleService Lifecycle() => new(_library, _stager, Coordinator(), _mods, _history, Paths);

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

    private string Ue4ss(string version = "3.0") => Zip($"UE4SS-{version}.zip",
        ("dwmapi.dll", "proxy " + version),
        (@"ue4ss/UE4SS.dll", "ue4ss " + version),
        (@"ue4ss/UE4SS-settings.ini", "[General]"),
        (@"ue4ss/Mods/mods.txt", "BPModLoaderMod : 1"));

    private string LuaMod() => Zip("CoolLua.zip",
        (@"CoolLua/Scripts/main.lua", "print('cool')"),
        (@"CoolLua/enabled.txt", ""));

    private async Task<InstallPreview> Preview(string zip, bool frameworksAllowed = true)
    {
        var session = await _installer.PrepareAsync(zip, Target(frameworksAllowed), CancellationToken.None);
        return _installer.Preview(session, [], []);
    }

    private async Task<long> Install(string zip)
    {
        var preview = await Preview(zip);
        Assert.False(preview.IsDryRunOnly, string.Join(" ", preview.Decision.Blockers));
        _installer.Install(preview, preview.Approval! with { CodeConsent = true });
        return preview.Registration!.ModVersionId;
    }

    private async Task<LifecycleResult> Run(LifecycleAction action, params long[] ids)
    {
        var plan = await Lifecycle().PlanAsync(Game(), action, ids, CancellationToken.None);
        Assert.True(plan.CanApply, string.Join(" ", plan.Blockers.Concat(plan.Changes.Select(c => c.Refusal ?? c.Skip ?? string.Empty))));
        return await Lifecycle().ApplyAsync(plan, CancellationToken.None);
    }

    private bool Exists(string relative) => File.Exists(Full(relative));

    private InstalledMod Mod(long id) => _mods.ListInstalled(Installation.Id).Single(m => m.ModVersionId == id);

    // ───────────────────────────── Installing a framework ─────────────────────────────

    [Fact]
    public async Task Ue4ss_installs_next_to_the_executable_and_the_game_files_are_untouched()
    {
        var id = await Install(Ue4ss());

        Assert.Equal("proxy 3.0", File.ReadAllText(Full(Win64 + @"\dwmapi.dll")));
        Assert.Equal("ue4ss 3.0", File.ReadAllText(Full(Win64 + @"\ue4ss\UE4SS.dll")));
        Assert.True(Exists(Win64 + @"\ue4ss\Mods\mods.txt"));
        Assert.Equal(ExeContent, File.ReadAllText(Full(Exe)));
        Assert.True(Mod(id).Enabled);
    }

    [Fact]
    public async Task Installing_code_without_consent_is_refused_and_changes_nothing()
    {
        var before = Snapshot();
        var preview = await Preview(Ue4ss());
        Assert.True(preview.Decision.RequiresCodeConsent);

        Assert.Throws<InvalidOperationException>(() => _installer.Install(preview, preview.Approval!));

        AssertSameFolder(before, Snapshot());
        _installer.Cancel(preview.Session, preview);
    }

    [Fact]
    public async Task Without_the_framework_folder_check_a_framework_is_only_a_dry_run()
    {
        var preview = await Preview(Ue4ss(), frameworksAllowed: false);

        Assert.True(preview.IsDryRunOnly);
        Assert.Contains(preview.Decision.Blockers, b => b.Contains("framework folder check", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Maximum_security_refuses_frameworks()
    {
        _settings.Save(new InstallSettings(InstallMode.SafeInstall, SecurityProfile.Maximum));

        var preview = await Preview(Ue4ss());

        Assert.True(preview.IsDryRunOnly);
        Assert.Contains(preview.Decision.Blockers, b => b.Contains("Maximum security", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_proxy_dll_installed_by_hand_is_never_replaced()
    {
        File.WriteAllText(Full(Win64 + @"\dwmapi.dll"), "installed by hand");

        var preview = await Preview(Ue4ss());

        Assert.True(preview.IsDryRunOnly);
        Assert.Contains(preview.Decision.Blockers, b => b.Contains("dwmapi.dll", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("installed by hand", File.ReadAllText(Full(Win64 + @"\dwmapi.dll")));
    }

    // ───────────────────────────── Mods that need a framework ─────────────────────────────

    [Fact]
    public async Task A_lua_mod_needs_ue4ss_first_then_goes_into_its_mods_folder()
    {
        var blocked = await Preview(LuaMod());
        Assert.True(blocked.IsDryRunOnly);
        Assert.Contains("UE4SS must be installed and enabled first.", blocked.Decision.Blockers);
        _installer.Cancel(blocked.Session, blocked);

        await Install(Ue4ss());
        var mod = await Install(LuaMod());

        Assert.Equal("print('cool')", File.ReadAllText(Full(Win64 + @"\ue4ss\Mods\CoolLua\Scripts\main.lua")));
        Assert.True(Exists(Win64 + @"\ue4ss\Mods\CoolLua\enabled.txt"));
        Assert.True(Mod(mod).Enabled);
    }

    [Fact]
    public async Task A_disabled_framework_does_not_count()
    {
        var framework = await Install(Ue4ss());
        await Run(LifecycleAction.Disable, framework);

        var preview = await Preview(LuaMod());

        Assert.Contains("UE4SS must be installed and enabled first.", preview.Decision.Blockers);
    }

    [Fact]
    public async Task The_framework_cannot_be_disabled_or_uninstalled_while_its_mods_are_enabled()
    {
        var framework = await Install(Ue4ss());
        await Install(LuaMod());

        foreach (var action in new[] { LifecycleAction.Disable, LifecycleAction.Uninstall })
        {
            var plan = await Lifecycle().PlanAsync(Game(), action, [framework], CancellationToken.None);

            Assert.False(plan.CanApply);
            Assert.Contains("CoolLua", Assert.Single(plan.Changes).Refusal, StringComparison.Ordinal);
            Lifecycle().Discard(plan);
        }

        Assert.True(Exists(Win64 + @"\dwmapi.dll"));
    }

    [Fact]
    public async Task Disabling_both_together_removes_the_mod_first_and_enabling_both_puts_the_framework_first()
    {
        var framework = await Install(Ue4ss());
        var mod = await Install(LuaMod());

        var disable = await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [framework, mod], CancellationToken.None);
        Assert.Equal(new[] { mod, framework }, disable.Changes.Select(c => c.Mod.ModVersionId));
        Assert.True((await Lifecycle().ApplyAsync(disable, CancellationToken.None)).AllSucceeded);
        Assert.False(Exists(Win64 + @"\dwmapi.dll"));
        Assert.False(Exists(Win64 + @"\ue4ss\Mods\CoolLua\Scripts\main.lua"));

        var enable = await Lifecycle().PlanAsync(Game(), LifecycleAction.Enable, [mod, framework], CancellationToken.None);
        Assert.Equal(new[] { framework, mod }, enable.Changes.Select(c => c.Mod.ModVersionId));
        Assert.True((await Lifecycle().ApplyAsync(enable, CancellationToken.None)).AllSucceeded);
        Assert.True(Exists(Win64 + @"\dwmapi.dll"));
        Assert.True(Exists(Win64 + @"\ue4ss\Mods\CoolLua\Scripts\main.lua"));
    }

    [Fact]
    public async Task Enabling_a_mod_alone_while_its_framework_is_disabled_is_refused()
    {
        var framework = await Install(Ue4ss());
        var mod = await Install(LuaMod());
        await Run(LifecycleAction.Disable, mod);
        await Run(LifecycleAction.Disable, framework);

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Enable, [mod], CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Contains("Enable UE4SS first", Assert.Single(plan.Changes).Refusal, StringComparison.Ordinal);
        Lifecycle().Discard(plan);
    }

    [Fact]
    public async Task Vanilla_mode_takes_frameworks_out_and_puts_everything_back_in_order()
    {
        await Install(Ue4ss());
        await Install(LuaMod());
        var before = Snapshot();

        var on = await Lifecycle().PlanVanillaAsync(Game(), true, CancellationToken.None);
        Assert.True((await Lifecycle().ApplyAsync(on, CancellationToken.None)).AllSucceeded);
        Assert.False(Exists(Win64 + @"\dwmapi.dll"));
        Assert.Equal(ExeContent, File.ReadAllText(Full(Exe)));

        var off = await Lifecycle().PlanVanillaAsync(Game(), false, CancellationToken.None);
        Assert.True((await Lifecycle().ApplyAsync(off, CancellationToken.None)).AllSucceeded);
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public async Task Uninstalling_a_framework_removes_only_its_own_files_and_undo_puts_it_back()
    {
        var before = Snapshot();
        var framework = await Install(Ue4ss());
        var installed = Snapshot();

        await Run(LifecycleAction.Uninstall, framework);
        AssertSameFolder(before, Snapshot());

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        Assert.True((await Lifecycle().ApplyAsync(undo, CancellationToken.None)).AllSucceeded);
        AssertSameFolder(installed, Snapshot());
    }

    [Fact]
    public async Task Code_cannot_be_enabled_again_after_the_folder_check_is_gone()
    {
        var framework = await Install(Ue4ss());
        await Run(LifecycleAction.Disable, framework);

        var plan = await Lifecycle().PlanAsync(Game(frameworksAllowed: false), LifecycleAction.Enable, [framework], CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Contains("framework folder check", Assert.Single(plan.Changes).Refusal, StringComparison.Ordinal);

        // Removing code never needs the check.
        var uninstall = await Lifecycle().PlanAsync(Game(frameworksAllowed: false), LifecycleAction.Uninstall, [framework], CancellationToken.None);
        Assert.True(uninstall.CanApply);
        Lifecycle().Discard(uninstall);
    }

    [Fact]
    public async Task CSharpLoader_and_a_csharp_mod_install_into_their_own_folders()
    {
        await Install(Zip("CSharpLoader.zip",
            ("version.dll", "proxy"),
            (@"CSharpLoader/CSharpManager.bin", "manager"),
            (@"CSharpLoader/CSharpModBase.dll", "base")));
        await Install(Zip("Map.zip",
            (@"b1/Binaries/Win64/CSharpLoader/Mods/BlackMythMap/BlackMythMap.dll", "map"),
            (@"b1/Binaries/Win64/CSharpLoader/Mods/BlackMythMap/readme.txt", "inside the mod folder")));

        Assert.Equal("proxy", File.ReadAllText(Full(Win64 + @"\version.dll")));
        Assert.Equal("map", File.ReadAllText(Full(Win64 + @"\CSharpLoader\Mods\BlackMythMap\BlackMythMap.dll")));
        Assert.Equal(ExeContent, File.ReadAllText(Full(Exe)));
    }

    [Fact]
    public async Task Ue4ss_and_CSharpLoader_can_be_installed_side_by_side()
    {
        await Install(Ue4ss());
        await Install(Zip("CSharpLoader.zip", ("version.dll", "proxy"), (@"CSharpLoader/CSharpManager.bin", "manager")));

        Assert.True(Exists(Win64 + @"\dwmapi.dll"));
        Assert.True(Exists(Win64 + @"\version.dll"));
    }

    // ───────────────────────────── The framework folder check ─────────────────────────────

    [Fact]
    public async Task The_verification_check_covers_the_framework_folder_and_changes_nothing()
    {
        var store = new SqliteGameVerificationStore(Database);
        var verifier = new GameVerificationService(Coordinator(), _library, _mods, store, Probe, new FakeBuildReader { BuildId = "17000001" }, Paths,
            GameProfiles.Find, _ => long.MaxValue);
        var known = new KnownInstallation(Installation.Id, GameProfiles.BlackMythWukong.AdapterId, GameRoot, DetectionSource.Steam, "17000001");
        var before = Snapshot();

        Assert.False(verifier.GetStatus(known).AllowsFrameworks);
        Assert.Contains(verifier.Preview(known).Lines, l => l.Contains(Win64, StringComparison.Ordinal));
        var report = await verifier.RunAsync(known, CancellationToken.None);

        Assert.True(report.Passed, string.Join(" | ", report.Steps.Select(s => $"{s.Name}: {s.Detail}")));
        Assert.Contains(report.Steps, s => s.Name == "Framework folder" && s.Passed);
        Assert.True(verifier.GetStatus(known).AllowsFrameworks);
        AssertSameFolder(before, Snapshot());
        Assert.Empty(_mods.ListInstalled(Installation.Id));
    }

    [Fact]
    public void An_older_check_without_the_framework_folder_does_not_allow_frameworks()
    {
        var store = new SqliteGameVerificationStore(Database);
        var verifier = new GameVerificationService(Coordinator(), _library, _mods, store, Probe, new FakeBuildReader { BuildId = "17000001" }, Paths,
            GameProfiles.Find, _ => long.MaxValue);
        var known = new KnownInstallation(Installation.Id, GameProfiles.BlackMythWukong.AdapterId, GameRoot, DetectionSource.Steam, "17000001");
        var fingerprint = GameVerificationService.Fingerprint(GameProfiles.BlackMythWukong, GameRoot, "17000001")!;
        store.Record(Installation.Id, GameProfiles.BlackMythWukong.AdapterId, fingerprint, "17000001", Root);

        var status = verifier.GetStatus(known);

        Assert.True(status.AllowsChanges);
        Assert.False(status.AllowsFrameworks);
    }

    private sealed class FakeBuildReader : IGameBuildReader
    {
        public string? BuildId { get; init; }

        public string? ReadBuildId(GameProfile profile, string gameRoot) => BuildId;
    }
}
