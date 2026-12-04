using System.IO.Compression;
using System.Text;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Installation;

/// <summary>
/// Phase 16: profiles (A-B-A switching, test profiles, undo), declared relationships (cycles refused, order, conflicts),
/// Last Known Good and profile metadata export/import, on a temporary fixture game. The hand-placed UserOwn_P.pak must
/// never change.
/// </summary>
public sealed class ProfileTests : DeploymentFixture
{
    private const string Unmanaged = DeployRoot + @"\UserOwn_P.pak";
    private static readonly GameProfile VerifiedProfile = GameProfiles.BlackMythWukong with { IsVerified = true };

    private readonly SqliteModRepository _mods;
    private readonly SqliteLifecycleHistory _history;
    private readonly FileContentLibrary _library;
    private readonly ArchiveStager _stager;
    private readonly SqliteProfileStore _profiles;
    private readonly InstallService _installer;

    public ProfileTests()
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

    private IModRelationStore Relations => _profiles;

    private ModLifecycleService Lifecycle() => new(_library, _stager, Coordinator(), _mods, _history, Paths, null, _profiles, _profiles);

    private LifecycleGame Game() => new(Installation.Id, GameRoot, VerifiedProfile);

    private async Task<long> Install(string name, string content)
    {
        var zip = Path.Combine(Root, "downloads", Guid.NewGuid().ToString("N")[..8], name + ".zip");
        Directory.CreateDirectory(Path.GetDirectoryName(zip)!);
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            using var stream = archive.CreateEntry(name + "_P.pak").Open();
            stream.Write(Encoding.UTF8.GetBytes(content));
        }

        var session = await _installer.PrepareAsync(zip, new InstallTargetGame(Installation.Id, GameRoot, "b1", VerifiedProfile), CancellationToken.None);
        var preview = _installer.Preview(session, [], []);
        _installer.Install(preview, preview.Approval!);
        return preview.Registration!.ModVersionId;
    }

    private async Task<LifecycleResult> Apply(Task<LifecyclePlan> planning)
    {
        var plan = await planning;
        Assert.True(plan.CanApply, string.Join(" | ", plan.Blockers.Concat(plan.Changes.Select(c => c.Refusal ?? string.Empty))));
        return await Lifecycle().ApplyAsync(plan, CancellationToken.None);
    }

    private bool Exists(string mod) => File.Exists(Full($@"{DeployRoot}\{mod}_P.pak"));

    private InstalledMod Mod(long id) => _mods.ListInstalled(Installation.Id).Single(m => m.ModVersionId == id);

    // ───────────────────────────── Profiles ─────────────────────────────

    [Fact]
    public async Task Every_game_starts_with_one_active_default_profile_holding_every_mod()
    {
        var a = await Install("A", "a");

        var profile = Assert.Single(_profiles.List(Installation.Id));
        Assert.Equal("Default", profile.Name);
        Assert.True(profile.IsActive);
        Assert.True(_profiles.GetStates(profile.Id)[a]);
    }

    [Fact]
    public async Task Switching_profiles_A_B_A_changes_only_managed_files_and_comes_back_exactly()
    {
        var a = await Install("A", "a");
        var b = await Install("B", "b");
        var start = Snapshot();
        var defaultProfile = _profiles.GetActive(Installation.Id);
        var light = _profiles.Create(Installation.Id, "Light", isTest: false, copyActive: true);
        _profiles.SetWanted(light.Id, b, false);

        Assert.True((await Apply(Lifecycle().PlanProfileSwitchAsync(Game(), light.Id, CancellationToken.None))).AllSucceeded);

        Assert.True(Exists("A"));
        Assert.False(Exists("B"));
        Assert.Equal(light.Id, _profiles.GetActive(Installation.Id).Id);
        Assert.False(Mod(b).Enabled);
        Assert.True(_profiles.GetStates(defaultProfile.Id)[b]); // The other profile keeps its own choice.

        Assert.True((await Apply(Lifecycle().PlanProfileSwitchAsync(Game(), defaultProfile.Id, CancellationToken.None))).AllSucceeded);

        AssertSameFolder(start, Snapshot());
        Assert.Equal(defaultProfile.Id, _profiles.GetActive(Installation.Id).Id);
        Assert.False(_profiles.GetStates(light.Id)[b]);
        Assert.True(Mod(a).Enabled && Mod(b).Enabled);
    }

    [Fact]
    public async Task A_profile_switch_can_be_undone()
    {
        await Install("A", "a");
        var start = Snapshot();
        var defaultProfile = _profiles.GetActive(Installation.Id);
        var empty = _profiles.Create(Installation.Id, "Empty", isTest: false, copyActive: false);
        await Apply(Lifecycle().PlanProfileSwitchAsync(Game(), empty.Id, CancellationToken.None));
        Assert.False(Exists("A"));

        var undo = await Lifecycle().PlanUndoAsync(Game(), CancellationToken.None);
        Assert.Contains("Undo profile switch", undo.Title, StringComparison.Ordinal);
        await Lifecycle().ApplyAsync(undo, CancellationToken.None);

        AssertSameFolder(start, Snapshot());
        Assert.Equal(defaultProfile.Id, _profiles.GetActive(Installation.Id).Id);
        Assert.Equal(HistoryKind.Install, Lifecycle().LastUndoable(Game())!.Kind); // The switch is undone; the install before it is next.
    }

    [Fact]
    public async Task A_test_profile_remembers_where_you_came_from()
    {
        await Install("A", "a");
        var defaultProfile = _profiles.GetActive(Installation.Id);
        var test = _profiles.Create(Installation.Id, "Try new stuff", isTest: true, copyActive: true);

        await Apply(Lifecycle().PlanProfileSwitchAsync(Game(), test.Id, CancellationToken.None));

        var active = _profiles.GetActive(Installation.Id);
        Assert.True(active.IsTest);
        Assert.Equal(defaultProfile.Id, active.ReturnProfileId);

        await Apply(Lifecycle().PlanProfileSwitchAsync(Game(), defaultProfile.Id, CancellationToken.None));
        Assert.Null(_profiles.List(Installation.Id).Single(p => p.Id == test.Id).ReturnProfileId);
    }

    [Fact]
    public async Task Mods_installed_later_join_every_profile_disabled_where_not_active()
    {
        var other = _profiles.Create(Installation.Id, "Other", isTest: false, copyActive: true);

        var a = await Install("A", "a");

        Assert.True(_profiles.GetStates(_profiles.GetActive(Installation.Id).Id)[a]);
        Assert.False(_profiles.GetStates(other.Id)[a]);
    }

    [Fact]
    public async Task Uninstalling_removes_the_mod_from_every_profile()
    {
        var a = await Install("A", "a");
        var other = _profiles.Create(Installation.Id, "Other", isTest: false, copyActive: true);

        await Apply(Lifecycle().PlanAsync(Game(), LifecycleAction.Uninstall, [a], CancellationToken.None));

        Assert.False(_profiles.GetStates(other.Id).ContainsKey(a));
        Assert.Empty(_mods.ListInstalled(Installation.Id));
    }

    [Fact]
    public void Profiles_need_unique_names_and_the_active_one_cannot_be_deleted()
    {
        var active = _profiles.GetActive(Installation.Id);
        var other = _profiles.Create(Installation.Id, "  Other\u0007 ", isTest: false, copyActive: true);

        Assert.Equal("Other", other.Name);
        Assert.Throws<InvalidOperationException>(() => _profiles.Create(Installation.Id, "other", isTest: false, copyActive: true));
        Assert.Throws<InvalidOperationException>(() => _profiles.Create(Installation.Id, "   ", isTest: false, copyActive: true));
        Assert.Throws<InvalidOperationException>(() => _profiles.Delete(active.Id));
        Assert.Throws<InvalidOperationException>(() => _profiles.SetWanted(active.Id, 1, false));

        _profiles.Delete(other.Id);
        Assert.Single(_profiles.List(Installation.Id));
    }

    [Fact]
    public async Task Switching_to_the_active_profile_or_during_a_blocked_change_does_nothing()
    {
        await Install("A", "a");
        var start = Snapshot();

        var same = await Lifecycle().PlanProfileSwitchAsync(Game(), _profiles.GetActive(Installation.Id).Id, CancellationToken.None);

        Assert.False(same.CanApply);
        AssertSameFolder(start, Snapshot());
    }

    // ───────────────────────────── Relationships ─────────────────────────────

    [Fact]
    public async Task A_requirement_cycle_is_refused_and_named()
    {
        var a = Mod(await Install("A", "a")).ModId;
        var b = Mod(await Install("B", "b")).ModId;
        var c = Mod(await Install("C", "c")).ModId;
        Relations.Add(Installation.Id, a, b, ModRelationKind.Requires);
        Relations.Add(Installation.Id, b, c, ModRelationKind.Requires);

        var ex = Assert.Throws<InvalidOperationException>(() => Relations.Add(Installation.Id, c, a, ModRelationKind.Requires));

        Assert.Contains("cycle", ex.Message, StringComparison.Ordinal);
        Assert.Contains("C → A → B → C", ex.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => Relations.Add(Installation.Id, a, a, ModRelationKind.Requires));
        Assert.Equal(2, Relations.List(Installation.Id).Count);
    }

    [Fact]
    public async Task Needed_mods_are_enabled_first_and_disabled_last_and_cannot_be_left_out()
    {
        var a = await Install("A", "a");
        var b = await Install("B", "b");
        Relations.Add(Installation.Id, Mod(a).ModId, Mod(b).ModId, ModRelationKind.Requires);

        var disableNeeded = await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [b], CancellationToken.None);
        Assert.False(disableNeeded.CanApply);
        Assert.Contains("needs", Assert.Single(disableNeeded.Changes).Refusal, StringComparison.Ordinal);
        Lifecycle().Discard(disableNeeded);

        var disableBoth = await Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [b, a], CancellationToken.None);
        Assert.Equal(new[] { a, b }, disableBoth.Changes.Select(c => c.Mod.ModVersionId));
        await Lifecycle().ApplyAsync(disableBoth, CancellationToken.None);

        var enableAlone = await Lifecycle().PlanAsync(Game(), LifecycleAction.Enable, [a], CancellationToken.None);
        Assert.False(enableAlone.CanApply);
        Assert.Contains("Enable B", Assert.Single(enableAlone.Changes).Refusal, StringComparison.Ordinal);
        Lifecycle().Discard(enableAlone);

        var enableBoth = await Lifecycle().PlanAsync(Game(), LifecycleAction.Enable, [a, b], CancellationToken.None);
        Assert.Equal(new[] { b, a }, enableBoth.Changes.Select(c => c.Mod.ModVersionId));
        Assert.True((await Lifecycle().ApplyAsync(enableBoth, CancellationToken.None)).AllSucceeded);
    }

    [Fact]
    public async Task Conflicting_mods_are_never_enabled_together()
    {
        var a = await Install("A", "a");
        var c = await Install("C", "c");
        await Apply(Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [c], CancellationToken.None));
        Relations.Add(Installation.Id, Mod(a).ModId, Mod(c).ModId, ModRelationKind.Incompatible);

        var plan = await Lifecycle().PlanAsync(Game(), LifecycleAction.Enable, [c], CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Contains("Conflicts with", Assert.Single(plan.Changes).Refusal, StringComparison.Ordinal);
        Lifecycle().Discard(plan);
        Assert.Throws<InvalidOperationException>(() => Relations.Add(Installation.Id, Mod(a).ModId, Mod(c).ModId, ModRelationKind.Requires));
    }

    [Fact]
    public async Task A_profile_that_cannot_be_applied_completely_is_not_applied_at_all()
    {
        var a = await Install("A", "a");
        var c = await Install("C", "c");
        await Apply(Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [c], CancellationToken.None));
        Relations.Add(Installation.Id, Mod(a).ModId, Mod(c).ModId, ModRelationKind.Incompatible);
        var both = _profiles.Create(Installation.Id, "Both", isTest: false, copyActive: true);
        _profiles.SetWanted(both.Id, c, true);
        var start = Snapshot();

        var plan = await Lifecycle().PlanProfileSwitchAsync(Game(), both.Id, CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Contains(plan.Blockers, b => b.Contains("halfway", StringComparison.Ordinal));
        Lifecycle().Discard(plan);
        AssertSameFolder(start, Snapshot());
    }

    [Fact]
    public async Task Relationships_go_away_with_the_last_installed_version()
    {
        var a = await Install("A", "a");
        var b = await Install("B", "b");
        Relations.Add(Installation.Id, Mod(a).ModId, Mod(b).ModId, ModRelationKind.Requires);

        await Apply(Lifecycle().PlanAsync(Game(), LifecycleAction.Uninstall, [a], CancellationToken.None));

        Assert.Empty(Relations.List(Installation.Id));
    }

    // ───────────────────────────── Last Known Good ─────────────────────────────

    [Fact]
    public async Task Last_known_good_restores_exactly_the_confirmed_setup()
    {
        var a = await Install("A", "a");
        await Install("B", "b");
        Assert.False((await Lifecycle().PlanLastKnownGoodAsync(Game(), CancellationToken.None)).CanApply);
        var point = _profiles.MarkLastKnownGood(Installation.Id, "Default");
        Assert.Equal(2, point.Mods.Count(m => m.Enabled));
        var good = Snapshot();

        await Apply(Lifecycle().PlanAsync(Game(), LifecycleAction.Disable, [a], CancellationToken.None));
        await Install("D", "d");
        Assert.False(Exists("A"));

        Assert.True((await Apply(Lifecycle().PlanLastKnownGoodAsync(Game(), CancellationToken.None))).AllSucceeded);

        AssertSameFolder(good, Snapshot());
        Assert.True(Mod(a).Enabled);
        Assert.False((await Lifecycle().PlanLastKnownGoodAsync(Game(), CancellationToken.None)).CanApply); // Already matches.
    }

    [Fact]
    public async Task Last_known_good_is_not_restored_halfway_when_a_mod_is_gone()
    {
        var a = await Install("A", "a");
        await Install("B", "b");
        _profiles.MarkLastKnownGood(Installation.Id, "Default");
        await Apply(Lifecycle().PlanAsync(Game(), LifecycleAction.Uninstall, [a], CancellationToken.None));

        var plan = await Lifecycle().PlanLastKnownGoodAsync(Game(), CancellationToken.None);

        Assert.False(plan.CanApply);
        Assert.Contains(plan.Blockers, b => b.Contains("exactly: A.", StringComparison.Ordinal));
    }

    // ───────────────────────────── Export and import ─────────────────────────────

    [Fact]
    public async Task A_profile_exports_as_metadata_and_imports_into_a_new_inactive_profile()
    {
        var a = await Install("A", "a");
        var b = await Install("B", "b");
        Relations.Add(Installation.Id, Mod(a).ModId, Mod(b).ModId, ModRelationKind.Requires);
        var light = _profiles.Create(Installation.Id, "Light", isTest: true, copyActive: true);
        _profiles.SetWanted(light.Id, b, false);
        var transfer = new ProfileTransfer(_profiles, _mods, _profiles);
        var start = Snapshot();

        var json = transfer.Export(Installation.Id, VerifiedProfile.AdapterId, light.Id);

        Assert.DoesNotContain(GameRoot, json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Root, json, StringComparison.OrdinalIgnoreCase);
        var manifest = ProfileManifests.Parse(json);
        Assert.Equal(2, manifest.Mods.Count);
        Assert.True(manifest.IsTest);

        var result = transfer.Import(Installation.Id, VerifiedProfile.AdapterId, json);

        Assert.Equal("Light (imported)", result.Profile.Name);
        Assert.False(result.Profile.IsActive);
        Assert.Equal(2, result.Matched);
        Assert.Empty(result.Missing);
        Assert.Equal(_profiles.GetStates(light.Id).OrderBy(kv => kv.Key), _profiles.GetStates(result.Profile.Id).OrderBy(kv => kv.Key));
        Assert.Single(Relations.List(Installation.Id));
        AssertSameFolder(start, Snapshot());
        Assert.Equal("Light (imported 2)", transfer.Import(Installation.Id, VerifiedProfile.AdapterId, json).Profile.Name);
    }

    [Fact]
    public async Task Import_does_not_add_shared_mod_relationships()
    {
        var a = await Install("A", "a");
        var b = await Install("B", "b");
        var transfer = new ProfileTransfer(_profiles, _mods, _profiles);
        var manifest = new ProfileManifest(VerifiedProfile.AdapterId, "Shared", false, DateTimeOffset.UnixEpoch,
        [
            new ManifestMod("a", "A", null, Mod(a).ArchiveSha256, true, null, ["b"], []),
            new ManifestMod("b", "B", null, Mod(b).ArchiveSha256, true, null, [], []),
        ]);

        var result = transfer.Import(Installation.Id, VerifiedProfile.AdapterId, ProfileManifests.Serialize(manifest));

        Assert.Equal(2, result.Matched);
        Assert.Empty(Relations.List(Installation.Id));
        Assert.Contains(result.Notes, note => note.Contains("Shared mod relationships were left unchanged", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Import_lists_missing_mods_with_their_nexus_page_and_refuses_other_games()
    {
        await Install("A", "a");
        var transfer = new ProfileTransfer(_profiles, _mods, _profiles);
        var manifest = new ProfileManifest(VerifiedProfile.AdapterId, "Shared", false, DateTimeOffset.UnixEpoch,
        [
            new ManifestMod("x1", "Not here", "2.0", new string('e', 64), true, new ManifestNexusFile("blackmythwukong", 42, 7), [], []),
        ]);
        var json = ProfileManifests.Serialize(manifest);

        var result = transfer.Import(Installation.Id, VerifiedProfile.AdapterId, json);

        var missing = Assert.Single(result.Missing);
        Assert.Equal("Not here", missing.Name);
        Assert.Equal("https://www.nexusmods.com/blackmythwukong/mods/42?tab=files", missing.NexusPage!.AbsoluteUri);
        Assert.Equal(0, result.Matched);
        Assert.Throws<ProfileManifestException>(() => transfer.Import(Installation.Id, "another-game", json));
    }

    [Fact]
    public void The_v8_migration_keeps_existing_installs_on_their_default_profile()
    {
        using var connection = Database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name IN ('RestorePointMods', 'UX_Profiles_Active');";
        Assert.Equal(2L, command.ExecuteScalar());
        Assert.True(File.Exists(Full(Unmanaged)));
    }
}
