using System.Text.Json;
using ObsidianMM.Core.Games;
using ObsidianMM.Games;
using ObsidianMM.Games.Epic;
using ObsidianMM.Games.Steam;

namespace ObsidianMM.Integration.Tests.Games;

/// <summary>
/// Builds fake Steam and Epic layouts in a temp folder. Game files are tiny placeholders; no real game is used.
/// </summary>
public sealed class GameFixture : IDisposable
{
    public GameFixture()
    {
        Root = Path.Combine(Path.GetTempPath(), "ObsidianMM.Tests", "games-" + Guid.NewGuid().ToString("N"));
        SteamRoot = Path.Combine(Root, "Steam");
        EpicManifests = Path.Combine(Root, "EpicManifests");
        Directory.CreateDirectory(Path.Combine(SteamRoot, "steamapps"));
        Directory.CreateDirectory(EpicManifests);
    }

    public string Root { get; }

    public string SteamRoot { get; }

    public string EpicManifests { get; }

    public static GameProfile Wukong => GameProfiles.BlackMythWukong;

    /// <summary>Creates the required Wukong files under <paramref name="gameRoot"/>.</summary>
    public static string CreateGameFiles(string gameRoot)
    {
        Directory.CreateDirectory(Path.Combine(gameRoot, "b1", "Binaries", "Win64"));
        Directory.CreateDirectory(Path.Combine(gameRoot, "b1", "Content", "Paks"));
        File.WriteAllText(Path.Combine(gameRoot, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"), "fixture");
        return gameRoot;
    }

    /// <summary>Creates the required Stellar Blade files under <paramref name="gameRoot"/>.</summary>
    public static string CreateStellarBladeFiles(string gameRoot)
    {
        Directory.CreateDirectory(Path.Combine(gameRoot, "SB", "Binaries", "Win64"));
        Directory.CreateDirectory(Path.Combine(gameRoot, "SB", "Content", "Paks"));
        File.WriteAllText(Path.Combine(gameRoot, "SB", "Binaries", "Win64", "SB-Win64-Shipping.exe"), "fixture");
        return gameRoot;
    }

    /// <summary>Adds a Stellar Blade appmanifest (app 3489700) and game files to an existing or new Steam library.</summary>
    public string AddSteamStellarBlade(string name, string buildId = "654321")
    {
        var apps = Path.Combine(Root, name, "steamapps");
        Directory.CreateDirectory(apps);
        File.WriteAllText(Path.Combine(apps, "appmanifest_3489700.acf"), $$"""
            "AppState"
            {
                "appid"      "3489700"
                "name"       "Stellar Blade"
                "installdir" "StellarBlade"
                "buildid"    "{{buildId}}"
            }
            """);
        return CreateStellarBladeFiles(Path.Combine(apps, "common", "StellarBlade"));
    }

    /// <summary>Writes libraryfolders.vdf listing the given library folders (modern format).</summary>
    public void WriteLibraryFolders(params string[] libraries)
    {
        var entries = string.Join("\n", libraries.Select((lib, i) =>
            $"\t\"{i}\"\n\t{{\n\t\t\"path\"\t\t\"{Escape(lib)}\"\n\t\t\"label\"\t\t\"\"\n\t}}"));
        File.WriteAllText(Path.Combine(SteamRoot, "steamapps", "libraryfolders.vdf"), $"\"libraryfolders\"\n{{\n{entries}\n}}\n");
    }

    /// <summary>Creates a Steam library containing an appmanifest for Wukong; optionally creates the game files.</summary>
    public string AddSteamLibrary(string name, bool withGameFiles = true, string installDir = "BlackMythWukong", string buildId = "123456")
    {
        var library = Path.Combine(Root, name);
        var apps = Path.Combine(library, "steamapps");
        Directory.CreateDirectory(apps);
        File.WriteAllText(Path.Combine(apps, "appmanifest_2358720.acf"), $$"""
            "AppState"
            {
                "appid"      "2358720"
                "name"       "Black Myth: Wukong"
                "installdir" "{{Escape(installDir)}}"
                "buildid"    "{{buildId}}"
            }
            """);

        var gameRoot = Path.Combine(apps, "common", installDir);
        if (withGameFiles)
        {
            CreateGameFiles(gameRoot);
        }

        return gameRoot;
    }

    public string AddEpicInstall(string folderName, string displayName = "Black Myth: Wukong", bool withGameFiles = true, Func<string, string>? createFiles = null)
    {
        var gameRoot = Path.Combine(Root, "EpicGames", folderName);
        if (withGameFiles)
        {
            (createFiles ?? CreateGameFiles)(gameRoot);
        }

        var manifest = new Dictionary<string, object>
        {
            ["FormatVersion"] = 0,
            ["DisplayName"] = displayName,
            ["InstallLocation"] = gameRoot,
            ["AppName"] = "fixture-app",
            ["AppVersionString"] = "1.0.fixture",
        };
        File.WriteAllText(Path.Combine(EpicManifests, Guid.NewGuid().ToString("N") + ".item"), JsonSerializer.Serialize(manifest));
        return gameRoot;
    }

    public GameScanner CreateScanner() =>
        new([new SteamDetector(new FixedSteamRootLocator(SteamRoot)), new EpicDetector(EpicManifests)]);

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            foreach (var dir in Directory.EnumerateDirectories(Root, "*", SearchOption.AllDirectories)
                         .Where(d => new DirectoryInfo(d).LinkTarget is not null).ToList())
            {
                Directory.Delete(dir);
            }

            Directory.Delete(Root, recursive: true);
        }
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
}
