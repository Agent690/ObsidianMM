using ObsidianMM.Core.Archives;

namespace ObsidianMM.Core.Tests;

public class ArchivePathRulesTests
{
    [Theory]
    [InlineData("Mod/b1/Content/Paks/~mods/Cool_P.pak", @"Mod\b1\Content\Paks\~mods\Cool_P.pak")]
    [InlineData(@"Mod\file.txt", @"Mod\file.txt")]
    [InlineData("folder/", "folder")]
    [InlineData("Ünïcødé/名前.pak", "Ünïcødé\\名前.pak")]
    [InlineData("a.b.c/d e.txt", @"a.b.c\d e.txt")]
    public void Accepts_ordinary_relative_paths(string input, string expected)
    {
        Assert.Equal(expected, ArchivePathRules.Normalize(input, out var reason));
        Assert.Null(reason);
    }

    [Theory]
    [InlineData("../evil.dll")]
    [InlineData("Mod/../../evil.dll")]
    [InlineData("Mod/./file.txt")]
    [InlineData(@"..\evil.dll")]
    [InlineData("/etc/passwd")]
    [InlineData(@"\Windows\evil.dll")]
    [InlineData(@"C:\Windows\evil.dll")]
    [InlineData("C:evil.dll")]
    [InlineData(@"\\server\share\evil.dll")]
    [InlineData(@"\\?\C:\evil.dll")]
    [InlineData("file.txt:hidden")]
    [InlineData("CON")]
    [InlineData("Mod/con.txt")]
    [InlineData("Mod/LPT1.pak")]
    [InlineData("Mod/COM9")]
    [InlineData("Mod/COM0.pak")]
    [InlineData("Mod/LPT0")]
    [InlineData("Mod/PACK~1/asset.pak")]
    [InlineData("Mod/nul.tar.gz")]
    [InlineData("trailingdot.")]
    [InlineData("trailingspace ")]
    [InlineData(" leadingspace")]
    [InlineData("Mod//double")]
    [InlineData("star*.pak")]
    [InlineData("quest?.pak")]
    [InlineData("pipe|.pak")]
    [InlineData("lt<.pak")]
    [InlineData("quote\".pak")]
    [InlineData("tab\tname")]
    [InlineData("")]
    public void Rejects_unsafe_names(string input)
    {
        Assert.Null(ArchivePathRules.Normalize(input, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Fact]
    public void Rejects_overlong_and_deep_paths()
    {
        Assert.Null(ArchivePathRules.Normalize(new string('a', 250), out _));
        Assert.Null(ArchivePathRules.Normalize(string.Join('/', Enumerable.Repeat("d", 40)), out _));
        Assert.Null(ArchivePathRules.Normalize(string.Join('/', Enumerable.Repeat("abcdefgh", 30)), out _));
    }

    [Fact]
    public void Rejects_invalid_unicode() =>
        Assert.Null(ArchivePathRules.Normalize("bad\uD800name", out _));

    [Fact]
    public void Composed_and_decomposed_forms_normalise_to_the_same_path()
    {
        var composed = ArchivePathRules.Normalize("caf\u00E9.pak", out _);
        var decomposed = ArchivePathRules.Normalize("cafe\u0301.pak", out _);
        Assert.Equal(composed, decomposed);
    }

    [Theory]
    [InlineData(@"Mod\File.PAK", @"mod\file.pak")]
    [InlineData("\uFF2D\uFF4F\uFF44.pak", "Mod.pak")] // full-width letters fold to the same key
    public void Collision_keys_match_for_names_windows_would_treat_alike(string a, string b) =>
        Assert.Equal(ArchivePathRules.CollisionKey(a), ArchivePathRules.CollisionKey(b));

    [Fact]
    public void Different_names_have_different_collision_keys() =>
        Assert.NotEqual(ArchivePathRules.CollisionKey(@"Mod\a.pak"), ArchivePathRules.CollisionKey(@"Mod\b.pak"));
}

public class FileTypePolicyTests
{
    [Theory]
    [InlineData(@"Mod\Setup.exe")]
    [InlineData(@"Mod\install.BAT")]
    [InlineData(@"Mod\run.ps1")]
    [InlineData(@"Mod\script.vbs")]
    [InlineData(@"Mod\Shortcut.lnk")]
    [InlineData(@"Mod\tweak.reg")]
    [InlineData(@"Mod\package.msi")]
    [InlineData(@"Mod\package.MSIXBUNDLE")]
    [InlineData(@"Mod\page.hta")]
    [InlineData(@"Mod\tool.jar")]
    [InlineData("Mod/item.chm")]
    [InlineData("Mod/item.iso")]
    [InlineData("Mod/item.img")]
    [InlineData("Mod/item.vhd")]
    [InlineData("Mod/item.vhdx")]
    [InlineData("Mod/item.appref-ms")]
    [InlineData("Mod/item.settingcontent-ms")]
    [InlineData("Mod/item.library-ms")]
    [InlineData("Mod/item.search-ms")]
    [InlineData("Mod/item.searchconnector-ms")]
    [InlineData("Mod/item.appinstaller")]
    [InlineData("Mod/item.diagcab")]
    public void Installers_and_scripts_are_blocked(string path) =>
        Assert.Equal(FileRisk.Blocked, FileTypePolicy.Classify(path));

    [Theory]
    [InlineData(@"Mod\dwmapi.dll")]
    [InlineData(@"Mod\plugin.ASI")]
    [InlineData(@"Mod\Scripts\main.lua")]
    public void Game_loaded_code_is_flagged(string path) =>
        Assert.Equal(FileRisk.GameLoadedCode, FileTypePolicy.Classify(path));

    [Theory]
    [InlineData(@"Mod\Cool_P.pak")]
    [InlineData(@"Mod\Cool_P.utoc")]
    [InlineData(@"Mod\Cool_P.ucas")]
    [InlineData(@"Mod\Readme.txt")]
    [InlineData(@"Mod\Engine.ini")]
    [InlineData(@"Mod\preview.png")]
    [InlineData(@"Mod\no_extension")]
    [InlineData(@"Mod.exe\data.pak")] // only the file's own extension counts
    public void Data_files_are_allowed(string path) =>
        Assert.Equal(FileRisk.Data, FileTypePolicy.Classify(path));
}

public class ScanReportTests
{
    [Theory]
    [InlineData(ScanVerdict.NoThreatsDetected, true)]
    [InlineData(ScanVerdict.ThreatDetected, false)]
    [InlineData(ScanVerdict.Unavailable, false)]
    [InlineData(ScanVerdict.Failed, false)]
    [InlineData(ScanVerdict.NotChecked, false)]
    public void Only_a_clean_completed_scan_allows_automation(ScanVerdict verdict, bool allowed) =>
        Assert.Equal(allowed, new ScanReport(verdict, "x", "", DateTimeOffset.UtcNow).AllowsAutomation);
}
