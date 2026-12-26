using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Storage;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// Obsidian Glass V2, U05: one Safety Confirmation for install, update, uninstall, profile switch and restore. It says what
/// changes, what was checked and what is backed up first; a refused change says what happened, what it means and what to
/// do. It only describes the plan the services already made: it decides nothing.
/// </summary>
public class SafetyConfirmationTests
{
    private static readonly LifecycleGame Game = new(5, @"C:\Games\Fixture", GameProfiles.BlackMythWukong);

    private static InstalledMod Mod(long id, string name = "Cloak") => new(id, id, name, new string('a', 64), $"{name}.zip", true, 1);

    private static PlannedStep Step(int seq, StepAction action) => new(seq, action, $@"b1\Content\Paks\~mods\File{seq}.pak", null, null, null, seq);

    private static DeploymentPlan Plan(PlanKind kind, params StepAction[] actions) =>
        new(5, Game.GameRoot, @"b1\Content\Paks\~mods", kind, actions.Select((a, i) => Step(i + 1, a)).ToList(), "hash");

    private static LifecyclePlan Lifecycle(string title, IReadOnlyList<ModChange> changes, IReadOnlyList<string>? blockers = null) =>
        new(Game, title, changes, blockers ?? [], null, null, null, []);

    private static ModChange Change(InstalledMod mod, LifecycleAction action, DeploymentPlan? plan, string? refusal = null) =>
        new(mod, action, plan, null, refusal, null, []);

    [Fact]
    public void An_uninstall_says_what_is_removed_and_backed_up_first()
    {
        var plan = Lifecycle("Uninstall Cloak", [Change(Mod(1), LifecycleAction.Uninstall, Plan(PlanKind.Uninstall, StepAction.Remove, StepAction.Remove, StepAction.RemoveOwner))]);

        var confirmation = SafetyConfirmation.ForLifecycle(plan);

        Assert.Equal("Uninstall Cloak", confirmation.Title);
        Assert.Equal("Game files: 0 added, 2 removed, 0 repaired. 1 shared file only changes owner.", confirmation.Changes);
        Assert.Equal("Checked against the game folder. Each file is checked again right before it changes.", confirmation.Checks);
        Assert.Equal("Backs up 2 files first, so the change can be undone.", confirmation.Backup);
        Assert.True(confirmation.CanConfirm);
        Assert.Null(confirmation.Refusal);
    }

    private static UninstalledSnapshot Snapshot(string name, bool wasEnabled, int files) =>
        new(name, new StoredArchive(new string('b', 64), 10, $"archives/{name}.zip"), $"{name}.zip",
            Enumerable.Range(1, files).Select(i => new ModFileRecord(i, $@"b1\Content\Paks\~mods\{name}{i}.pak", new string('c', 64), 1)).ToList(),
            wasEnabled);

    [Fact]
    public void Undoing_the_uninstall_of_an_enabled_mod_counts_the_files_it_puts_back()
    {
        // BUG-048: seen on the owner's PC. The plan listed "Add b1\Content\Paks\~mods\No-Intro_P.pak" but the summary said
        // "No game files change.", because the files of a restored mod were not counted.
        var plan = new LifecyclePlan(Game, "Undo uninstall", [], [], null, 7, null, [Snapshot("NoIntro", wasEnabled: true, files: 1)]);

        var confirmation = SafetyConfirmation.ForLifecycle(plan);

        Assert.Equal("Game files: 1 added, 0 removed, 0 repaired. Puts back 1 uninstalled mod.", confirmation.Changes);
        Assert.Equal("Nothing is overwritten or removed, so there is nothing to back up.", confirmation.Backup);
        Assert.True(confirmation.CanConfirm);
    }

    [Fact]
    public void Undoing_the_uninstall_of_a_disabled_mod_changes_no_game_files()
    {
        var plan = new LifecyclePlan(Game, "Undo uninstall", [], [], null, 7, null, [Snapshot("Quiet", wasEnabled: false, files: 3)]);

        var confirmation = SafetyConfirmation.ForLifecycle(plan);

        Assert.Equal("No game files change. Puts back 1 uninstalled mod.", confirmation.Changes);
    }

    [Fact]
    public void An_install_that_overwrites_nothing_has_nothing_to_back_up()
    {
        var confirmation = SafetyConfirmation.ForInstall("Install Cloak", Plan(PlanKind.Install, StepAction.Add, StepAction.Add, StepAction.Add),
            registersOnly: false, blockers: [], dryRunOnly: false);

        Assert.Equal("Game files: 3 added, 0 removed, 0 repaired.", confirmation.Changes);
        Assert.Equal("Nothing is overwritten or removed, so there is nothing to back up.", confirmation.Backup);
        Assert.True(confirmation.CanConfirm);
    }

    [Fact]
    public void An_update_only_registers_the_new_version()
    {
        var confirmation = SafetyConfirmation.ForInstall("Update Cloak", plan: null, registersOnly: true, blockers: [], dryRunOnly: false);

        Assert.Equal("Registers the new version. The game folder doesn't change until you switch to it.", confirmation.Changes);
        Assert.True(confirmation.CanConfirm);
    }

    [Fact]
    public void A_profile_switch_names_the_profile_that_becomes_active()
    {
        var plan = Lifecycle("Switch profile", [Change(Mod(1), LifecycleAction.Disable, Plan(PlanKind.Uninstall, StepAction.Remove))]) with
        {
            ProfileSwitch = new ProfileSwitchInfo(1, 2, "Light", new Dictionary<long, bool>(), null),
        };

        var confirmation = SafetyConfirmation.ForLifecycle(plan);

        Assert.Equal("Game files: 0 added, 1 removed, 0 repaired. Then \"Light\" becomes the active profile.", confirmation.Changes);
        Assert.True(confirmation.CanConfirm);
    }

    [Fact]
    public void A_blocked_change_says_what_happened_what_it_means_and_what_to_do()
    {
        var plan = Lifecycle("Uninstall Cloak", [Change(Mod(1), LifecycleAction.Uninstall, Plan(PlanKind.Uninstall, StepAction.Remove))],
            ["The game is running. Close it first.", "Another problem."]);

        var confirmation = SafetyConfirmation.ForLifecycle(plan);

        Assert.False(confirmation.CanConfirm);
        Assert.Equal("Blocked: 2 problems found.", confirmation.Checks);
        Assert.NotNull(confirmation.Refusal);
        Assert.Equal("The game is running. Close it first. (1 more below)", confirmation.Refusal!.Cause);
        Assert.Equal("Nothing has changed. The game folder is as it was.", confirmation.Refusal.Consequence);
        Assert.Equal("Fix what the plan lists, then prepare the change again.", confirmation.Refusal.Fix);
    }

    [Fact]
    public void A_change_where_every_mod_is_left_alone_is_refused_with_its_reason()
    {
        var plan = Lifecycle("Enable Cloak", [Change(Mod(1), LifecycleAction.Enable, null, refusal: "Its archive is missing from the library.")]);

        var confirmation = SafetyConfirmation.ForLifecycle(plan);

        Assert.False(confirmation.CanConfirm);
        Assert.Equal("No game files change. 1 mod is left alone.", confirmation.Changes);
        Assert.Equal("None of these mods can be changed now.", confirmation.Refusal!.Cause);
        Assert.Equal("See the reason next to each mod below.", confirmation.Refusal.Fix);
    }

    [Fact]
    public void A_dry_run_install_is_refused_and_says_nothing_was_installed()
    {
        var confirmation = SafetyConfirmation.ForInstall("Install Cloak", null, registersOnly: false,
            blockers: ["This game isn't verified on this PC yet."], dryRunOnly: true);

        Assert.False(confirmation.CanConfirm);
        Assert.Equal("This game isn't verified on this PC yet.", confirmation.Refusal!.Cause);
        Assert.Equal("Nothing was installed. The game folder is unchanged.", confirmation.Refusal.Consequence);
        Assert.Equal("Fix what the preview lists, then preview the install again.", confirmation.Refusal.Fix);
    }

    [Fact]
    public void A_restore_says_which_saves_change_and_that_the_current_saves_are_kept_first()
    {
        var confirmation = SafetyConfirmation.ForRestore("Restore \"Before boss\"?", replaced: 3, added: 1, removed: 0, problems: []);

        Assert.Equal("Save files: 3 replaced, 1 added, 0 removed.", confirmation.Changes);
        Assert.Equal("If current saves exist, they are copied to a new snapshot before files change.", confirmation.Backup);
        Assert.True(confirmation.CanConfirm);
    }

    [Fact]
    public void Recovery_uses_the_existing_snapshot_even_with_no_remaining_file_changes()
    {
        var confirmation = SafetyConfirmation.ForRestore("Recover saves", 0, 0, 0, [], resolvesPendingRestore: true);

        Assert.True(confirmation.CanConfirm);
        Assert.Contains("existing pre-restore snapshot", confirmation.Backup, StringComparison.Ordinal);
        Assert.Contains("partly restored saves are not backed up", confirmation.Backup, StringComparison.Ordinal);
    }

    [Fact]
    public void An_ordinary_restore_that_changes_nothing_is_not_confirmable()
    {
        var confirmation = SafetyConfirmation.ForRestore("Restore saves", 0, 0, 0, []);

        Assert.False(confirmation.CanConfirm);
        Assert.Equal("The current saves already match this snapshot.", confirmation.Backup);
    }

    [Fact]
    public void A_restore_with_problems_is_refused_and_leaves_the_saves_alone()
    {
        var confirmation = SafetyConfirmation.ForRestore("Restore \"Before boss\"?", 1, 0, 0, ["A file in the snapshot has changed since it was taken."]);

        Assert.False(confirmation.CanConfirm);
        Assert.Equal("A file in the snapshot has changed since it was taken.", confirmation.Refusal!.Cause);
        Assert.Equal("Your saves were not changed.", confirmation.Refusal.Consequence);
        Assert.Equal("Choose another snapshot, or see Diagnostics for the save folder.", confirmation.Refusal.Fix);
    }

    [Fact]
    public async Task My_mods_shows_the_confirmation_for_its_pending_plan_and_clears_it_on_cancel()
    {
        var lifecycle = new LifecycleFlowTests.FakeLifecycle([Mod(1)]);
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All),
            new TestActiveGame(new KnownInstallation(5, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1")),
            null, null, null, lifecycle);
        Assert.Null(vm.Installed.PendingConfirmation);

        await vm.Installed.UninstallRowCommand.ExecuteAsync(vm.Installed.ShownMods[0]);

        Assert.NotNull(vm.Installed.PendingConfirmation);
        Assert.Equal(vm.Installed.PendingTitle, vm.Installed.PendingConfirmation!.Title);

        vm.Installed.CancelPendingCommand.Execute(null);
        Assert.Null(vm.Installed.PendingConfirmation);
    }
}
