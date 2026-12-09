using System.Diagnostics;
using ObsidianMM.Games;

namespace ObsidianMM.Integration.Tests.Games;

/// <summary>BUG-040: one game folder must not be registered twice under different spellings.</summary>
public sealed class FolderIdentityTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ObsidianMM.Tests", "folderid-" + Guid.NewGuid().ToString("N"));

    public FolderIdentityTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        // Remove the junction first so the recursive delete never walks through it.
        var link = Path.Combine(_root, "Link");
        if (Directory.Exists(link))
        {
            Directory.Delete(link);
        }

        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Same_spelling_and_letter_case_are_the_same_folder()
    {
        var game = Directory.CreateDirectory(Path.Combine(_root, "Real", "BlackMythWukong")).FullName;

        Assert.True(FolderIdentity.IsSameFolder(game, game.ToUpperInvariant() + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void Different_folders_are_not_the_same()
    {
        var a = Directory.CreateDirectory(Path.Combine(_root, "A")).FullName;
        var b = Directory.CreateDirectory(Path.Combine(_root, "B")).FullName;

        Assert.False(FolderIdentity.IsSameFolder(a, b));
    }

    [Fact]
    public void Missing_folders_fall_back_to_comparing_paths()
    {
        var missing = Path.Combine(_root, "Gone", "Game");

        Assert.True(FolderIdentity.IsSameFolder(missing, missing.ToUpperInvariant()));
        Assert.False(FolderIdentity.IsSameFolder(missing, Path.Combine(_root, "Gone", "Other")));
    }

    [Fact]
    public void A_junction_on_the_way_names_the_same_folder()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var game = Directory.CreateDirectory(Path.Combine(_root, "Real", "BlackMythWukong")).FullName;
        var link = Path.Combine(_root, "Link");
        Run($"/c mklink /J \"{link}\" \"{Path.Combine(_root, "Real")}\"");

        Assert.True(FolderIdentity.IsSameFolder(game, Path.Combine(link, "BlackMythWukong")));
    }

    [Fact]
    public void A_short_8dot3_name_names_the_same_folder()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var game = Directory.CreateDirectory(Path.Combine(_root, "Black Myth Wukong Long Folder")).FullName;
        var shortName = Run($"/c for %I in (\"{game}\") do @echo %~sI").Trim();
        if (string.Equals(shortName, game, StringComparison.OrdinalIgnoreCase) || !shortName.Contains('~', StringComparison.Ordinal))
        {
            return; // Short names are turned off on this volume; nothing to test.
        }

        Assert.True(FolderIdentity.IsSameFolder(game, shortName));
    }

    private static string Run(string arguments)
    {
        var psi = new ProcessStartInfo("cmd.exe", arguments) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
        using var process = Process.Start(psi)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
        return output;
    }
}
