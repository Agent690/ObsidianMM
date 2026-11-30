using ObsidianMM.Core.Games;
using ObsidianMM.Games;
using ObsidianMM.Games.Steam;

namespace ObsidianMM.Integration.Tests.Games;

public sealed class DetectionTests : IDisposable
{
    private readonly GameFixture _fx = new();

    public void Dispose() => _fx.Dispose();

    private static KnownInstallation Known(long id, string root, DetectionSource source = DetectionSource.Steam) =>
        new(id, GameFixture.Wukong.AdapterId, root, source, null);

    [Fact]
    public void Steam_install_in_a_secondary_library_is_found_with_build_id()
    {
        var lib1 = Path.Combine(_fx.Root, "EmptyLibrary");
        Directory.CreateDirectory(Path.Combine(lib1, "steamapps"));
        var game = _fx.AddSteamLibrary("SteamLibrary", buildId: "987");
        _fx.WriteLibraryFolders(lib1, Path.Combine(_fx.Root, "SteamLibrary"));

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], []);

        var found = Assert.Single(result.NewCandidates);
        Assert.Equal(game, found.RootPath);
        Assert.Equal(new[] { DetectionSource.Steam }, found.Sources);
        Assert.Equal("987", found.BuildId);
        Assert.True(found.Validation.IsValid);
        Assert.Empty(result.AmbiguousAdapters);
    }

    [Fact]
    public void Epic_install_is_found_by_display_name_and_validated()
    {
        var game = _fx.AddEpicInstall("BlackMythWukong");
        _fx.AddEpicInstall("SomethingElse", displayName: "Another Game");

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], []);

        var found = Assert.Single(result.NewCandidates);
        Assert.Equal(game, found.RootPath);
        Assert.Equal(new[] { DetectionSource.Epic }, found.Sources);
    }

    [Fact]
    public void Manifest_pointing_to_a_missing_folder_is_reported_as_not_usable()
    {
        _fx.AddSteamLibrary("SteamLibrary", withGameFiles: false);
        _fx.WriteLibraryFolders(Path.Combine(_fx.Root, "SteamLibrary"));

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], []);

        Assert.Empty(result.NewCandidates);
        var bad = Assert.Single(result.InvalidCandidates);
        Assert.Contains("does not exist", bad.Validation.Problems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Folder_without_the_game_executable_is_not_usable()
    {
        var game = _fx.AddSteamLibrary("SteamLibrary");
        File.Delete(Path.Combine(game, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"));
        _fx.WriteLibraryFolders(Path.Combine(_fx.Root, "SteamLibrary"));

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], []);

        var bad = Assert.Single(result.InvalidCandidates);
        Assert.Contains(bad.Validation.Problems, p => p.Contains("b1-Win64-Shipping.exe", StringComparison.Ordinal));
    }

    [Fact]
    public void Two_valid_installs_are_ambiguous_and_nothing_is_chosen()
    {
        _fx.AddSteamLibrary("SteamLibrary");
        _fx.WriteLibraryFolders(Path.Combine(_fx.Root, "SteamLibrary"));
        _fx.AddEpicInstall("BlackMythWukong");

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], []);

        Assert.Equal(2, result.NewCandidates.Count);
        Assert.Equal(new[] { GameFixture.Wukong.AdapterId }, result.AmbiguousAdapters);
    }

    [Fact]
    public void Same_folder_from_two_launchers_in_different_case_is_one_candidate()
    {
        var game = _fx.AddSteamLibrary("SteamLibrary");
        _fx.WriteLibraryFolders(Path.Combine(_fx.Root, "SteamLibrary"));
        // Epic manifest points at the Steam folder with different letter case.
        var manifest = $$"""{ "DisplayName": "Black Myth: Wukong", "InstallLocation": "{{(OperatingSystem.IsWindows() ? game.ToUpperInvariant() : game).Replace("\\", "\\\\", StringComparison.Ordinal)}}" }""";
        File.WriteAllText(Path.Combine(_fx.EpicManifests, "x.item"), manifest);

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], []);

        var found = Assert.Single(result.NewCandidates);
        Assert.Equal(2, found.Sources.Count);
        Assert.Empty(result.AmbiguousAdapters);
    }

    [Fact]
    public void Confirmed_install_still_present_is_reported_present_not_new()
    {
        var game = _fx.AddSteamLibrary("SteamLibrary");
        _fx.WriteLibraryFolders(Path.Combine(_fx.Root, "SteamLibrary"));

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], [Known(1, game)]);

        var check = Assert.Single(result.Known);
        Assert.Equal(InstallationStatus.Present, check.Status);
        Assert.Empty(result.NewCandidates);
    }

    [Fact]
    public void Moved_install_is_detected_but_not_applied()
    {
        var oldRoot = Path.Combine(_fx.Root, "OldDrive", "BlackMythWukong"); // never created: the game was moved away
        var newRoot = _fx.AddSteamLibrary("NewLibrary");
        _fx.WriteLibraryFolders(Path.Combine(_fx.Root, "NewLibrary"));

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], [Known(7, oldRoot)]);

        var check = Assert.Single(result.Known);
        Assert.Equal(InstallationStatus.Moved, check.Status);
        Assert.Equal(newRoot, check.NewRootPath);
        Assert.Equal(oldRoot, check.Installation.RootPath); // scanner suggests; it never rewrites
        Assert.Empty(result.NewCandidates);
    }

    [Fact]
    public void Missing_install_with_no_replacement_is_reported_missing()
    {
        var oldRoot = Path.Combine(_fx.Root, "Gone", "BlackMythWukong");

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], [Known(3, oldRoot, DetectionSource.Manual)]);

        var check = Assert.Single(result.Known);
        Assert.Equal(InstallationStatus.Missing, check.Status);
        Assert.Null(check.NewRootPath);
    }

    [Fact]
    public void Missing_install_with_two_possible_replacements_is_not_guessed()
    {
        _fx.AddSteamLibrary("SteamLibrary");
        _fx.WriteLibraryFolders(Path.Combine(_fx.Root, "SteamLibrary"));
        _fx.AddEpicInstall("BlackMythWukong");

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], [Known(3, Path.Combine(_fx.Root, "Gone"))]);

        var check = Assert.Single(result.Known);
        Assert.Equal(InstallationStatus.Missing, check.Status);
        Assert.Contains(check.Problems, p => p.Contains("Several possible", StringComparison.Ordinal));
        Assert.Equal(2, result.NewCandidates.Count);
    }

    [Fact]
    public void Disconnected_library_drive_produces_a_warning_not_a_failure()
    {
        _fx.WriteLibraryFolders(Path.Combine(_fx.Root, "UnpluggedDrive"));

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], []);

        Assert.Contains(result.Warnings, w => w.Contains("not available", StringComparison.Ordinal));
        Assert.Empty(result.NewCandidates);
    }

    [Theory]
    [InlineData("..\\..\\Windows")]
    [InlineData("C:\\Windows")]
    [InlineData("a/b")]
    [InlineData("..")]
    public void Crafted_installdir_cannot_escape_steamapps_common(string installDir)
    {
        var apps = Path.Combine(_fx.Root, "Lib", "steamapps");
        Directory.CreateDirectory(apps);
        File.WriteAllText(Path.Combine(apps, "appmanifest_2358720.acf"),
            $"\"AppState\" {{ \"installdir\" \"{installDir.Replace("\\", "\\\\", StringComparison.Ordinal)}\" }}");
        _fx.WriteLibraryFolders(Path.Combine(_fx.Root, "Lib"));

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], []);

        Assert.Empty(result.NewCandidates);
        Assert.Empty(result.InvalidCandidates);
        Assert.Contains(result.Warnings, w => w.Contains("unusable install folder", StringComparison.Ordinal));
    }

    [Fact]
    public void Malformed_launcher_files_are_skipped_with_warnings()
    {
        File.WriteAllText(Path.Combine(_fx.SteamRoot, "steamapps", "libraryfolders.vdf"), "\"libraryfolders\" { \"0\" { \"path\" ");
        File.WriteAllText(Path.Combine(_fx.EpicManifests, "broken.item"), "{ not json");
        File.WriteAllBytes(Path.Combine(_fx.EpicManifests, "huge.item"), new byte[2 * 1024 * 1024]);

        var result = _fx.CreateScanner().Scan([GameFixture.Wukong], []);

        Assert.Empty(result.NewCandidates);
        Assert.True(result.Warnings.Count >= 3, string.Join(" | ", result.Warnings));
    }

    [Fact]
    public void No_launchers_installed_returns_an_empty_result()
    {
        var scanner = new GameScanner([new SteamDetector(new FixedSteamRootLocator(Path.Combine(_fx.Root, "NoSteam"))), new ObsidianMM.Games.Epic.EpicDetector(null)]);

        var result = scanner.Scan([GameFixture.Wukong], []);

        Assert.Empty(result.NewCandidates);
        Assert.Empty(result.Warnings);
    }
}

public sealed class ManualValidationTests : IDisposable
{
    private readonly GameFixture _fx = new();

    public void Dispose() => _fx.Dispose();

    [Fact]
    public void Valid_manual_folder_is_accepted_and_normalised()
    {
        var game = GameFixture.CreateGameFiles(Path.Combine(_fx.Root, "Games", "Wukong"));

        var candidate = GameScanner.ValidateManual(GameFixture.Wukong, game + Path.DirectorySeparatorChar);

        Assert.True(candidate.Validation.IsValid);
        Assert.Equal(game, candidate.RootPath);
        Assert.Equal(new[] { DetectionSource.Manual }, candidate.Sources);
    }

    [Fact]
    public void Picking_a_subfolder_suggests_the_real_root()
    {
        var game = GameFixture.CreateGameFiles(Path.Combine(_fx.Root, "Games", "Wukong"));

        var candidate = GameScanner.ValidateManual(GameFixture.Wukong, Path.Combine(game, "b1", "Binaries"));

        Assert.False(candidate.Validation.IsValid);
        Assert.Equal(game, candidate.Validation.SuggestedRoot);
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative\\folder")]
    [InlineData("\\\\?\\C:\\Games")]
    public void Unsafe_or_relative_paths_are_rejected(string path)
    {
        var candidate = GameScanner.ValidateManual(GameFixture.Wukong, path);
        Assert.False(candidate.Validation.IsValid);
        Assert.Null(candidate.Validation.SuggestedRoot);
    }

    [Fact]
    public void Unrelated_folder_is_rejected_without_a_suggestion()
    {
        var other = Path.Combine(_fx.Root, "Documents");
        Directory.CreateDirectory(other);

        var candidate = GameScanner.ValidateManual(GameFixture.Wukong, other);

        Assert.False(candidate.Validation.IsValid);
        Assert.Null(candidate.Validation.SuggestedRoot);
        Assert.Equal(2, candidate.Validation.Problems.Count);
    }

    [Fact]
    public void Junction_to_a_real_game_is_refused()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var game = GameFixture.CreateGameFiles(Path.Combine(_fx.Root, "Real"));
        var link = Path.Combine(_fx.Root, "Link");
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{game}\"") { CreateNoWindow = true, UseShellExecute = false };
        using (var p = System.Diagnostics.Process.Start(psi)!)
        {
            p.WaitForExit();
            Assert.Equal(0, p.ExitCode);
        }

        var candidate = GameScanner.ValidateManual(GameFixture.Wukong, link);

        Assert.False(candidate.Validation.IsValid);
        Assert.Contains("link or junction", candidate.Validation.Problems[0], StringComparison.Ordinal);
    }
}

public class KeyValuesParserTests
{
    [Fact]
    public void Parses_nested_values_comments_and_escapes()
    {
        var root = KeyValuesParser.Parse("""
            // comment
            "libraryfolders"
            {
                "0" { "path" "D:\\SteamLibrary" "apps" { "2358720" "123" } }
                "1"  "E:\\Legacy"
            }
            """);

        var folders = root["libraryfolders"]!;
        Assert.Equal(@"D:\SteamLibrary", folders["0"]!.GetString("path"));
        Assert.Equal("123", folders["0"]!["apps"]!.GetString("2358720"));
        Assert.Equal(@"E:\Legacy", folders.GetString("1"));
        Assert.Equal(@"D:\SteamLibrary", folders["0"]!.GetString("PATH")); // keys are case-insensitive
    }

    [Theory]
    [InlineData("\"a\" {")]
    [InlineData("\"a\" \"b")]
    [InlineData("}")]
    [InlineData("\"a\"")]
    [InlineData("\"a\" }")]
    public void Malformed_input_throws_a_format_error(string text) =>
        Assert.Throws<KeyValuesFormatException>(() => KeyValuesParser.Parse(text));

    [Fact]
    public void Deep_nesting_is_rejected_without_stack_overflow()
    {
        var text = string.Concat(Enumerable.Repeat("\"k\" { ", 10_000)) + string.Concat(Enumerable.Repeat("} ", 10_000));
        Assert.Throws<KeyValuesFormatException>(() => KeyValuesParser.Parse(text));
    }

    [Fact]
    public void Oversized_values_are_rejected() =>
        Assert.Throws<KeyValuesFormatException>(() => KeyValuesParser.Parse("\"k\" \"" + new string('x', 10_000) + "\""));
}
