using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Text;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

public class MyModsViewModelTests
{
    private static StagingResult Result(ScanVerdict verdict, int fileCount = 2, bool withCode = false, int excluded = 0) => new(
        "id",
        @"C:\staging\id",
        ArchiveFormat.Zip,
        Enumerable.Range(0, fileCount)
            .Select(i => new StagedFile($@"Mod\file{i}.pak", 1024 * (i + 1), new string('a', 64), FileRisk.Data))
            .Concat(withCode ? new[] { new StagedFile(@"Mod\plugin.dll", 10, new string('b', 64), FileRisk.GameLoadedCode) } : Array.Empty<StagedFile>())
            .ToList(),
        Enumerable.Range(0, excluded).Select(i => new ExcludedEntry($@"Mod\setup{i}.exe", "blocked")).ToList(),
        new ScanReport(verdict, "Microsoft Defender", "detail", DateTimeOffset.UtcNow));

    [Fact]
    public void Starts_with_an_honest_explanation_and_no_report()
    {
        var vm = TestShell.CreateMyMods();

        Assert.False(vm.Check.HasReport);
        Assert.Contains("never changes your archive or your game", vm.Explanation, StringComparison.Ordinal);
        Assert.False(vm.Install.InstallAvailable);
        Assert.False(vm.Install.CanPreviewInstall);
    }

    [Fact]
    public async Task Report_lists_files_and_the_temporary_copy_is_always_discarded()
    {
        var stager = new FakeStager { OnStage = _ => Result(ScanVerdict.NoThreatsDetected, fileCount: 3, excluded: 1) };
        var vm = TestShell.CreateMyMods(stager);

        await vm.Check.CheckAsync(@"C:\Downloads\Cool.zip");

        Assert.True(vm.Check.HasReport);
        Assert.False(vm.Check.HasError);
        Assert.Equal("Cool.zip", vm.Check.ReportTitle);
        Assert.Equal(3, vm.Check.Files.Count);
        Assert.Single(vm.Check.Excluded);
        Assert.Contains("3 files", vm.Check.Summary, StringComparison.Ordinal);
        Assert.Contains("no threats detected", vm.Check.ScanText, StringComparison.Ordinal);
        Assert.Contains("does not prove", vm.Check.ScanText, StringComparison.Ordinal);
        Assert.Single(stager.Discarded);
    }

    [Theory]
    [InlineData(ScanVerdict.Unavailable, "not available")]
    [InlineData(ScanVerdict.Failed, "did not complete")]
    [InlineData(ScanVerdict.NotChecked, "Not scanned")]
    public async Task Missing_or_failed_scans_are_stated_plainly(ScanVerdict verdict, string expected)
    {
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => Result(verdict) });

        await vm.Check.CheckAsync(@"C:\x.zip");

        Assert.Contains(expected, vm.Check.ScanText, StringComparison.Ordinal);
        Assert.Equal(verdict, vm.Check.Verdict);
    }

    [Fact]
    public async Task Code_in_the_archive_shows_a_warning()
    {
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => Result(ScanVerdict.NoThreatsDetected, withCode: true) });

        await vm.Check.CheckAsync(@"C:\x.zip");

        Assert.True(vm.Check.HasCodeWarning);
        Assert.Contains(vm.Check.Files, f => f.Risk == "Code");
    }

    [Fact]
    public async Task Refused_archive_shows_the_reason_and_entry()
    {
        var vm = TestShell.CreateMyMods(new FakeStager
        {
            OnStage = _ => throw new ArchiveRejectedException(RejectReason.UnsafePath, "Unsafe name in archive.", "../evil.dll"),
        });

        await vm.Check.CheckAsync(@"C:\bad.zip");

        Assert.True(vm.Check.HasError);
        Assert.Contains("../evil.dll", vm.Check.ErrorText, StringComparison.Ordinal);
        Assert.Contains("Nothing from it was kept", vm.Check.Summary, StringComparison.Ordinal);
        Assert.Empty(vm.Check.Files);
    }

    [Fact]
    public async Task Refusal_with_retained_staging_explains_when_cleanup_will_retry()
    {
        var vm = TestShell.CreateMyMods(new FakeStager
        {
            OnStage = _ => throw new ArchiveRejectedException(RejectReason.TimedOut, "The archive checker is still using staging.")
            {
                StagingInUse = true,
            },
        });

        await vm.Check.CheckAsync(@"C:\retained.zip");

        Assert.True(vm.Check.HasError);
        Assert.Equal("This archive was refused. ObsidianMM will try to remove the temporary files at startup once they are no longer in use.",
            vm.Check.Summary);
        Assert.Empty(vm.Check.Files);
    }

    [Fact]
    public async Task A_new_check_clears_the_previous_report()
    {
        var stager = new FakeStager { OnStage = _ => Result(ScanVerdict.NoThreatsDetected, fileCount: 5) };
        var vm = TestShell.CreateMyMods(stager);
        await vm.Check.CheckAsync(@"C:\a.zip");

        stager.OnStage = _ => throw new ArchiveRejectedException(RejectReason.Encrypted, "Password-protected archives are not supported.");
        await vm.Check.CheckAsync(@"C:\b.zip");

        Assert.Empty(vm.Check.Files);
        Assert.Null(vm.Check.Verdict);
        Assert.True(vm.Check.HasError);
    }

    [Fact]
    public void Cancelled_file_picker_does_nothing()
    {
        var stager = new FakeStager();
        var vm = TestShell.CreateMyMods(stager, new FakeFilePicker(null));

        vm.Check.CheckArchiveCommand.Execute(null);

        Assert.False(vm.Check.HasReport);
        Assert.Empty(stager.Discarded);
    }

    [Fact]
    public async Task Long_file_lists_are_truncated_for_display()
    {
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => Result(ScanVerdict.NotChecked, fileCount: MyModsViewModel.MaxRowsShown + 5) });

        await vm.Check.CheckAsync(@"C:\big.zip");

        Assert.Equal(MyModsViewModel.MaxRowsShown, vm.Check.Files.Count);
        Assert.True(vm.Check.IsTruncated);
    }

    [Theory]
    [InlineData(512, "512 B")]
    [InlineData(2048, "2 KB")]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    public void Sizes_are_human_readable(long bytes, string expected) =>
        Assert.Equal(expected, ByteSize.Format(bytes).Replace(',', '.'));

    [Fact]
    public async Task Report_explains_what_the_archive_is_and_where_files_would_go()
    {
        var wukong = new KnownInstallation(1, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Wukong", DetectionSource.Manual, null);
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => Result(ScanVerdict.NoThreatsDetected, fileCount: 2) }, activeGame: new TestActiveGame(wukong));

        await vm.Check.CheckAsync(@"C:\Cool.zip");

        Assert.Equal(ClassificationStatus.Ready, vm.Check.ClassificationStatus);
        Assert.Equal("PAK mod", vm.Check.KindText);
        Assert.StartsWith("Recognised for Black Myth: Wukong", vm.Check.StatusText, StringComparison.Ordinal);
        Assert.Equal(new[] { @"→ b1\Content\Paks\~mods\file0.pak", @"→ b1\Content\Paks\~mods\file1.pak" }, vm.Check.Targets);
        Assert.Contains(vm.Check.Notes, n => n.Contains("_P", StringComparison.Ordinal)); // missing _P suffix warning
        Assert.False(vm.Check.HasConflicts); // no conflict scanner in this test
    }

    [Fact]
    public async Task Without_a_game_the_report_names_every_game_the_archive_fits_and_shows_no_paths()
    {
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => Result(ScanVerdict.NoThreatsDetected, fileCount: 2) });

        await vm.Check.CheckAsync(@"C:\Cool.zip");

        Assert.Equal(ClassificationStatus.Ready, vm.Check.ClassificationStatus);
        Assert.Equal("PAK mod", vm.Check.KindText);
        Assert.Equal("Fits Black Myth: Wukong, Stellar Blade. Choose the game on the Games page to see exactly where its files would go.", vm.Check.StatusText);
        Assert.Empty(vm.Check.Targets);
        Assert.DoesNotContain("Recognised for", vm.Check.StatusText, StringComparison.Ordinal);
    }

    private const string FitsAllGames = "Fits Black Myth: Wukong, Stellar Blade. Choose the game on the Games page to see exactly where its files would go.";

    private static StagingResult SinglePak() => new("id", @"C:\staging\id", ArchiveFormat.Zip,
        [new StagedFile("Suit_P.pak", 10, new string('b', 64), FileTypePolicy.Classify("Suit_P.pak"))], [], ScanReport.NotChecked("test"));

    [Theory]
    [InlineData("not-a-known-adapter")]
    [InlineData("")]
    public async Task An_unknown_active_adapter_falls_back_to_the_every_game_report_with_no_targets(string adapterId)
    {
        var unknown = new KnownInstallation(5, adapterId, @"C:\Games\Unknown", DetectionSource.Manual, "u1");
        var stager = new FakeStager { OnStage = _ => SinglePak() };
        var check = IsolatedCheck(stager, new TestActiveGame(unknown));

        await check.CheckAsync(@"C:\Cool.zip");

        Assert.Equal(ClassificationStatus.Ready, check.ClassificationStatus);
        Assert.Equal(FitsAllGames, check.StatusText);
        Assert.Empty(check.Targets);
        Assert.Single(stager.Discarded);
    }

    [Fact]
    public async Task An_adapter_id_that_differs_only_by_case_is_not_matched_and_falls_back()
    {
        var mismatched = new KnownInstallation(5, GameProfiles.BlackMythWukong.AdapterId.ToUpperInvariant(), @"C:\Games\Wukong", DetectionSource.Manual, "b1");
        var stager = new FakeStager { OnStage = _ => SinglePak() };
        var check = IsolatedCheck(stager, new TestActiveGame(mismatched));

        await check.CheckAsync(@"C:\Cool.zip");

        Assert.Equal(ClassificationStatus.Ready, check.ClassificationStatus);
        Assert.Equal(FitsAllGames, check.StatusText);
        Assert.Empty(check.Targets);
        Assert.Single(stager.Discarded);
    }

    // Coverage boundary: a full MyModsViewModel does not support an installation whose adapter is unknown, empty or
    // case-mismatched. Constructing it, or switching to one, throws in InstalledModsViewModel.RefreshInstalled via
    // VerificationPanelViewModel.ResolveProfile. These characterization tests therefore build the internal
    // ArchiveCheckViewModel alone (Desktop exposes internals to the test assembly) and only characterize its fallback.
    private static ArchiveCheckViewModel IsolatedCheck(FakeStager stager, TestActiveGame active) =>
        new(new MyModsContext(active, null), stager, new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), null, () => { });

    [Fact]
    public async Task Reclassifying_an_isolated_check_for_an_unknown_adapter_falls_back_without_staging_again()
    {
        var wukong = new KnownInstallation(1, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Wukong", DetectionSource.Manual, "b1");
        var active = new TestActiveGame(wukong);
        var stager = new FakeStager { OnStage = _ => SinglePak() };
        var check = IsolatedCheck(stager, active);

        await check.CheckAsync(@"C:\Downloads\Suit.zip");
        Assert.Equal("Recognised for Black Myth: Wukong.", check.StatusText);

        active.Switch(new KnownInstallation(6, "not-a-known-adapter", @"C:\Games\Unknown", DetectionSource.Manual, "u1"));
        check.ReclassifyForActiveGame();

        Assert.Equal(FitsAllGames, check.StatusText);
        Assert.Empty(check.Targets);
        Assert.Equal(ClassificationStatus.Ready, check.ClassificationStatus);
        Assert.Equal("Suit.zip", check.ReportTitle);
        Assert.Equal(@"C:\Downloads\Suit.zip", Assert.Single(stager.Staged));
        Assert.Single(stager.Discarded);
    }

    [Fact]
    public async Task Switching_game_after_a_check_reclassifies_the_same_metadata_without_staging_again()
    {
        var wukong = new KnownInstallation(1, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Wukong", DetectionSource.Manual, "b1");
        var stellar = new KnownInstallation(9, GameProfiles.StellarBlade.AdapterId, @"C:\Games\StellarBlade", DetectionSource.Manual, "sb");
        var active = new TestActiveGame(wukong);
        var stager = new FakeStager { OnStage = _ => SinglePak() };
        var vm = TestShell.CreateMyMods(stager, activeGame: active);

        await vm.Check.CheckAsync(@"C:\Downloads\Suit.zip");
        Assert.Equal("Recognised for Black Myth: Wukong.", vm.Check.StatusText);
        Assert.Equal(@"→ b1\Content\Paks\~mods\Suit_P.pak", Assert.Single(vm.Check.Targets));

        active.Switch(stellar);

        Assert.Equal("Recognised for Stellar Blade.", vm.Check.StatusText);
        Assert.Equal(@"→ SB\Content\Paks\~mods\Suit_P.pak", Assert.Single(vm.Check.Targets));
        Assert.DoesNotContain(vm.Check.Targets, t => t.Contains("b1", StringComparison.Ordinal));
        Assert.Equal(ClassificationStatus.Ready, vm.Check.ClassificationStatus);
        Assert.Equal("Suit.zip", vm.Check.ReportTitle);
        Assert.Equal(@"C:\Downloads\Suit.zip", vm.Check.CheckedPath);

        active.Switch(null);

        Assert.Equal(FitsAllGames, vm.Check.StatusText);
        Assert.Empty(vm.Check.Targets);
        Assert.Equal(ClassificationStatus.Ready, vm.Check.ClassificationStatus);

        // Unknown-adapter reclassification is covered by the isolated ArchiveCheckViewModel test above: the full page
        // throws for an unsupported adapter, so it is deliberately not exercised here.
        Assert.Equal(@"C:\Downloads\Suit.zip", Assert.Single(stager.Staged)); // never staged again
        Assert.Single(stager.Discarded); // the one temporary copy was discarded exactly once
        Assert.False(vm.Install.InstallAvailable);
        Assert.False(vm.Install.CanPreviewInstall);
        Assert.False(vm.Installed.HasPending);
        Assert.False(vm.Installed.HasResults);
    }

    [Fact]
    public async Task Unrecognised_archive_says_nothing_will_be_installed()
    {
        var odd = Result(ScanVerdict.NotChecked, fileCount: 0) with
        {
            Files = [new StagedFile(@"Mod\Engine.ini", 10, new string('c', 64), FileRisk.Data)],
        };
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => odd });

        await vm.Check.CheckAsync(@"C:\Odd.zip");

        Assert.Equal(ClassificationStatus.Unknown, vm.Check.ClassificationStatus);
        Assert.Contains("Nothing will be installed", vm.Check.StatusText, StringComparison.Ordinal);
        Assert.Empty(vm.Check.Targets);
    }

    [Fact]
    public async Task A_check_started_from_another_page_while_one_is_running_is_refused_and_the_running_one_finishes()
    {
        // The Downloads and Nexus pages call CheckAsync directly, past the page's busy guard. Before CQA-02 a second check
        // replaced the running one's cancellation source; the first to finish disposed it and set it to null, and the
        // second then threw NullReferenceException inside the shell's async void handler, which closes the app.
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var stager = new FakeStager
        {
            OnStage = _ =>
            {
                started.Set();
                release.Wait(TimeSpan.FromSeconds(30));
                return Result(ScanVerdict.NoThreatsDetected, fileCount: 3);
            },
        };
        var vm = TestShell.CreateMyMods(stager);

        var first = vm.Check.CheckAsync(@"C:\Downloads\First.zip");
        Assert.True(started.Wait(TimeSpan.FromSeconds(30)));
        Assert.True(vm.IsBusy);

        var second = await vm.Check.CheckAsync(@"C:\Downloads\Second.zip");
        release.Set();
        var firstChecked = await first;

        Assert.False(second);
        Assert.True(firstChecked);
        Assert.Equal(@"C:\Downloads\First.zip", Assert.Single(stager.Staged));
        Assert.Equal("First.zip", vm.Check.ReportTitle);
        Assert.Equal(3, vm.Check.Files.Count);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task A_refused_check_says_so_on_the_page_until_the_next_check()
    {
        // CQA-02: a refused check only went to the log, so after switching to My Mods the user saw nothing happen.
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var stager = new FakeStager
        {
            OnStage = _ =>
            {
                started.Set();
                release.Wait(TimeSpan.FromSeconds(30));
                return Result(ScanVerdict.NoThreatsDetected);
            },
        };
        var vm = TestShell.CreateMyMods(stager);
        var first = vm.Check.CheckAsync(@"C:\Downloads\First.zip");
        Assert.True(started.Wait(TimeSpan.FromSeconds(30)));

        Assert.False(await vm.Check.CheckAsync(@"C:\Downloads\Second.zip"));

        Assert.True(vm.Check.HasNotice);
        Assert.Equal("Second.zip wasn't checked because something else is running in My Mods. It's kept: check it again from the Downloads page when this finishes.", vm.Check.Notice);

        release.Set();
        await first;
        Assert.True(vm.Check.HasNotice); // still there after the running check finishes

        Assert.True(await vm.Check.CheckAsync(@"C:\Downloads\Second.zip"));
        Assert.False(vm.Check.HasNotice);
        Assert.Equal(string.Empty, vm.Check.Notice);
    }

    [Fact]
    public void My_Mods_page_hosts_the_archive_check()
    {
        var shell = TestShell.Create();
        Assert.Same(shell.MyMods, shell.Pages.Single(p => p.Key == PageKey.MyMods).Body);
    }
}
