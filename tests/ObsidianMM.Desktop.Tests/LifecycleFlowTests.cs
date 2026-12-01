using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Updates;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.Tests;

public class LifecycleFlowTests
{
    private static readonly KnownInstallation Game = new(3, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private static (MyModsViewModel Vm, FakeLifecycle Lifecycle) Create(params InstalledMod[] mods)
    {
        var lifecycle = new FakeLifecycle(mods);
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new UnrealPackageClassifier(), new ActiveGame(Game), null, null, null, lifecycle);
        return (vm, lifecycle);
    }

    private static InstalledMod Mod(long id, bool enabled = true) => new(id, id, $"Mod {id}", new string('a', 64), $"Mod{id}.zip", enabled, 1);

    [Fact]
    public void Lists_installed_mods_for_the_active_game()
    {
        var (vm, _) = Create(Mod(1), Mod(2, enabled: false));

        Assert.True(vm.LifecycleAvailable);
        Assert.Equal(2, vm.InstalledMods.Count);
        Assert.Equal("Disable", vm.InstalledMods[0].ToggleText);
        Assert.Equal("Enable", vm.InstalledMods[1].ToggleText);
        Assert.StartsWith("Disabled", vm.InstalledMods[1].Details, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_game_the_panel_is_hidden()
    {
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new UnrealPackageClassifier(), new NoActiveGame(), null, null, null, new FakeLifecycle([]));

        Assert.False(vm.LifecycleAvailable);
        Assert.Empty(vm.InstalledMods);
    }

    [Fact]
    public async Task Row_action_shows_the_plan_and_changes_nothing_until_apply()
    {
        var (vm, lifecycle) = Create(Mod(1));

        await vm.InstalledMods[0].ToggleCommand.ExecuteAsync(null);

        Assert.True(vm.HasPending);
        Assert.Equal("Disable Mod 1", vm.PendingTitle);
        Assert.Contains(vm.PendingLines, l => l.Contains(@"Remove  b1\Content\Paks\~mods\Mod1_P.pak", StringComparison.Ordinal));
        Assert.Empty(lifecycle.Applied);
        Assert.True(vm.ApplyPendingCommand.CanExecute(null));

        await vm.ApplyPendingCommand.ExecuteAsync(null);

        Assert.Single(lifecycle.Applied);
        Assert.False(vm.HasPending);
        Assert.Contains(vm.ResultLines, l => l.StartsWith("Done: Mod 1", StringComparison.Ordinal));
        Assert.Equal("Enable", vm.InstalledMods[0].ToggleText); // list refreshed
    }

    [Fact]
    public async Task Blocked_plan_shows_why_and_cannot_be_applied()
    {
        var (vm, lifecycle) = Create(Mod(1));
        lifecycle.Blocker = "Black Myth: Wukong support has not been verified on a real install yet.";

        await vm.InstalledMods[0].UninstallCommand.ExecuteAsync(null);

        Assert.True(vm.HasPendingBlockers);
        Assert.False(vm.CanApplyPending);
        Assert.False(vm.ApplyPendingCommand.CanExecute(null));
    }

    [Fact]
    public async Task Cancel_discards_the_plan()
    {
        var (vm, lifecycle) = Create(Mod(1));
        await vm.InstalledMods[0].ReinstallCommand.ExecuteAsync(null);

        vm.CancelPendingCommand.Execute(null);

        Assert.Equal(1, lifecycle.Discarded);
        Assert.False(vm.HasPending);
        Assert.Empty(vm.PendingLines);
    }

    [Fact]
    public async Task Bulk_actions_use_the_selected_mods()
    {
        var (vm, lifecycle) = Create(Mod(1), Mod(2), Mod(3));
        Assert.False(vm.DisableSelectedCommand.CanExecute(null));

        vm.InstalledMods[0].IsSelected = true;
        vm.InstalledMods[2].IsSelected = true;
        Assert.True(vm.DisableSelectedCommand.CanExecute(null));
        await vm.DisableSelectedCommand.ExecuteAsync(null);

        Assert.Equal(new long[] { 1, 3 }, lifecycle.LastIds);
        Assert.Equal(LifecycleAction.Disable, lifecycle.LastAction);
    }

    [Fact]
    public async Task Vanilla_button_toggles_its_label_with_the_state()
    {
        var (vm, lifecycle) = Create(Mod(1));
        Assert.Equal("Vanilla Mode", vm.VanillaButtonText);

        await vm.VanillaCommand.ExecuteAsync(null);
        Assert.Equal("Turn on Vanilla Mode", vm.PendingTitle);
        await vm.ApplyPendingCommand.ExecuteAsync(null);

        Assert.True(lifecycle.Vanilla);
        Assert.True(vm.IsVanilla);
        Assert.Equal("Leave Vanilla Mode", vm.VanillaButtonText);
    }

    [Fact]
    public async Task Undo_is_offered_for_the_last_change()
    {
        var (vm, lifecycle) = Create(Mod(1));
        Assert.False(vm.CanUndo);

        lifecycle.Last = new HistoryEntry(9, Game.Id, HistoryKind.Disable, [1], [], DateTimeOffset.UtcNow);
        vm.RefreshInstalled();

        Assert.True(vm.CanUndo);
        Assert.Equal("Undo disable", vm.UndoText);
        await vm.UndoCommand.ExecuteAsync(null);
        Assert.Equal("Undo", vm.PendingTitle);
    }

    [Fact]
    public void Check_files_lists_problems()
    {
        var (vm, lifecycle) = Create(Mod(1));
        lifecycle.Checks = [new FileCheck(1, "Mod 1", new ModFileRecord(1, @"b1\Content\Paks\~mods\Mod1_P.pak", new string('a', 64), 1), FileHealth.Changed)];

        vm.CheckFilesCommand.Execute(null);

        Assert.Contains("changed outside ObsidianMM", Assert.Single(vm.IntegrityLines), StringComparison.Ordinal);
        Assert.Contains("1 need attention", vm.LifecycleStatus, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Versions_pins_and_updates_show_in_the_list()
    {
        var lifecycle = new FakeLifecycle([Mod(1) with { VersionLabel = "1.0" }, Mod(2, enabled: false) with { ModId = 1, VersionLabel = "2.0" }]);
        var updates = new FakeUpdates();
        updates.Results.Add(new UpdateCheckResult(updates.Link(1), UpdateStatus.UpdateAvailable, "Update available: 1.0 → 3.0.") { NewFileId = 30, NewVersion = "3.0" });
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new UnrealPackageClassifier(), new ActiveGame(Game), null, null, null, lifecycle, null, updates);

        await vm.CheckUpdatesCommand.ExecuteAsync(null);
        var current = vm.InstalledMods.Single(r => r.Mod.ModVersionId == 1);
        var newer = vm.InstalledMods.Single(r => r.Mod.ModVersionId == 2);

        Assert.Equal("Mod 1 1.0", current.Name);
        Assert.True(current.HasUpdate);
        Assert.False(current.CanSwitch);
        Assert.True(newer.CanSwitch);
        Assert.StartsWith("1 update(s) available", vm.UpdateStatusText, StringComparison.Ordinal);

        await newer.SwitchCommand.ExecuteAsync(null);
        Assert.Equal(new long[] { 1, 2 }, lifecycle.Switched);

        current.GetUpdateCommand.Execute(null);
        Assert.Equal(30, updates.Requested);

        vm.InstalledMods.Single(r => r.Mod.ModVersionId == 1).PinCommand.Execute(null);
        Assert.Equal((1L, true), updates.Pinned);
    }

    [Fact]
    public async Task Automatic_update_checks_are_off_by_default()
    {
        var updates = new FakeUpdates();
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new UnrealPackageClassifier(), new ActiveGame(Game),
            null, null, null, new FakeLifecycle([Mod(1)]), null, updates);

        await vm.MaybeCheckAutomaticallyAsync();
        Assert.Equal(0, updates.Checks);

        vm.AutomaticUpdateChecks = true;
        await vm.MaybeCheckAutomaticallyAsync();
        Assert.Equal(1, updates.Checks);
    }

    private sealed class FakeUpdates : IModUpdates
    {
        public List<UpdateCheckResult> Results { get; } = [];

        public int Checks { get; private set; }

        public long? Requested { get; private set; }

        public (long, bool)? Pinned { get; private set; }

        public bool AutomaticChecks { get; set; }

        public DateTimeOffset? LastCheckedUtc { get; private set; }

        public LinkedVersion Link(long id) => new(1, id, "Mod 1", true, false, "1.0", new ProviderFileRef("nexus", "blackmythwukong", 9, id));

        public IReadOnlyList<LinkedVersion> Linked(long installationId) => [Link(1)];

        public void SetPinned(long modVersionId, bool pinned) => Pinned = (modVersionId, pinned);

        public IReadOnlyList<CompatibilityRecord> Compatibility(long installationId, string? currentBuild) => [];

        public void RecordWorks(long modVersionId, long installationId, string? currentBuild)
        {
        }

        public Task<IReadOnlyList<UpdateCheckResult>> CheckAsync(long installationId, CancellationToken cancellationToken)
        {
            Checks++;
            LastCheckedUtc = DateTimeOffset.UtcNow;
            return Task.FromResult<IReadOnlyList<UpdateCheckResult>>(Results);
        }

        public EnqueueResult GetUpdate(UpdateCheckResult result)
        {
            Requested = result.NewFileId;
            return new EnqueueResult(EnqueueOutcome.Queued, 1, "Added to the download queue.");
        }

        public Uri FilesPage(LinkedVersion version) => new("https://www.nexusmods.com/blackmythwukong/mods/9?tab=files");
    }

    [Fact]
    public async Task Choosing_another_game_drops_the_old_games_plan_results_and_report()
    {
        var active = new SwitchableActiveGame(Game);
        var lifecycle = new FakeLifecycle([Mod(1)]);
        var stager = new FakeStager
        {
            OnStage = _ => new StagingResult("id", @"C:\staging\id", ArchiveFormat.Zip,
                [new StagedFile("Suit_P.pak", 10, new string('b', 64), FileTypePolicy.Classify("Suit_P.pak"))], [], ScanReport.NotChecked("test")),
        };
        var vm = new MyModsViewModel(stager, new FakeFilePicker(), new UnrealPackageClassifier(), active, null, null, null, lifecycle);

        await vm.CheckAsync(@"C:\Downloads\Suit.zip");
        Assert.Equal("Recognised for Black Myth: Wukong.", vm.StatusText);
        Assert.Contains(vm.Targets, t => t.Contains(@"b1\Content\Paks\~mods\Suit_P.pak", StringComparison.Ordinal));
        await vm.InstalledMods[0].ToggleCommand.ExecuteAsync(null);
        Assert.True(vm.HasPending);

        active.Switch(new KnownInstallation(9, GameProfiles.StellarBlade.AdapterId, @"C:\Games\StellarBlade", DetectionSource.Manual, "sb"));

        Assert.False(vm.HasPending);
        Assert.False(vm.ApplyPendingCommand.CanExecute(null));
        Assert.Equal(1, lifecycle.Discarded);
        Assert.Empty(lifecycle.Applied);
        Assert.False(vm.HasResults);
        Assert.False(vm.HasVerificationSteps);
        Assert.Equal("Recognised for Stellar Blade.", vm.StatusText);
        Assert.Equal(@"→ SB\Content\Paks\~mods\Suit_P.pak", Assert.Single(vm.Targets));
    }

    private sealed class SwitchableActiveGame(KnownInstallation installation) : IActiveGame, System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        public KnownInstallation? ActiveInstallation { get; private set; } = installation;

        public void Switch(KnownInstallation next)
        {
            ActiveInstallation = next;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(ActiveInstallation)));
        }
    }

    private sealed class ActiveGame(KnownInstallation installation) : IActiveGame
    {
        public KnownInstallation? ActiveInstallation => installation;
    }

    internal sealed class FakeLifecycle(InstalledMod[] mods) : IModLifecycle
    {
        private readonly List<InstalledMod> _mods = [.. mods];

        public string? Blocker { get; set; }

        public bool Vanilla { get; private set; }

        public HistoryEntry? Last { get; set; }

        public IReadOnlyList<FileCheck> Checks { get; set; } = [];

        public List<LifecyclePlan> Applied { get; } = [];

        public int Discarded { get; private set; }

        public IReadOnlyCollection<long> LastIds { get; private set; } = [];

        public LifecycleAction? LastAction { get; private set; }

        public IReadOnlyList<InstalledMod> ListInstalled(LifecycleGame game) => _mods;

        public bool IsVanilla(LifecycleGame game) => Vanilla;

        public HistoryEntry? LastUndoable(LifecycleGame game) => Last;

        public IReadOnlyList<FileCheck> CheckIntegrity(LifecycleGame game) => Checks;

        public Task<LifecyclePlan> PlanAsync(LifecycleGame game, LifecycleAction action, IReadOnlyCollection<long> modVersionIds, CancellationToken cancellationToken)
        {
            LastIds = modVersionIds;
            LastAction = action;
            var changes = _mods.Where(m => modVersionIds.Contains(m.ModVersionId)).Select(m => new ModChange(m, action,
                new DeploymentPlan(game.InstallationId, game.GameRoot, "mods", PlanKind.Uninstall,
                    [new PlannedStep(0, StepAction.Remove, $@"b1\Content\Paks\~mods\Mod{m.ModVersionId}_P.pak", null, new string('a', 64), null, 1)], "h"),
                null, null, null, [])).ToList();
            var title = changes.Count == 1 ? $"{action} {changes[0].Mod.Name}" : $"{action} {changes.Count} mods";
            return Task.FromResult(new LifecyclePlan(game, title, changes, Blocker is null ? Array.Empty<string>() : new[] { Blocker }, null, null, null, []));
        }

        public Task<LifecyclePlan> PlanVanillaAsync(LifecycleGame game, bool on, CancellationToken cancellationToken) =>
            Task.FromResult(new LifecyclePlan(game, on ? "Turn on Vanilla Mode" : "Leave Vanilla Mode", [], [], null, null, on, []));

        public long[]? Switched { get; private set; }

        public Task<LifecyclePlan> PlanSwitchAsync(LifecycleGame game, long fromVersionId, long toVersionId, CancellationToken cancellationToken)
        {
            Switched = [fromVersionId, toVersionId];
            return Task.FromResult(new LifecyclePlan(game, "Switch", [], [], null, null, null, []) { IsSwitch = true });
        }

        public long? SwitchedToProfile { get; private set; }

        public Task<LifecyclePlan> PlanProfileSwitchAsync(LifecycleGame game, long toProfileId, CancellationToken cancellationToken)
        {
            SwitchedToProfile = toProfileId;
            return Task.FromResult(new LifecyclePlan(game, "Switch profile", [], [], HistoryKind.Profile, null, null, []));
        }

        public Task<LifecyclePlan> PlanLastKnownGoodAsync(LifecycleGame game, CancellationToken cancellationToken) =>
            Task.FromResult(new LifecyclePlan(game, "Restore Last Known Good", [], ["None yet."], null, null, null, []));

        public Task<LifecyclePlan> PlanUndoAsync(LifecycleGame game, CancellationToken cancellationToken) =>
            Task.FromResult(new LifecyclePlan(game, "Undo", [], ["There is nothing to undo."], null, null, null, []));

        public void Discard(LifecyclePlan plan) => Discarded++;

        public Task<LifecycleResult> ApplyAsync(LifecyclePlan plan, CancellationToken cancellationToken)
        {
            Applied.Add(plan);
            if (plan.VanillaAfter is { } vanilla)
            {
                Vanilla = vanilla;
            }

            foreach (var change in plan.Changes.Where(c => c.Action == LifecycleAction.Disable))
            {
                var i = _mods.FindIndex(m => m.ModVersionId == change.Mod.ModVersionId);
                _mods[i] = _mods[i] with { Enabled = false };
            }

            return Task.FromResult(new LifecycleResult(plan.Changes.Select(c => new ModOutcome(c.Mod.Name, true, "ok")).ToList(), false));
        }
    }
}
