using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Text;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;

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

        Assert.False(vm.HasReport);
        Assert.Contains("never changes your archive or your game", vm.Explanation, StringComparison.Ordinal);
        Assert.False(vm.Install.InstallAvailable);
        Assert.False(vm.Install.CanPreviewInstall);
    }

    [Fact]
    public async Task Report_lists_files_and_the_temporary_copy_is_always_discarded()
    {
        var stager = new FakeStager { OnStage = _ => Result(ScanVerdict.NoThreatsDetected, fileCount: 3, excluded: 1) };
        var vm = TestShell.CreateMyMods(stager);

        await vm.CheckAsync(@"C:\Downloads\Cool.zip");

        Assert.True(vm.HasReport);
        Assert.False(vm.HasError);
        Assert.Equal("Cool.zip", vm.ReportTitle);
        Assert.Equal(3, vm.Files.Count);
        Assert.Single(vm.Excluded);
        Assert.Contains("3 files", vm.Summary, StringComparison.Ordinal);
        Assert.Contains("no threats detected", vm.ScanText, StringComparison.Ordinal);
        Assert.Contains("does not prove", vm.ScanText, StringComparison.Ordinal);
        Assert.Single(stager.Discarded);
    }

    [Theory]
    [InlineData(ScanVerdict.Unavailable, "not available")]
    [InlineData(ScanVerdict.Failed, "did not complete")]
    [InlineData(ScanVerdict.NotChecked, "Not scanned")]
    public async Task Missing_or_failed_scans_are_stated_plainly(ScanVerdict verdict, string expected)
    {
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => Result(verdict) });

        await vm.CheckAsync(@"C:\x.zip");

        Assert.Contains(expected, vm.ScanText, StringComparison.Ordinal);
        Assert.Equal(verdict, vm.Verdict);
    }

    [Fact]
    public async Task Code_in_the_archive_shows_a_warning()
    {
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => Result(ScanVerdict.NoThreatsDetected, withCode: true) });

        await vm.CheckAsync(@"C:\x.zip");

        Assert.True(vm.HasCodeWarning);
        Assert.Contains(vm.Files, f => f.Risk == "Code");
    }

    [Fact]
    public async Task Refused_archive_shows_the_reason_and_entry()
    {
        var vm = TestShell.CreateMyMods(new FakeStager
        {
            OnStage = _ => throw new ArchiveRejectedException(RejectReason.UnsafePath, "Unsafe name in archive.", "../evil.dll"),
        });

        await vm.CheckAsync(@"C:\bad.zip");

        Assert.True(vm.HasError);
        Assert.Contains("../evil.dll", vm.ErrorText, StringComparison.Ordinal);
        Assert.Contains("Nothing from it was kept", vm.Summary, StringComparison.Ordinal);
        Assert.Empty(vm.Files);
    }

    [Fact]
    public async Task A_new_check_clears_the_previous_report()
    {
        var stager = new FakeStager { OnStage = _ => Result(ScanVerdict.NoThreatsDetected, fileCount: 5) };
        var vm = TestShell.CreateMyMods(stager);
        await vm.CheckAsync(@"C:\a.zip");

        stager.OnStage = _ => throw new ArchiveRejectedException(RejectReason.Encrypted, "Password-protected archives are not supported.");
        await vm.CheckAsync(@"C:\b.zip");

        Assert.Empty(vm.Files);
        Assert.Null(vm.Verdict);
        Assert.True(vm.HasError);
    }

    [Fact]
    public void Cancelled_file_picker_does_nothing()
    {
        var stager = new FakeStager();
        var vm = TestShell.CreateMyMods(stager, new FakeFilePicker(null));

        vm.CheckArchiveCommand.Execute(null);

        Assert.False(vm.HasReport);
        Assert.Empty(stager.Discarded);
    }

    [Fact]
    public async Task Long_file_lists_are_truncated_for_display()
    {
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => Result(ScanVerdict.NotChecked, fileCount: MyModsViewModel.MaxRowsShown + 5) });

        await vm.CheckAsync(@"C:\big.zip");

        Assert.Equal(MyModsViewModel.MaxRowsShown, vm.Files.Count);
        Assert.True(vm.IsTruncated);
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

        await vm.CheckAsync(@"C:\Cool.zip");

        Assert.Equal(ClassificationStatus.Ready, vm.ClassificationStatus);
        Assert.Equal("PAK mod", vm.KindText);
        Assert.StartsWith("Recognised for Black Myth: Wukong", vm.StatusText, StringComparison.Ordinal);
        Assert.Equal(new[] { @"→ b1\Content\Paks\~mods\file0.pak", @"→ b1\Content\Paks\~mods\file1.pak" }, vm.Targets);
        Assert.Contains(vm.Notes, n => n.Contains("_P", StringComparison.Ordinal)); // missing _P suffix warning
        Assert.False(vm.HasConflicts); // no conflict scanner in this test
    }

    [Fact]
    public async Task Without_a_game_the_report_names_every_game_the_archive_fits_and_shows_no_paths()
    {
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => Result(ScanVerdict.NoThreatsDetected, fileCount: 2) });

        await vm.CheckAsync(@"C:\Cool.zip");

        Assert.Equal(ClassificationStatus.Ready, vm.ClassificationStatus);
        Assert.Equal("PAK mod", vm.KindText);
        Assert.Equal("Fits Black Myth: Wukong, Stellar Blade. Choose the game on the Games page to see exactly where its files would go.", vm.StatusText);
        Assert.Empty(vm.Targets);
        Assert.DoesNotContain("Recognised for", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unrecognised_archive_says_nothing_will_be_installed()
    {
        var odd = Result(ScanVerdict.NotChecked, fileCount: 0) with
        {
            Files = [new StagedFile(@"Mod\Engine.ini", 10, new string('c', 64), FileRisk.Data)],
        };
        var vm = TestShell.CreateMyMods(new FakeStager { OnStage = _ => odd });

        await vm.CheckAsync(@"C:\Odd.zip");

        Assert.Equal(ClassificationStatus.Unknown, vm.ClassificationStatus);
        Assert.Contains("Nothing will be installed", vm.StatusText, StringComparison.Ordinal);
        Assert.Empty(vm.Targets);
    }

    [Fact]
    public void My_Mods_page_hosts_the_archive_check()
    {
        var shell = TestShell.Create();
        Assert.Same(shell.MyMods, shell.Pages.Single(p => p.Key == PageKey.MyMods).Body);
    }
}
