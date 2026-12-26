using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Games;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

public class VerificationFlowTests
{
    private static readonly KnownInstallation Game = new(5, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Steam, "1");

    private static (MyModsViewModel Vm, FakeVerification Verification) Create()
    {
        var verification = new FakeVerification();
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), new TestActiveGame(Game),
            null, null, null, null, verification);
        return (vm, verification);
    }

    [Fact]
    public void Unverified_game_offers_the_check()
    {
        var (vm, _) = Create();

        Assert.True(vm.Verification.VerificationAvailable);
        Assert.True(vm.Verification.NeedsVerification);
        Assert.False(vm.Verification.IsVerifiedByCheck);
        Assert.True(vm.Verification.PreviewVerificationCommand.CanExecute(null));
    }

    [Fact]
    public async Task Check_runs_only_after_preview_and_explicit_approval()
    {
        var (vm, verification) = Create();
        Assert.False(vm.Verification.RunVerificationCommand.CanExecute(null));

        vm.Verification.PreviewVerificationCommand.Execute(null);
        Assert.True(vm.Verification.HasVerificationPreview);
        Assert.NotEmpty(vm.Verification.VerificationLines);
        Assert.False(vm.Verification.RunVerificationCommand.CanExecute(null)); // not approved yet

        vm.Verification.VerificationApproved = true;
        Assert.True(vm.Verification.RunVerificationCommand.CanExecute(null));
        await vm.Verification.RunVerificationCommand.ExecuteAsync(null);

        Assert.Equal(1, verification.Runs);
        Assert.True(vm.Verification.IsVerifiedByCheck);
        Assert.False(vm.Verification.NeedsVerification);
        Assert.StartsWith("Verification passed", vm.Verification.VerificationResult, StringComparison.Ordinal);
        Assert.All(vm.Verification.VerificationSteps, s => Assert.StartsWith("Passed: ", s, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Running_without_approval_does_nothing()
    {
        var (vm, verification) = Create();
        vm.Verification.PreviewVerificationCommand.Execute(null);

        await vm.Verification.RunVerificationCommand.ExecuteAsync(null);

        Assert.Equal(0, verification.Runs);
    }

    [Fact]
    public void Blocked_preview_cannot_be_run()
    {
        var (vm, verification) = Create();
        verification.Blocker = "Close the game first.";

        vm.Verification.PreviewVerificationCommand.Execute(null);
        vm.Verification.VerificationApproved = true;

        Assert.True(vm.Verification.HasVerificationBlockers);
        Assert.False(vm.Verification.RunVerificationCommand.CanExecute(null));
    }

    [Fact]
    public async Task Load_confirmation_and_revoke()
    {
        var (vm, verification) = Create();
        vm.Verification.PreviewVerificationCommand.Execute(null);
        vm.Verification.VerificationApproved = true;
        await vm.Verification.RunVerificationCommand.ExecuteAsync(null);
        Assert.True(vm.Verification.CanConfirmLoad);

        vm.Verification.ConfirmLoadCommand.Execute(null);
        Assert.False(vm.Verification.CanConfirmLoad);

        vm.Verification.RevokeVerificationCommand.Execute(null);
        Assert.True(vm.Verification.NeedsVerification);
        Assert.False(verification.Verified);
    }

    private sealed class FakeVerification : IGameVerification
    {
        private GameVerificationRecord? _record;

        public string? Blocker { get; set; }

        public int Runs { get; private set; }

        public bool Verified => _record is not null;

        public VerificationStatus GetStatus(KnownInstallation installation) =>
            GameVerificationRules.Evaluate(GameProfiles.BlackMythWukong, _record, "fp");

        public VerificationPreview Preview(KnownInstallation installation) =>
            new(["Back up the mods folder.", "Write and remove a test file."], Blocker is null ? Array.Empty<string>() : new[] { Blocker });

        public Task<VerificationReport> RunAsync(KnownInstallation installation, CancellationToken cancellationToken)
        {
            Runs++;
            _record = new GameVerificationRecord(1, installation.Id, GameProfiles.BlackMythWukong.AdapterId, "fp", "1", DateTimeOffset.UtcNow, @"C:\backup", null);
            return Task.FromResult(new VerificationReport(true, [new VerificationStep("Backup", true, "ok")], _record));
        }

        public void ConfirmLoad(KnownInstallation installation) => _record = _record! with { LoadConfirmedUtc = DateTimeOffset.UtcNow };

        public void Revoke(KnownInstallation installation) => _record = null;
    }
}
