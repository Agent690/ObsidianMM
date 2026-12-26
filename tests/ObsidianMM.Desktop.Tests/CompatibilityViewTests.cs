using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Controls;
using ObsidianMM.Desktop.Updates;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.Tests;

/// <summary>The compatibility check on My Mods: a level and reason on each row, every check in the details, a button that
/// checks again including files, a line in the Safety confirmation, and "Doesn't work in game".</summary>
public class CompatibilityViewTests
{
    private static readonly KnownInstallation Game = new(3, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private static InstalledMod Mod(long id, string name, bool enabled = true) => new(id, id, name, new string('a', 64), name + ".zip", enabled, 1);

    private static CompatibilityCheck Check(string id, CompatibilityArea area, CompatibilityLevel level, string text, string? fix = null) => new(id, area, level, text, fix);

    private static CompatibilityReport Report(params ModCompatibility[] mods) =>
        new(DateTimeOffset.UnixEpoch, [Check("system-windows", CompatibilityArea.System, CompatibilityLevel.Ok, "64-bit Windows 10.0.22631.")], mods);

    private static MyModsViewModel Vm(FakeChecker checker, params InstalledMod[] mods) =>
        new(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), new TestActiveGame(Game),
            null, null, null, new LifecycleFlowTests.FakeLifecycle(mods), compatibility: checker);

    [Fact]
    public void Each_row_shows_its_level_and_the_reason()
    {
        var checker = new FakeChecker(Report(
            new ModCompatibility(1, "Lua", [Check("needs-ue4ss", CompatibilityArea.Requirements, CompatibilityLevel.Blocked, "Needs UE4SS, which is not enabled.")]),
            new ModCompatibility(2, "Cloak", [Check("build-confirmed", CompatibilityArea.GameBuild, CompatibilityLevel.Ok, "You confirmed it works on this game build.")])));

        var vm = Vm(checker, Mod(1, "Lua"), Mod(2, "Cloak"));

        var lua = vm.Installed.InstalledMods.Single(r => r.Mod.ModVersionId == 1);
        var cloak = vm.Installed.InstalledMods.Single(r => r.Mod.ModVersionId == 2);
        Assert.Equal("Needs UE4SS, which is not enabled.", lua.CompatibilityText);
        Assert.Equal(StatusKind.Error, lua.CompatibilityKind);
        Assert.Equal("Blocked", lua.CompatibilityLabel);
        Assert.True(lua.HasCompatibilityLevel);
        Assert.Equal(StatusKind.Success, cloak.CompatibilityKind);
        Assert.Equal("OK", cloak.CompatibilityLabel);
        Assert.False(checker.LastIncludeFiles); // The automatic check never hashes files.
    }

    [Fact]
    public void Unconfirmed_and_warning_levels_have_their_own_labels()
    {
        var checker = new FakeChecker(Report(
            new ModCompatibility(1, "A", [Check("build-unknown", CompatibilityArea.GameBuild, CompatibilityLevel.Unknown, "Not confirmed on this game build yet.")]),
            new ModCompatibility(2, "B", [Check("build-earlier", CompatibilityArea.GameBuild, CompatibilityLevel.Warning, "Confirmed only on an earlier game build.")])));

        var vm = Vm(checker, Mod(1, "A"), Mod(2, "B"));

        Assert.Equal(("Not confirmed", StatusKind.Neutral), (vm.Installed.InstalledMods[0].CompatibilityLabel, vm.Installed.InstalledMods[0].CompatibilityKind));
        Assert.Equal(("Warning", StatusKind.Warning), (vm.Installed.InstalledMods[1].CompatibilityLabel, vm.Installed.InstalledMods[1].CompatibilityKind));
    }

    [Fact]
    public async Task Check_compatibility_checks_files_too_and_shows_a_summary_and_this_pc()
    {
        var checker = new FakeChecker(Report(
            new ModCompatibility(1, "Lua", [Check("files", CompatibilityArea.Files, CompatibilityLevel.Blocked, "1 file is missing or changed.")]),
            new ModCompatibility(2, "Cloak", [Check("build-confirmed", CompatibilityArea.GameBuild, CompatibilityLevel.Ok, "Fine.")])));
        var vm = Vm(checker, Mod(1, "Lua"), Mod(2, "Cloak"));
        Assert.Equal(string.Empty, vm.Installed.CompatibilitySummary);

        await vm.Installed.CheckCompatibilityCommand.ExecuteAsync(null);

        Assert.True(checker.LastIncludeFiles);
        Assert.EndsWith("1 blocked, 1 OK.", vm.Installed.CompatibilitySummary, StringComparison.Ordinal);
        Assert.StartsWith("Checked at ", vm.Installed.CompatibilitySummary, StringComparison.Ordinal);
        Assert.Equal("64-bit Windows 10.0.22631.", Assert.Single(vm.Installed.SystemChecks).Text);
        Assert.Equal("1 file is missing or changed.", vm.Installed.InstalledMods.Single(r => r.Mod.ModVersionId == 1).CompatibilityText);
    }

    // Design V2 My Mods, part 2: a "Needs review" chip and a status strip.

    private static ModCompatibility Problem(long id, CompatibilityLevel level) =>
        new(id, "M" + id, [Check("needs-ue4ss", CompatibilityArea.Requirements, level, "Needs UE4SS, which is not enabled.")]);

    private static ModCompatibility Fine(long id) =>
        new(id, "M" + id, [Check("build-confirmed", CompatibilityArea.GameBuild, CompatibilityLevel.Ok, "Fine.")]);

    [Fact]
    public void Mods_with_a_warning_or_block_get_a_needs_review_chip()
    {
        var vm = Vm(new FakeChecker(Report(Problem(1, CompatibilityLevel.Blocked), Fine(2), Problem(3, CompatibilityLevel.Warning))),
            Mod(1, "A"), Mod(2, "B"), Mod(3, "C"));

        var chip = Assert.Single(vm.Installed.FilterOptions, o => o.Filter == InstalledModFilter.NeedsReview);
        Assert.Equal("Needs review", chip.Label);
        Assert.Equal(2, chip.Count);

        chip.SelectCommand.Execute(null);

        Assert.Equal(new[] { 1L, 3L }, vm.Installed.ShownMods.Select(r => r.Mod.ModVersionId).ToArray());
    }

    [Fact]
    public void Without_problems_there_is_no_needs_review_chip() =>
        Assert.DoesNotContain(Vm(new FakeChecker(Report(Fine(1), Fine(2))), Mod(1, "A"), Mod(2, "B")).Installed.FilterOptions,
            o => o.Filter == InstalledModFilter.NeedsReview);

    [Fact]
    public void The_status_strip_says_where_things_stand()
    {
        var vm = Vm(new FakeChecker(Report(Problem(3, CompatibilityLevel.Blocked))), Mod(1, "A"), Mod(2, "B", enabled: false), Mod(3, "C"));

        Assert.True(vm.Installed.HasStatusStrip);
        Assert.Equal("3 mods · 2 on · 1 off · 1 needs review", vm.Installed.StatusStripText);
    }

    [Fact]
    public void The_status_strip_counts_problems_in_plain_words()
    {
        var vm = Vm(new FakeChecker(Report(Problem(1, CompatibilityLevel.Warning), Problem(2, CompatibilityLevel.Blocked))), Mod(1, "A"), Mod(2, "B"));

        Assert.Equal("2 mods · 2 on · 0 off · 2 need review", vm.Installed.StatusStripText);
    }

    [Fact]
    public void One_mod_and_nothing_to_review_reads_simply()
    {
        var vm = Vm(new FakeChecker(Report(Fine(1))), Mod(1, "A"));

        Assert.Equal("1 mod · 1 on · 0 off", vm.Installed.StatusStripText);
    }

    [Fact]
    public void A_game_without_mods_has_no_status_strip()
    {
        var vm = Vm(new FakeChecker(Report()));

        Assert.False(vm.Installed.HasStatusStrip);
        Assert.Equal(string.Empty, vm.Installed.StatusStripText);
    }

    [Fact]
    public void The_check_button_needs_a_checker_and_a_game()
    {
        var none = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), new TestActiveGame(Game),
            null, null, null, new LifecycleFlowTests.FakeLifecycle([Mod(1, "A")]));

        Assert.False(none.Installed.CheckCompatibilityCommand.CanExecute(null));
        Assert.False(none.Installed.InstalledMods[0].HasCompatibilityLevel);
        Assert.True(Vm(new FakeChecker(Report()), Mod(1, "A")).Installed.CheckCompatibilityCommand.CanExecute(null));
    }

    [Fact]
    public void Details_list_every_check_with_what_to_do()
    {
        var checker = new FakeChecker(Report(new ModCompatibility(1, "Lua",
        [
            Check("build-unknown", CompatibilityArea.GameBuild, CompatibilityLevel.Unknown, "Not confirmed on this game build yet.", "Check it in game."),
            Check("needs-ue4ss", CompatibilityArea.Requirements, CompatibilityLevel.Blocked, "Needs UE4SS, which is not enabled.", "Enable UE4SS on My Mods first."),
        ])));
        var vm = Vm(checker, Mod(1, "Lua"));

        vm.Installed.OpenDetailsCommand.Execute(vm.Installed.InstalledMods[0]);

        Assert.Equal(2, vm.Installed.DetailsCompatibility.Count);
        Assert.Equal("Enable UE4SS on My Mods first.", vm.Installed.DetailsCompatibility[1].Fix);
    }

    [Fact]
    public async Task Enabling_shows_compatibility_in_the_safety_confirmation()
    {
        var checker = new FakeChecker(Report(
            new ModCompatibility(1, "Cloak", [Check("build-unknown", CompatibilityArea.GameBuild, CompatibilityLevel.Unknown, "Not confirmed on this game build yet.")])));
        var vm = Vm(checker, Mod(1, "Cloak", enabled: false));

        await vm.Installed.InstalledMods[0].ToggleCommand.ExecuteAsync(null);

        Assert.Equal("Cloak: Not confirmed on this game build yet.", vm.Installed.PendingConfirmation!.Compatibility);
    }

    [Fact]
    public async Task Enabling_mods_that_are_all_confirmed_says_so_and_uninstalling_says_nothing()
    {
        var checker = new FakeChecker(Report(
            new ModCompatibility(1, "Cloak", [Check("build-confirmed", CompatibilityArea.GameBuild, CompatibilityLevel.Ok, "Fine.")]),
            new ModCompatibility(2, "Hat", [Check("build-confirmed", CompatibilityArea.GameBuild, CompatibilityLevel.Ok, "Fine.")])));
        var vm = Vm(checker, Mod(1, "Cloak", enabled: false), Mod(2, "Hat"));

        await vm.Installed.InstalledMods[0].ToggleCommand.ExecuteAsync(null);
        Assert.Equal("Every mod in this change passed the compatibility check.", vm.Installed.PendingConfirmation!.Compatibility);
        vm.Installed.CancelPendingCommand.Execute(null);

        await vm.Installed.UninstallRowCommand.ExecuteAsync(vm.Installed.InstalledMods[1]);
        Assert.Null(vm.Installed.PendingConfirmation!.Compatibility);
    }

    [Fact]
    public async Task An_install_preview_compares_the_archive_with_confirmed_framework_versions()
    {
        var warning = Check("version-other", CompatibilityArea.Versions, CompatibilityLevel.Warning, "UE4SS 3.0 is the UE4SS version confirmed on this game build. This one isn't confirmed yet.");
        var (vm, checker) = await Checked(warning);

        await vm.Install.PreviewInstallAsync();

        Assert.Equal(warning.Text, vm.Install.Confirmation!.Compatibility);
        Assert.Contains(@"b1\Content\Paks\~mods\Cool_P.pak", checker.LastTargets);

        var (plain, _) = await Checked(null);
        await plain.Install.PreviewInstallAsync();
        Assert.Equal("New on this PC: not confirmed on this game build until you check it in game.", plain.Install.Confirmation!.Compatibility);
    }

    [Fact]
    public void Doesnt_work_in_game_records_it_for_this_build()
    {
        var updates = new FakeUpdates();
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), new TestActiveGame(Game),
            null, null, null, new LifecycleFlowTests.FakeLifecycle([Mod(1, "Cloak")]), new VerifiedGame(), updates, compatibility: new FakeChecker(Report()));
        vm.Verification.RefreshVerification();
        vm.Installed.RefreshInstalled();
        var row = vm.Installed.InstalledMods[0];

        Assert.True(row.BrokenCommand.CanExecute(null));
        row.BrokenCommand.Execute(null);

        Assert.Equal((1L, 3L, "fp"), updates.Broken);
        Assert.Equal("Recorded: Cloak doesn't work on this game build.", vm.Installed.LifecycleStatus);
    }

    private static async Task<(MyModsViewModel Vm, FakeChecker Checker)> Checked(CompatibilityCheck? forNew)
    {
        var staged = new StagingResult("s", @"C:\staging\s", ArchiveFormat.Zip,
            [new StagedFile("Cool_P.pak", 10, new string('a', 64), FileTypePolicy.Classify("Cool_P.pak"))], [],
            new ScanReport(ScanVerdict.NoThreatsDetected, "Defender", "", DateTimeOffset.UtcNow));
        var installer = new InstallFlowTests.FakeInstaller { Staging = staged };
        var checker = new FakeChecker(Report()) { ForNew = forNew };
        var vm = new MyModsViewModel(new FakeStager { OnStage = _ => staged }, new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All),
            new TestActiveGame(Game), null, installer, new InstallFlowTests.FakeInstallSettings(), compatibility: checker);
        await vm.Check.CheckAsync(@"C:\Downloads\Cool.zip");
        return (vm, checker);
    }

    internal sealed class FakeChecker(CompatibilityReport report) : ICompatibilityChecker
    {
        public bool? LastIncludeFiles { get; private set; }

        public IReadOnlyCollection<string> LastTargets { get; private set; } = [];

        public CompatibilityCheck? ForNew { get; init; }

        public CompatibilityReport Check(LifecycleGame game, KnownInstallation installation, VerificationStatus? verification, bool includeFiles)
        {
            LastIncludeFiles = includeFiles;
            return report;
        }

        public CompatibilityCheck? ForNewFiles(LifecycleGame game, IReadOnlyCollection<string> targets, VerificationStatus? verification)
        {
            LastTargets = targets;
            return ForNew;
        }
    }

    private sealed class VerifiedGame : IGameVerification
    {
        public VerificationStatus GetStatus(KnownInstallation installation)
        {
            var record = new GameVerificationRecord(1, installation.Id, GameProfiles.BlackMythWukong.AdapterId, "fp", "1", DateTimeOffset.UtcNow, @"C:\backup", null);
            var status = GameVerificationRules.Evaluate(GameProfiles.BlackMythWukong, record, "fp");
            return status with { CurrentFingerprint = "fp" };
        }

        public VerificationPreview Preview(KnownInstallation installation) => new([], []);

        public Task<VerificationReport> RunAsync(KnownInstallation installation, CancellationToken cancellationToken) => throw new NotSupportedException();

        public void ConfirmLoad(KnownInstallation installation)
        {
        }

        public void Revoke(KnownInstallation installation)
        {
        }
    }

    private sealed class FakeUpdates : IModUpdates
    {
        public (long ModVersionId, long InstallationId, string? Build)? Broken { get; private set; }

        public bool AutomaticChecks { get; set; }

        public DateTimeOffset? LastCheckedUtc => null;

        public IReadOnlyList<LinkedVersion> Linked(long installationId) => [];

        public void SetPinned(long modVersionId, bool pinned)
        {
        }

        public IReadOnlyList<CompatibilityRecord> Compatibility(long installationId, string? currentBuild) => [];

        public void RecordWorks(long modVersionId, long installationId, string? currentBuild)
        {
        }

        public void RecordBroken(long modVersionId, long installationId, string? currentBuild) => Broken = (modVersionId, installationId, currentBuild);

        public Task<IReadOnlyList<UpdateCheckResult>> CheckAsync(long installationId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<UpdateCheckResult>>([]);

        public EnqueueResult GetUpdate(UpdateCheckResult result) => new(EnqueueOutcome.Refused, null, "No.");

        public Uri FilesPage(LinkedVersion version) => new("https://www.nexusmods.com/");
    }
}
