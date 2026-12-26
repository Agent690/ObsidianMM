using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Storage;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

public class InstallFlowTests
{
    private static readonly KnownInstallation Game = new(7, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private static StagingResult Staged(params string[] paths) => new("s", @"C:\staging\s", ArchiveFormat.Zip,
        paths.Select(p => new StagedFile(p, 10, new string('a', 64), FileTypePolicy.Classify(p))).ToList(), [],
        new ScanReport(ScanVerdict.NoThreatsDetected, "Defender", "", DateTimeOffset.UtcNow));

    private static async Task<(MyModsViewModel Vm, FakeInstaller Installer, FakeInstallSettings Settings)> Checked(
        FakeInstaller? installer = null, params string[] paths)
    {
        paths = paths.Length == 0 ? ["Cool_P.pak"] : paths;
        installer ??= new FakeInstaller();
        installer.Staging = Staged(paths);
        var settings = new FakeInstallSettings();
        var vm = new MyModsViewModel(new FakeStager { OnStage = _ => Staged(paths) }, new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All),
            new TestActiveGame(Game), null, installer, settings);
        await vm.Check.CheckAsync(@"C:\Downloads\Cool.zip");
        return (vm, installer, settings);
    }

    [Fact]
    public async Task Preview_is_offered_only_after_a_check_with_an_active_game()
    {
        var noGame = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), new NoActiveGame(), null, new FakeInstaller(), new FakeInstallSettings());
        Assert.False(noGame.Install.CanPreviewInstall);

        var (vm, _, _) = await Checked();

        Assert.True(vm.Install.InstallAvailable);
        Assert.True(vm.Install.CanPreviewInstall);
        Assert.True(vm.Install.PreviewInstallCommand.CanExecute(null));
        Assert.False(vm.Install.InstallCommand.CanExecute(null));
    }

    [Fact]
    public async Task Allowed_preview_shows_the_exact_plan_and_install_uses_its_approval()
    {
        var (vm, installer, _) = await Checked();

        await vm.Install.PreviewInstallAsync();

        Assert.True(vm.Install.HasPreview);
        Assert.False(vm.Install.IsDryRunOnly);
        Assert.Equal(@"Add  b1\Content\Paks\~mods\Cool_P.pak", Assert.Single(vm.Install.PlanLines));
        Assert.True(vm.Install.InstallCommand.CanExecute(null));
        Assert.True(vm.Install.CanInstall);
        Assert.Empty(installer.Installed); // nothing happens without the click

        await vm.Install.InstallCommand.ExecuteAsync(null);

        var (preview, approval) = Assert.Single(installer.Installed);
        Assert.Equal(preview.Approval, approval);
        Assert.StartsWith("Installed: 1 file(s) added", vm.Install.InstallResultText, StringComparison.Ordinal);
        Assert.False(vm.Install.HasPreview);
    }

    [Fact]
    public async Task Dry_run_preview_shows_blockers_and_cannot_install()
    {
        var installer = new FakeInstaller { Blocker = "Black Myth: Wukong support has not been verified on a real install yet." };
        var (vm, _, _) = await Checked(installer);

        await vm.Install.PreviewInstallAsync();

        Assert.True(vm.Install.IsDryRunOnly);
        Assert.True(vm.Install.HasBlockers);
        Assert.Single(vm.Install.PlanLines); // the exact plan is still visible
        Assert.StartsWith("Dry run only", vm.Install.DecisionText, StringComparison.Ordinal);
        Assert.False(vm.Install.InstallCommand.CanExecute(null));
        Assert.False(vm.Install.CanInstall); // the Install button is hidden, not just disabled
        await vm.Install.InstallCommand.ExecuteAsync(null);
        Assert.Empty(installer.Installed);
    }

    [Fact]
    public async Task Review_items_change_the_button_to_an_explicit_confirmation()
    {
        var installer = new FakeInstaller { Review = "Not scanned: Microsoft Defender is not available on this PC." };
        var (vm, _, _) = await Checked(installer);

        await vm.Install.PreviewInstallAsync();

        Assert.True(vm.Install.HasReviewItems);
        Assert.Equal("I have reviewed this — install", vm.Install.InstallButtonText);
    }

    [Fact]
    public async Task Smart_auto_approved_preview_installs_without_a_click()
    {
        var installer = new FakeInstaller { AutoApprove = true };
        var (vm, _, _) = await Checked(installer);

        await vm.Install.PreviewInstallAsync();

        Assert.Single(installer.Installed);
        Assert.StartsWith("Installed automatically under your Smart Auto rule", vm.Install.InstallResultText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Discarding_the_preview_cancels_the_session()
    {
        var (vm, installer, _) = await Checked();
        await vm.Install.PreviewInstallAsync();

        vm.Install.DiscardPreviewCommand.Execute(null);

        Assert.Equal(1, installer.Cancelled);
        Assert.False(vm.Install.HasPreview);
        Assert.Empty(vm.Install.PlanLines);
    }

    [Fact]
    public async Task Checking_another_archive_discards_an_open_preview()
    {
        var (vm, installer, _) = await Checked();
        await vm.Install.PreviewInstallAsync();

        await vm.Check.CheckAsync(@"C:\Downloads\Other.zip");

        Assert.Equal(1, installer.Cancelled);
        Assert.False(vm.Install.HasPreview);
    }

    [Fact]
    public async Task Switching_the_active_game_discards_an_open_preview_without_installing()
    {
        var installer = new FakeInstaller();
        installer.Staging = Staged("Cool_P.pak");
        var active = new TestActiveGame(Game);
        var vm = new MyModsViewModel(new FakeStager { OnStage = _ => Staged("Cool_P.pak") }, new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All),
            active, null, installer, new FakeInstallSettings());
        await vm.Check.CheckAsync(@"C:\Downloads\Cool.zip");
        await vm.Install.PreviewInstallAsync();
        Assert.True(vm.Install.HasPreview);
        Assert.NotEmpty(vm.Install.PlanLines);

        active.Switch(new KnownInstallation(9, GameProfiles.StellarBlade.AdapterId, @"C:\Games\StellarBlade", DetectionSource.Manual, "sb"));

        Assert.False(vm.Install.HasPreview);
        Assert.Empty(vm.Install.PlanLines);
        Assert.False(vm.Install.InstallCommand.CanExecute(null));
        Assert.Equal(1, installer.Cancelled);
        Assert.Empty(installer.Installed);
    }

    [Fact]
    public async Task Refused_install_releases_the_preview_and_shows_why()
    {
        var installer = new FakeInstaller { InstallError = new DeploymentRefusedException(RefusalReason.GameRunning, "Close the game before changing mods.") };
        var (vm, _, _) = await Checked(installer);
        await vm.Install.PreviewInstallAsync();

        await vm.Install.InstallCommand.ExecuteAsync(null);

        Assert.Equal("Close the game before changing mods.", vm.Install.InstallResultText);
        Assert.Equal("Not installed.", vm.Install.DecisionText);
        Assert.True(installer.Released >= 1);
    }

    [Fact]
    public async Task Exclusive_options_allow_one_choice_and_each_change_rebuilds_the_preview()
    {
        var (vm, installer, _) = await Checked(null, @"Option A\Cool_P.pak", @"Option B\Cool_P.pak");
        await vm.Install.PreviewInstallAsync();
        Assert.Equal(2, vm.Install.VariantChoices.Count);
        var previews = installer.Previews;

        vm.Install.VariantChoices[0].IsSelected = true;
        vm.Install.VariantChoices[1].IsSelected = true;

        Assert.False(vm.Install.VariantChoices[0].IsSelected);
        Assert.True(vm.Install.VariantChoices[1].IsSelected);
        Assert.Equal(previews + 2, installer.Previews);
        Assert.Equal(new[] { "v2" }, installer.LastChosen);
    }

    [Fact]
    public async Task Install_mode_and_security_are_saved_and_rebuild_the_preview()
    {
        var (vm, installer, settings) = await Checked();
        await vm.Install.PreviewInstallAsync();
        var previews = installer.Previews;

        Assert.True(vm.Install.IsSafeInstall);
        Assert.True(vm.Install.IsBalancedSecurity);
        vm.Install.IsAdvancedManual = true;
        vm.Install.IsMaximumSecurity = true;

        Assert.Equal(new InstallSettings(InstallMode.AdvancedManual, SecurityProfile.Maximum), settings.Saved);
        Assert.False(vm.Install.IsSafeInstall);
        Assert.Equal(previews + 2, installer.Previews);
        Assert.True(vm.Install.ShowFileChoices);
    }

    [Fact]
    public async Task Smart_auto_rule_toggle_is_scoped_to_the_active_game()
    {
        var (vm, _, settings) = await Checked();
        vm.Install.IsSmartAuto = true;

        vm.Install.SmartAutoRuleEnabled = true;
        Assert.Equal(Game.Id, settings.RuleFor);
        Assert.Equal(InstallPolicy.AutomatablePackageKinds, settings.RuleKinds);

        vm.Install.SmartAutoRuleEnabled = false;
        Assert.True(settings.Revoked);
    }

    [Fact]
    public async Task Code_needs_a_separate_consent_that_resets_for_every_preview()
    {
        var (vm, installer, _) = await Checked(new FakeInstaller { Code = true });

        await vm.Install.PreviewInstallAsync();
        Assert.True(vm.Install.CodeConsentRequired);
        Assert.False(vm.Install.CodeConsent);
        Assert.False(vm.Install.InstallCommand.CanExecute(null));

        vm.Install.CodeConsent = true;
        Assert.True(vm.Install.InstallCommand.CanExecute(null));
        await vm.Install.InstallCommand.ExecuteAsync(null);

        var (_, approval) = Assert.Single(installer.Installed);
        Assert.True(approval.CodeConsent);

        await vm.Check.CheckAsync(@"C:\Downloads\Cool.zip");
        await vm.Install.PreviewInstallAsync();
        Assert.False(vm.Install.CodeConsent);
        Assert.False(vm.Install.InstallCommand.CanExecute(null));
    }

    [Fact]
    public async Task Plain_mods_ask_for_no_code_consent()
    {
        var (vm, _, _) = await Checked();

        await vm.Install.PreviewInstallAsync();

        Assert.False(vm.Install.CodeConsentRequired);
        Assert.True(vm.Install.InstallCommand.CanExecute(null));
    }

    internal sealed class FakeInstaller : IInstallService
    {
        public StagingResult Staging { get; set; } = null!;

        public string? Blocker { get; init; }

        public string? Review { get; init; }

        public bool AutoApprove { get; init; }

        public bool Code { get; init; }

        public Exception? InstallError { get; init; }

        public List<(InstallPreview Preview, InstallApproval Approval)> Installed { get; } = [];

        public int Previews { get; private set; }

        public int Released { get; private set; }

        public int Cancelled { get; private set; }

        public IReadOnlyCollection<string> LastChosen { get; private set; } = [];

        public Task<InstallSession> PrepareAsync(string sourcePath, InstallTargetGame game, CancellationToken cancellationToken)
        {
            var classification = new UnrealPackageClassifier().Classify(Staging, game.Profile);
            return Task.FromResult(new InstallSession(game, "Cool.zip", new StoredArchive(new string('c', 64), 1, "archives/cc/x.zip"), Staging, classification));
        }

        public InstallPreview Preview(InstallSession session, IReadOnlyCollection<string> chosenVariantIds, IReadOnlyCollection<string> excludedTargets)
        {
            Previews++;
            LastChosen = chosenVariantIds;
            IReadOnlyList<TargetFile> files;
            try
            {
                files = session.Classification.Resolve(chosenVariantIds);
            }
            catch (InvalidOperationException)
            {
                files = [];
            }

            var steps = files.Select((f, i) => new PlannedStep(i + 1, StepAction.Add, f.TargetRelativePath, "src", null, f.Sha256, i + 1)).ToList();
            var plan = steps.Count == 0 ? null : new DeploymentPlan(session.Game.InstallationId, session.Game.GameRoot, "mods", PlanKind.Install, steps, new string('p', 64));
            string[] blockers = Blocker is not null ? [Blocker] : files.Count == 0 ? ["Choose exactly one option."] : [];
            var allowed = blockers.Length == 0;
            var decision = new InstallDecision(allowed, allowed && !AutoApprove, allowed && AutoApprove, blockers, Review is null ? [] : [Review]) { RequiresCodeConsent = Code };
            var registration = allowed ? new RegisteredVersion(1, 1, new Dictionary<string, long>()) : null;
            var approval = allowed && plan is not null ? new InstallApproval(plan.PlanHash, session.Archive.Sha256, session.Game.BuildId, "r") : null;
            return new InstallPreview(session, files, plan, decision, registration, approval, InstallSettings.Default);
        }

        public DeploymentResult Install(InstallPreview preview, InstallApproval approval, CancellationToken cancellationToken = default)
        {
            if (InstallError is not null)
            {
                throw InstallError;
            }

            Installed.Add((preview, approval));
            return new DeploymentResult(1, preview.Plan!.FilesWritten, 0, preview.Plan.Steps.Count);
        }

        public void Release(InstallPreview preview) => Released++;

        public void Cancel(InstallSession session, InstallPreview? preview) => Cancelled++;
    }

    internal sealed class FakeInstallSettings : IInstallSettingsStore
    {
        public InstallSettings Saved { get; private set; } = InstallSettings.Default;

        public long? RuleFor { get; private set; }

        public IReadOnlyList<PackageKind> RuleKinds { get; private set; } = [];

        public bool Revoked { get; private set; }

        public InstallSettings Load() => Saved;

        public void Save(InstallSettings settings) => Saved = settings;

        public AutomationRule? GetRule(long installationId) =>
            RuleFor == installationId && !Revoked ? new AutomationRule(1, installationId, RuleKinds, InstallPolicy.RulesVersion, true) : null;

        public AutomationRule EnableSmartAuto(long installationId, IReadOnlyList<PackageKind> kinds)
        {
            RuleFor = installationId;
            RuleKinds = kinds;
            Revoked = false;
            return GetRule(installationId)!;
        }

        public void RevokeSmartAuto(long installationId) => Revoked = true;
    }
}
