using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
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

    // ───────────────────────────── Frameworks (Phase 15) ─────────────────────────────

    private const string Win64 = @"b1\Binaries\Win64";

    [Fact]
    public void Ue4ss_in_its_current_layout_is_a_framework_next_to_the_executable()
    {
        var c = Classify(@"UE4SS_v3\dwmapi.dll", @"UE4SS_v3\ue4ss\UE4SS.dll", @"UE4SS_v3\ue4ss\UE4SS-settings.ini",
            @"UE4SS_v3\ue4ss\Mods\mods.txt", @"UE4SS_v3\ue4ss\Mods\BPModLoaderMod\Scripts\main.lua", @"UE4SS_v3\README.md");

        Assert.Equal(PackageKind.Framework, c.Kind);
        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal(5, c.Files.Count);
        Assert.Contains(c.Files, f => f.TargetRelativePath == $@"{Win64}\dwmapi.dll");
        Assert.Contains(c.Files, f => f.TargetRelativePath == $@"{Win64}\ue4ss\Mods\mods.txt"); // Inside the layout, text files belong to it.
        Assert.Contains(@"UE4SS_v3\README.md", c.Ignored);
        Assert.Contains(c.Warnings, w => w.Contains("framework", StringComparison.Ordinal));
        Assert.Contains(c.Warnings, warning => warning.StartsWith("Unverified game-loaded code.", StringComparison.Ordinal));
        Assert.Equal("ue4ss", DeployRoots.Role(GameProfiles.BlackMythWukong, c.Files.Select(f => f.TargetRelativePath)).Provides!.Id);
        Assert.Equal(Win64, DeployRoots.For(GameProfiles.BlackMythWukong, c.Files.Select(f => f.TargetRelativePath)));
    }

    [Fact]
    public void Ue4ss_packed_with_the_game_path_maps_the_same_way()
    {
        var c = Classify(@"b1\Binaries\Win64\dwmapi.dll", @"b1\Binaries\Win64\ue4ss\UE4SS.dll");

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal(new[] { $@"{Win64}\dwmapi.dll", $@"{Win64}\ue4ss\UE4SS.dll" }, c.Files.Select(f => f.TargetRelativePath).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_older_ue4ss_layout_is_refused_with_an_explanation()
    {
        var c = Classify(@"ue4ss\dwmapi.dll", @"ue4ss\UE4SS.dll", @"ue4ss\Mods\mods.txt");

        Assert.Equal(PackageKind.Framework, c.Kind);
        Assert.Equal(ClassificationStatus.Unsupported, c.Status);
        Assert.Empty(c.Files);
        Assert.Contains(c.Problems, p => p.Contains("older layout", StringComparison.Ordinal));
    }

    [Fact]
    public void A_framework_bundled_with_other_files_stops()
    {
        var c = Classify(@"dwmapi.dll", @"ue4ss\UE4SS.dll", @"Cool_P.pak");

        Assert.Equal(ClassificationStatus.Unknown, c.Status);
        Assert.Empty(c.Files);
        Assert.Contains(c.Problems, p => p.Contains("Cool_P.pak", StringComparison.Ordinal));
    }

    [Fact]
    public void A_proxy_dll_without_the_framework_folder_is_not_a_framework()
    {
        var c = Classify(@"dwmapi.dll", @"other.dll");

        Assert.Equal(ClassificationStatus.Unsupported, c.Status);
        Assert.Empty(c.Files);
    }

    [Fact]
    public void CSharpLoader_is_a_framework()
    {
        var c = Classify(@"version.dll", @"CSharpLoader\CSharpManager.bin", @"CSharpLoader\CSharpModBase.dll", @"CSharpLoader\0Harmony.dll", @"CSharpLoader\b1cs.ini");

        Assert.Equal(PackageKind.Framework, c.Kind);
        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Contains(c.Files, f => f.TargetRelativePath == $@"{Win64}\version.dll");
        Assert.Equal("csharploader", DeployRoots.Role(GameProfiles.BlackMythWukong, c.Files.Select(f => f.TargetRelativePath)).Provides!.Id);
    }

    [Fact]
    public void CSharpLoader_release_with_a_LICENSE_file_is_a_framework()
    {
        // BUG-038: the B1CSharpLoader 1.2.0 release (Nexus, Oct 2026) ships a LICENSE file with no extension next to its
        // b1 folder. It is documentation, but it was treated as an unknown file, so the whole framework was refused.
        var c = Classify(
            @"B1CSharpLoader-1.2.0\LICENSE",
            @"B1CSharpLoader-1.2.0\README.md",
            @"B1CSharpLoader-1.2.0\openmods.nexus_opensourcemods.txt",
            @"B1CSharpLoader-1.2.0\b1\Binaries\Win64\version.dll",
            @"B1CSharpLoader-1.2.0\b1\Binaries\Win64\CSharpLoader\CSharpManager.bin",
            @"B1CSharpLoader-1.2.0\b1\Binaries\Win64\CSharpLoader\CSharpModBase.dll",
            @"B1CSharpLoader-1.2.0\b1\Binaries\Win64\CSharpLoader\b1cs.ini");

        Assert.Equal(PackageKind.Framework, c.Kind);
        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Contains(@"B1CSharpLoader-1.2.0\LICENSE", c.Ignored);
        Assert.DoesNotContain(c.Files, f => f.TargetRelativePath.EndsWith("LICENSE", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("LICENSE")]
    [InlineData("LICENCE")]
    [InlineData("COPYING")]
    [InlineData("NOTICE")]
    [InlineData("README")]
    public void Common_documentation_files_without_an_extension_do_not_stop_a_pak_mod(string name)
    {
        var c = Classify(@"Mod\Cloak_P.pak", @"Mod\" + name);

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Contains(@"Mod\" + name, c.Ignored);
    }

    [Fact]
    public void Other_files_without_an_extension_still_stop_the_install()
    {
        var c = Classify(@"Mod\Cloak_P.pak", @"Mod\payload");

        Assert.NotEqual(ClassificationStatus.Ready, c.Status);
        Assert.Empty(c.Files);
    }

    [Fact]
    public void Lua_mod_goes_into_the_ue4ss_mods_folder_and_needs_ue4ss()
    {
        var c = Classify(@"Mod\ue4ss\Mods\Cool\Scripts\main.lua", @"Mod\ue4ss\Mods\Cool\enabled.txt", @"Mod\readme.txt");

        Assert.Equal(PackageKind.ScriptMod, c.Kind);
        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal("ue4ss", Assert.Single(c.Requirements).Id);
        Assert.Contains(c.Files, f => f.TargetRelativePath == $@"{Win64}\ue4ss\Mods\Cool\Scripts\main.lua");
        Assert.Contains(c.Files, f => f.TargetRelativePath == $@"{Win64}\ue4ss\Mods\Cool\enabled.txt");
        Assert.DoesNotContain(c.Warnings, w => w.Contains("enabled.txt", StringComparison.Ordinal));
        Assert.Equal($@"{Win64}\ue4ss\Mods", DeployRoots.For(GameProfiles.BlackMythWukong, c.Files.Select(f => f.TargetRelativePath)));
        Assert.Equal("ue4ss", DeployRoots.Role(GameProfiles.BlackMythWukong, c.Files.Select(f => f.TargetRelativePath)).Requires!.Id);
    }

    [Fact]
    public void Lua_mod_without_enabled_txt_is_installable_with_a_warning()
    {
        var c = Classify(@"Cool\Scripts\main.lua", @"Cool\Scripts\helper.lua");

        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal(2, c.Files.Count);
        Assert.Contains(c.Warnings, w => w.Contains("enabled.txt", StringComparison.Ordinal));
    }

    [Fact]
    public void Ue4ss_cpp_mod_is_a_script_mod()
    {
        var c = Classify(@"Cool\dlls\main.dll", @"Cool\enabled.txt");

        Assert.Equal(PackageKind.ScriptMod, c.Kind);
        Assert.Equal(ClassificationStatus.Ready, c.Status);
    }

    [Fact]
    public void Lua_mod_with_files_outside_its_folder_stops()
    {
        var c = Classify(@"Cool\Scripts\main.lua", @"ue4ss\Mods\mods.txt", @"Other\thing.dll");

        Assert.Equal(ClassificationStatus.Unknown, c.Status);
        Assert.Empty(c.Files);
    }

    [Fact]
    public void Lua_script_without_a_mod_folder_is_not_supported()
    {
        var c = Classify(@"Scripts\main.lua");

        Assert.Equal(PackageKind.ScriptMod, c.Kind);
        Assert.Equal(ClassificationStatus.Unsupported, c.Status);
    }

    [Fact]
    public void CSharp_mod_goes_into_the_csharploader_mods_folder()
    {
        var c = Classify(@"b1\Binaries\Win64\CSharpLoader\Mods\BlackMythMap\BlackMythMap.dll", @"b1\Binaries\Win64\CSharpLoader\Mods\BlackMythMap\config.json");

        Assert.Equal(PackageKind.CSharpMod, c.Kind);
        Assert.Equal(ClassificationStatus.Ready, c.Status);
        Assert.Equal("csharploader", Assert.Single(c.Requirements).Id);
        Assert.Contains(c.Files, f => f.TargetRelativePath == $@"{Win64}\CSharpLoader\Mods\BlackMythMap\BlackMythMap.dll");
    }

    [Fact]
    public void CSharp_mod_without_a_dll_stops()
    {
        var c = Classify(@"CSharpLoader\Mods\Cool\config.json");

        Assert.Equal(ClassificationStatus.Unknown, c.Status);
    }

    [Fact]
    public void Logic_mods_are_still_not_supported()
    {
        var c = Classify(@"Mod\b1\Content\Paks\LogicMods\Cool.pak");
        Assert.Equal(PackageKind.ScriptMod, c.Kind);
        Assert.Equal(ClassificationStatus.Unsupported, c.Status);
    }

    [Fact]
    public void Loose_native_code_is_not_supported()
    {
        var c = Classify(@"Cool\Cool.asi", @"Cool\Cool_P.pak");

        Assert.Equal(PackageKind.Framework, c.Kind);
        Assert.Equal(ClassificationStatus.Unsupported, c.Status);
        Assert.Empty(c.Files);
    }

    [Fact]
    public void A_profile_without_frameworks_does_not_recognise_them()
    {
        var plain = GameProfiles.BlackMythWukong with { Frameworks = [] };
        var c = Classifier.Classify(Staging(@"dwmapi.dll", @"ue4ss\UE4SS.dll"), plain);

        Assert.Equal(ClassificationStatus.Unsupported, c.Status);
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
