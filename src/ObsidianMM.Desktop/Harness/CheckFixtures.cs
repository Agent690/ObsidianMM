using System.IO;
using ObsidianMM.Core.Games;
using ObsidianMM.Games.Steam;

namespace ObsidianMM.Desktop.Harness;

/// <summary>Paths of the synthetic archives used by the CI checks and screenshots.</summary>
internal sealed record ArchiveFixtures(string ScriptMod, string Traversal, string PakMod, string Options, string Ue4ss, string StellarBladePak);

/// <summary>Synthetic, clearly fake game folders used only by the CI screenshot run.</summary>
internal static class CheckFixtures
{
    public static IReadOnlyList<IGameDetector> CreateDetectors(string scratchRoot)
    {
        var steam = Path.Combine(scratchRoot, "FixtureSteam");
        var apps = Path.Combine(steam, "steamapps");
        var game = Path.Combine(apps, "common", "BlackMythWukong");
        Directory.CreateDirectory(Path.Combine(game, "b1", "Binaries", "Win64"));
        Directory.CreateDirectory(Path.Combine(game, "b1", "Content", "Paks"));
        File.WriteAllText(Path.Combine(game, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"), "fixture, not a real game");
        Directory.CreateDirectory(Path.Combine(game, "b1", "Content", "Paks", "~mods"));
        File.WriteAllText(Path.Combine(game, "b1", "Content", "Paks", "~mods", "ExampleMod_P.pak"), "placed by hand earlier");

        // A second supported game in the same library (Phase 18), clearly a fixture as well.
        var sb = Path.Combine(apps, "common", "StellarBlade");
        Directory.CreateDirectory(Path.Combine(sb, "SB", "Binaries", "Win64"));
        Directory.CreateDirectory(Path.Combine(sb, "SB", "Content", "Paks", "~mods"));
        File.WriteAllText(Path.Combine(sb, "SB", "Binaries", "Win64", "SB-Win64-Shipping.exe"), "fixture, not a real game");
        File.WriteAllText(Path.Combine(apps, "appmanifest_3489700.acf"), """
            "AppState"
            {
                "appid" "3489700"
                "installdir" "StellarBlade"
                "buildid" "fixture"
            }
            """);

        var escaped = steam.Replace("\\", "\\\\", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(apps, "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
                "0" { "path" "{{escaped}}" }
            }
            """);
        File.WriteAllText(Path.Combine(apps, "appmanifest_2358720.acf"), """
            "AppState"
            {
                "appid" "2358720"
                "installdir" "BlackMythWukong"
                "buildid" "fixture"
            }
            """);

        return [new SteamDetector(new FixedSteamRootLocator(steam))];
    }

    /// <summary>Synthetic archives for checks and screenshots. None contain real mod content.</summary>
    public static ArchiveFixtures CreateArchives(string scratchRoot)
    {
        var dir = Path.Combine(scratchRoot, "FixtureArchives");
        Directory.CreateDirectory(dir);

        var script = Zip(dir, "ScriptMod-fixture.zip",
            ("ExampleMod/b1/Content/Paks/~mods/ExampleMod_P.pak", new string('p', 20_000)),
            ("ExampleMod/Readme.txt", "Synthetic fixture archive used by ObsidianMM CI."),
            ("ExampleMod/ue4ss/Mods/Example/main.lua", "-- fixture"),
            ("ExampleMod/Setup.exe", "not a real program"));

        var traversal = Zip(dir, "Traversal-fixture.zip",
            ("Mod/ok.pak", "x"),
            ("../../Windows/evil.dll", "x"));

        var pak = Zip(dir, "PakMod-fixture.zip",
            ("PakMod/b1/Content/Paks/~mods/ExampleMod_P.pak", new string('q', 30_000)),
            ("PakMod/b1/Content/Paks/~mods/ExampleMod_P.utoc", "toc"),
            ("PakMod/b1/Content/Paks/~mods/ExampleMod_P.ucas", "cas"),
            ("PakMod/Readme.txt", "Synthetic fixture."),
            ("PakMod/preview.png", "not really a png"));

        var options = Zip(dir, "Options-fixture.zip",
            ("Option A - Dark/Cloak_P.pak", "dark"),
            ("Option B - Light/Cloak_P.pak", "light"));

        // A synthetic framework in the current UE4SS layout (text stand-ins, not the real framework).
        var ue4ss = Zip(dir, "UE4SS-fixture.zip",
            ("dwmapi.dll", "fixture proxy, not a real DLL"),
            ("ue4ss/UE4SS.dll", "fixture framework, not a real DLL"),
            ("ue4ss/UE4SS-settings.ini", "[General]"),
            ("ue4ss/Mods/mods.txt", "Keybinds : 1"));

        var stellarBlade = Zip(dir, "SuitMod-StellarBlade-fixture.zip",
            ("SuitMod/SB/Content/Paks/~mods/SuitMod_P.pak", new string('s', 12_000)),
            ("SuitMod/Readme.txt", "Synthetic Stellar Blade fixture."));

        return new ArchiveFixtures(script, traversal, pak, options, ue4ss, stellarBlade);
    }

    private static string Zip(string dir, string name, params (string Entry, string Content)[] entries)
    {
        var path = Path.Combine(dir, name);
        using var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create);
        foreach (var (entry, content) in entries)
        {
            Add(zip, entry, content);
        }

        return path;
    }

    private static void Add(System.IO.Compression.ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    public static void TryDelete(string root)
    {
        try
        {
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: a leftover temp folder is harmless.
        }
    }
}
