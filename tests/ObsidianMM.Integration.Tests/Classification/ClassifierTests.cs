using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Integration.Tests.Deployment;

namespace ObsidianMM.Integration.Tests.Classification;

public class ClassifierTests
{
    private const string Mods = @"b1\Content\Paks\~mods";
    private static readonly UnrealPackageClassifier Classifier = new();

    private static ClassificationResult Classify(params string[] paths) =>
        Classifier.Classify(Staging(paths), GameProfiles.BlackMythWukong);

    private static StagingResult Staging(params string[] paths) => new(
        "id", @"C:\staging\id", ArchiveFormat.Zip,
        paths.Select((p, i) => new StagedFile(p, 100 + i, Convert.ToHexStringLower(BitConverter.GetBytes(i)).PadRight(64, '0'), FileTypePolicy.Classify(p))).ToList(),
        [], ScanReport.NotChecked("test"));

    [Fact]
    public void Single_pak_at_the_root_goes_into_mods()
    {
        var c = Classify("Cool_P.pak");

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal(PackageKind.PakMod, c.Kind);
        Assert.Equal($@"{Mods}\Cool_P.pak", Assert.Single(c.Files).TargetRelativePath);
    }

    [Fact]
    public void Full_game_path_keeps_the_part_after_mods()
    {
        var c = Classify(@"CoolMod\b1\Content\Paks\~mods\Sub\Cool_P.pak");

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal($@"{Mods}\Sub\Cool_P.pak", Assert.Single(c.Files).TargetRelativePath);
    }

    [Fact]
    public void Complete_iostore_set_is_ready()
    {
        var c = Classify(@"Mod\Cool_P.pak", @"Mod\Cool_P.utoc", @"Mod\Cool_P.ucas");

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal(PackageKind.IoStoreMod, c.Kind);
        Assert.Equal(3, c.Files.Count);
    }

    [Theory]
    [InlineData(".ucas")]
    [InlineData(".pak")]
    [InlineData(".utoc")]
    public void Incomplete_iostore_set_stops(string missing)
    {
        var files = new[] { ".pak", ".utoc", ".ucas" }.Where(e => e != missing).Select(e => @"Mod\Cool_P" + e).ToArray();

        var c = Classify(files);

        Assert.Equal(ClassificationStatus.Unknown, c.Status);
        Assert.Contains(c.Problems, p => p.Contains("Incomplete IoStore", StringComparison.Ordinal) && p.Contains(missing, StringComparison.Ordinal));
        Assert.Empty(c.Files);
    }

    [Fact]
    public void Documentation_is_ignored()
    {
        var c = Classify(@"Mod\Cool_P.pak", @"Mod\Readme.txt", @"Mod\preview.PNG", @"Mod\Changelog.md");

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal(3, c.Ignored.Count);
        Assert.Single(c.Files);
    }

    [Theory]
    [InlineData(@"Mod\Engine.ini")]
    [InlineData(@"Mod\config.json")]
    [InlineData(@"Mod\data.bin")]
    public void Unrecognised_files_stop_everything(string extra)
    {
        var c = Classify(@"Mod\Cool_P.pak", extra);

        Assert.Equal(ClassificationStatus.Unknown, c.Status);
        Assert.Contains(c.Problems, p => p.Contains(extra, StringComparison.Ordinal));
        Assert.False(c.CanInstall);
    }

    [Fact]
    public void Lua_mod_needs_ue4ss_and_is_not_supported_yet()
    {
        var c = Classify(@"Mod\ue4ss\Mods\Cool\Scripts\main.lua", @"Mod\ue4ss\Mods\Cool\enabled.txt");

        Assert.Equal(PackageKind.ScriptMod, c.Kind);
        Assert.Equal(ClassificationStatus.Unsupported, c.Status);
        Assert.Equal("ue4ss", Assert.Single(c.Requirements).Id);
    }

    [Fact]
    public void Logic_mods_are_script_mods()
    {
        var c = Classify(@"Mod\b1\Content\Paks\LogicMods\Cool.pak");
        Assert.Equal(PackageKind.ScriptMod, c.Kind);
        Assert.Equal(ClassificationStatus.Unsupported, c.Status);
    }

    [Fact]
    public void Native_code_is_a_framework_and_not_supported_yet()
    {
        var c = Classify(@"ue4ss\dwmapi.dll", @"ue4ss\UE4SS.dll", @"ue4ss\Cool_P.pak");

        Assert.Equal(PackageKind.Framework, c.Kind);
        Assert.Equal(ClassificationStatus.Unsupported, c.Status);
        Assert.Empty(c.Files);
    }

    [Fact]
    public void Archive_without_paks_is_unknown()
    {
        var c = Classify(@"Mod\Readme.txt");
        Assert.Equal(ClassificationStatus.Unknown, c.Status);
    }

    [Fact]
    public void Alternatives_with_the_same_file_name_are_an_exclusive_choice()
    {
        var c = Classify(@"Option A - Dark\Cloak_P.pak", @"Option B - Light\Cloak_P.pak");

        Assert.Equal(ClassificationStatus.NeedsChoice, c.Status);
        Assert.True(c.VariantsAreExclusive);
        Assert.Equal(new[] { "Option A - Dark", "Option B - Light" }, c.Variants.Select(v => v.Name));
        Assert.Single(c.Resolve([c.Variants[1].Id]));
    }

    [Fact]
    public void Separate_parts_with_different_names_can_be_combined()
    {
        var c = Classify(@"Main\Cool_P.pak", @"Optional\CoolExtra_P.pak");

        Assert.Equal(ClassificationStatus.NeedsChoice, c.Status);
        Assert.False(c.VariantsAreExclusive);
        Assert.Equal(2, c.Resolve(c.Variants.Select(v => v.Id).ToList()).Count);
    }

    [Fact]
    public void Option_names_drop_the_game_folder_suffix()
    {
        var c = Classify(@"OptionA\b1\Content\Paks\~mods\X_P.pak", @"OptionB\b1\Content\Paks\~mods\X_P.pak");
        Assert.Equal(new[] { "OptionA", "OptionB" }, c.Variants.Select(v => v.Name));
    }

    [Fact]
    public void Pak_meant_for_the_main_paks_folder_goes_into_mods_with_a_warning()
    {
        var c = Classify(@"Mod\b1\Content\Paks\Cool_P.pak");

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal($@"{Mods}\Cool_P.pak", Assert.Single(c.Files).TargetRelativePath);
        Assert.Contains(c.Warnings, w => w.Contains("main Paks folder", StringComparison.Ordinal));
    }

    [Fact]
    public void Missing_p_suffix_is_a_warning_not_a_stop()
    {
        var c = Classify(@"Mod\Cool.pak");

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Contains(c.Warnings, w => w.Contains("_P", StringComparison.Ordinal));
    }

    [Fact]
    public void Signature_without_its_pak_stops()
    {
        var c = Classify(@"Mod\Cool_P.pak", @"Mod\Other_P.sig");
        Assert.Equal(ClassificationStatus.Unknown, c.Status);
    }

    [Fact]
    public void Fingerprint_ignores_order_but_not_content()
    {
        var a = Classifier.Classify(Staging(@"Mod\A_P.pak", @"Mod\B_P.pak"), GameProfiles.BlackMythWukong);
        var reordered = Staging(@"Mod\A_P.pak", @"Mod\B_P.pak");
        reordered = reordered with { Files = reordered.Files.Reverse().ToList() };
        var b = Classifier.Classify(reordered, GameProfiles.BlackMythWukong);
        var changed = reordered with { Files = [reordered.Files[0] with { Sha256 = new string('f', 64) }, reordered.Files[1]] };

        Assert.Equal(a.Fingerprint, b.Fingerprint);
        Assert.NotEqual(a.Fingerprint, Classifier.Classify(changed, GameProfiles.BlackMythWukong).Fingerprint);
    }
}

public sealed class ConflictScannerTests : DeploymentFixture
{
    private static TargetFile Target(string path, string sha) => new(path, path, sha, 1);

    [Fact]
    public void Unmanaged_file_at_the_target_is_a_blocking_conflict()
    {
        var conflicts = new ConflictScanner(Store).Scan(Installation, DeployRoot,
            [Target(@"b1\Content\Paks\~mods\UserOwn_P.pak", new string('a', 64)), Target(@"b1\Content\Paks\~mods\Free_P.pak", new string('b', 64))]);

        var conflict = Assert.Single(conflicts);
        Assert.Equal(ConflictKind.UnmanagedFile, conflict.Kind);
        Assert.True(conflict.Blocks);
    }

    [Fact]
    public void Installed_mod_with_identical_or_different_content_is_reported()
    {
        var installed = Staged(@"b1\Content\Paks\~mods\Shared_P.pak", "same bytes");
        var coordinator = Coordinator();
        coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot, [installed]));
        var scanner = new ConflictScanner(Store);

        var same = Assert.Single(scanner.Scan(Installation, DeployRoot, [Target(installed.RelativePath, installed.Sha256)]));
        var different = Assert.Single(scanner.Scan(Installation, DeployRoot, [Target(installed.RelativePath, new string('c', 64))]));

        Assert.Equal(ConflictKind.SharedIdentical, same.Kind);
        Assert.False(same.Blocks);
        Assert.Equal(ConflictKind.OtherModDifferentContent, different.Kind);
        Assert.True(different.Blocks);
    }

    [Fact]
    public void Scanning_changes_nothing()
    {
        var before = Snapshot();
        new ConflictScanner(Store).Scan(Installation, DeployRoot, [Target(@"b1\Content\Paks\~mods\New_P.pak", new string('a', 64))]);
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public void Target_outside_the_mods_folder_is_reported_not_thrown()
    {
        var conflict = Assert.Single(new ConflictScanner(Store).Scan(Installation, DeployRoot,
            [Target(@"b1\Binaries\Win64\evil.dll", new string('a', 64))]));
        Assert.True(conflict.Blocks);
    }

    [Fact]
    public void Classifier_output_feeds_the_scanner_end_to_end()
    {
        var staging = new StagingResult("id", @"C:\s", ArchiveFormat.Zip,
            [new StagedFile(@"UserOwn\b1\Content\Paks\~mods\UserOwn_P.pak", 1, new string('d', 64), FileRisk.Data)], [], ScanReport.NotChecked(""));
        var c = new UnrealPackageClassifier().Classify(staging, GameProfiles.BlackMythWukong);

        var conflicts = new ConflictScanner(Store).Scan(Installation, GameProfiles.BlackMythWukong.ModsRelativePath, c.Files);

        Assert.Equal(ConflictKind.UnmanagedFile, Assert.Single(conflicts).Kind);
    }
}
