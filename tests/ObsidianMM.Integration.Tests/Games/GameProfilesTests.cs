using System.Text.RegularExpressions;
using ObsidianMM.Core.Games;
using ObsidianMM.Games;

namespace ObsidianMM.Integration.Tests.Games;

/// <summary>
/// Shared rules every bundled game profile must follow. A new game added to <see cref="GameProfiles.All"/> is checked here
/// automatically: it cannot ship verified, overlap another game, or point outside its own project folder.
/// </summary>
public sealed class GameProfilesTests
{
    public static TheoryData<string> AdapterIds()
    {
        var data = new TheoryData<string>();
        foreach (var profile in GameProfiles.All)
        {
            data.Add(profile.AdapterId);
        }

        return data;
    }

    private static GameProfile Profile(string adapterId) => GameProfiles.Find(adapterId)!;

    [Fact]
    public void Ids_store_ids_and_nexus_domains_are_unique()
    {
        var all = GameProfiles.All;

        Assert.NotEmpty(all);
        Assert.Equal(all.Count, all.Select(p => p.AdapterId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(all.Count, all.Select(p => p.DisplayName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        var steam = all.Where(p => p.SteamAppId is not null).Select(p => p.SteamAppId).ToList();
        Assert.Equal(steam.Count, steam.Distinct().Count());
        var nexus = all.Where(p => p.NexusDomain is not null).Select(p => p.NexusDomain).ToList();
        Assert.Equal(nexus.Count, nexus.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        var epic = all.SelectMany(p => p.EpicDisplayNames).ToList();
        Assert.Equal(epic.Count, epic.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void No_game_folder_can_validate_as_two_games()
    {
        foreach (var a in GameProfiles.All)
        {
            foreach (var b in GameProfiles.All.Where(b => b != a))
            {
                // A folder that has all of a's required files must miss at least one of b's.
                Assert.False(b.RequiredFiles.All(f => a.RequiredFiles.Contains(f, StringComparer.OrdinalIgnoreCase)),
                    $"{b.DisplayName}'s required files are a subset of {a.DisplayName}'s.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(AdapterIds))]
    public void Profile_is_well_formed_and_never_ships_verified(string adapterId)
    {
        var p = Profile(adapterId);

        Assert.Matches(new Regex("^[a-z0-9]+(-[a-z0-9]+)*$"), p.AdapterId);
        Assert.False(p.IsVerified); // only the per-installation check may enable changes
        Assert.All(p.Frameworks, f => Assert.False(f.IsVerified));
        Assert.Same(p, GameProfiles.Find(p.AdapterId));
        if (p.NexusDomain is { } domain)
        {
            Assert.Same(p, GameProfiles.FindByNexusDomain(domain.ToUpperInvariant()));
        }

        Assert.NotEmpty(p.RequiredFiles);
        Assert.NotEmpty(p.RequiredDirectories);
        Assert.NotEmpty(p.ProcessNames);
        Assert.All(p.RequiredFiles.Concat(p.RequiredDirectories).Append(p.ModsRelativePath), AssertSafeRelative);
    }

    [Theory]
    [MemberData(nameof(AdapterIds))]
    public void Every_writable_path_stays_inside_the_games_project_folder(string adapterId)
    {
        var p = Profile(adapterId);
        var project = p.ModsRelativePath.Split('\\')[0] + "\\";

        Assert.Contains(p.RequiredDirectories, d => p.ModsRelativePath.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase));
        Assert.All(p.RequiredFiles, f => Assert.StartsWith(project, f, StringComparison.OrdinalIgnoreCase));
        Assert.All(p.Frameworks, f =>
        {
            AssertSafeRelative(f.InstallRelativePath);
            Assert.StartsWith(project, f.InstallRelativePath, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Theory]
    [MemberData(nameof(AdapterIds))]
    public void Save_locations_use_known_roots_and_unique_keys(string adapterId)
    {
        var p = Profile(adapterId);

        Assert.Equal(p.SaveRoots.Count, p.SaveRoots.Select(r => r.Key).Distinct(StringComparer.Ordinal).Count());
        Assert.All(p.SaveRoots, r =>
        {
            Assert.True(r.Template.StartsWith("{GameRoot}\\", StringComparison.Ordinal) || r.Template.StartsWith("{LocalAppData}\\", StringComparison.Ordinal),
                $"{r.Key} must start with {{GameRoot}} or {{LocalAppData}}: {r.Template}");
            Assert.DoesNotContain("..", r.Template, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(r.Description));
        });
    }

    private static void AssertSafeRelative(string path)
    {
        Assert.False(Path.IsPathRooted(path), path);
        Assert.DoesNotContain("..", path, StringComparison.Ordinal);
        Assert.DoesNotContain("/", path, StringComparison.Ordinal);
        Assert.False(path.EndsWith('\\'), path);
    }
}
