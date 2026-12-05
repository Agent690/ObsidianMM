using System.IO.Compression;
using System.Text;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Installation;

/// <summary>
/// BUG-031: Maximum security refuses mods that contain code (InstallPolicy), but only the install checked it. Enable,
/// Reinstall, Repair, version switch, Vanilla Mode and undo deployed code under Maximum. (The version switch path gets the same check; it has no test here because a switch needs two versions of one mod linked to Nexus.) Removing code must still work.
/// </summary>
public sealed class MaximumSecurityLifecycleTests : DeploymentFixture
{
    private static readonly GameProfile VerifiedProfile = GameProfiles.BlackMythWukong with { IsVerified = true };

    private readonly SqliteModRepository _mods;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly SqliteProfileStore _profiles;
    private readonly InstallService _installer;

    public MaximumSecurityLifecycleTests()
    {
        _mods = new SqliteModRepository(Database);
        _history = new SqliteLifecycleHistory(Database);
        _library = new FileContentLibrary(Paths);
        _stager = new ArchiveStager(Paths, new NoOpScanner("fixture"));
        _profiles = new SqliteProfileStore(Database);
        _installer = new InstallService(_library, _stager, new UnrealPackageClassifier(), Coordinator(), new ConflictScanner(Store), _mods,
            new SqliteInstallSettingsStore(Database), Paths, _history);
        _mods.CleanupOrphans();
    }

    private LifecycleGame Game(SecurityProfile security) =>
        new(Installation.Id, GameRoot, VerifiedProfile) { FrameworksAllowed = true, Security = security };

    private ModLifecycleService Lifecycle() => new(_library, _stager, Coordinator(), _mods, _history, Paths, null, _profiles, _profiles);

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

    private string Pak(string name) => Zip(name + ".zip", (name + "_P.pak", name));

    /// <summary>Installs under Balanced security, as a user would before switching to Maximum.</summary>
    private async Task<long> Install(string zip)
    {
        var session = await _installer.PrepareAsync(zip, new InstallTargetGame(Installation.Id, GameRoot, "b1", VerifiedProfile) { FrameworksAllowed = true }, CancellationToken.None);
        var preview = _installer.Preview(session, [], []);
        Assert.False(preview.IsDryRunOnly, string.Join(" ", preview.Decision.Blockers));
        _installer.Install(preview, preview.Approval! with { CodeConsent = true });
        return preview.Registration!.ModVersionId;
    }

    private async Task Run(LifecycleGame game, LifecycleAction action, long id)
    {
        var plan = await Lifecycle().PlanAsync(game, action, [id], CancellationToken.None);
        Assert.True(plan.CanApply, string.Join(" ", plan.Blockers.Concat(plan.Changes.Select(c => c.Refusal ?? c.Skip ?? string.Empty))));
        await Lifecycle().ApplyAsync(plan, CancellationToken.None);
    }

    private static void AssertRefusedByMaximum(LifecyclePlan plan)
    {
        var change = Assert.Single(plan.Changes);
        Assert.NotNull(change.Refusal);
        Assert.Contains("Maximum security", change.Refusal, StringComparison.Ordinal);
    }

    private bool Deployed(string relative) => File.Exists(Path.Combine(GameRoot, relative));

    /// <summary>Whether UE4SS's code is in the game folder, wherever the framework root puts it.</summary>
    private bool CodeDeployed() => Directory.EnumerateFiles(GameRoot, "UE4SS.dll", SearchOption.AllDirectories).Any();

    private void DeleteDeployedCode() => File.Delete(Directory.EnumerateFiles(GameRoot, "UE4SS.dll", SearchOption.AllDirectories).Single());

    [Fact]
    public async Task Enabling_a_code_mod_under_Maximum_is_refused_and_deploys_nothing()
    {
        var id = await Install(Ue4ss("3.0.1"));
        await Run(Game(SecurityProfile.Balanced), LifecycleAction.Disable, id);

        var plan = await Lifecycle().PlanAsync(Game(SecurityProfile.Maximum), LifecycleAction.Enable, [id], CancellationToken.None);

        AssertRefusedByMaximum(plan);
        Assert.False(CodeDeployed());
    }

    [Fact]
    public async Task Reinstalling_or_repairing_a_code_mod_under_Maximum_is_refused()
    {
        var id = await Install(Ue4ss("3.0.1"));
        DeleteDeployedCode();

        AssertRefusedByMaximum(await Lifecycle().PlanAsync(Game(SecurityProfile.Maximum), LifecycleAction.Reinstall, [id], CancellationToken.None));
        AssertRefusedByMaximum(await Lifecycle().PlanAsync(Game(SecurityProfile.Maximum), LifecycleAction.Repair, [id], CancellationToken.None));
        Assert.False(CodeDeployed());
    }

    [Fact]
    public async Task Turning_Vanilla_Mode_off_under_Maximum_leaves_code_mods_off_and_puts_other_mods_back()
    {
        var code = await Install(Ue4ss("3.0.1"));
        var pak = await Install(Pak("Cloak"));
        var on = await Lifecycle().PlanVanillaAsync(Game(SecurityProfile.Balanced), true, CancellationToken.None);
        await Lifecycle().ApplyAsync(on, CancellationToken.None);

        var off = await Lifecycle().PlanVanillaAsync(Game(SecurityProfile.Maximum), false, CancellationToken.None);

        var codeChange = Assert.Single(off.Changes, c => c.Mod.ModVersionId == code);
        Assert.Contains("Maximum security", codeChange.Refusal, StringComparison.Ordinal);
        Assert.Null(Assert.Single(off.Changes, c => c.Mod.ModVersionId == pak).Refusal);
    }

    [Fact]
    public async Task Undoing_an_uninstall_under_Maximum_does_not_put_code_back()
    {
        var id = await Install(Ue4ss("3.0.1"));
        await Run(Game(SecurityProfile.Balanced), LifecycleAction.Uninstall, id);
        Assert.False(CodeDeployed());

        var undo = await Lifecycle().PlanUndoAsync(Game(SecurityProfile.Maximum), CancellationToken.None);
        await Lifecycle().ApplyAsync(undo, CancellationToken.None);

        Assert.False(CodeDeployed());
        Assert.DoesNotContain(_mods.ListInstalled(Installation.Id), m => m.Enabled && m.Name.Contains("UE4SS", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Disabling_and_uninstalling_code_still_work_under_Maximum()
    {
        var id = await Install(Ue4ss("3.0.1"));
        Assert.True(CodeDeployed());

        await Run(Game(SecurityProfile.Maximum), LifecycleAction.Disable, id);
        Assert.False(CodeDeployed());

        await Run(Game(SecurityProfile.Maximum), LifecycleAction.Uninstall, id);
        Assert.Empty(_mods.ListInstalled(Installation.Id));
    }

    [Fact]
    public async Task Mods_without_code_are_not_affected_by_Maximum()
    {
        var id = await Install(Pak("Cloak"));
        await Run(Game(SecurityProfile.Balanced), LifecycleAction.Disable, id);

        await Run(Game(SecurityProfile.Maximum), LifecycleAction.Enable, id);

        Assert.True(Deployed(@"b1\Content\Paks\~mods\Cloak_P.pak"));
    }
}
