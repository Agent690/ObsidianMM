using System.Globalization;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Games.Steam;

/// <summary>
/// Reads the current Steam build ID of an install from <c>steamapps\appmanifest_&lt;app&gt;.acf</c>, which sits two folders
/// above a game installed in <c>steamapps\common\&lt;folder&gt;</c>. Returns null for non-Steam layouts or unreadable files.
/// </summary>
public sealed class SteamBuildReader : IGameBuildReader
{
    public string? ReadBuildId(GameProfile profile, string gameRoot)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.SteamAppId is not int appId || string.IsNullOrWhiteSpace(gameRoot))
        {
            return null;
        }

        var common = Directory.GetParent(Path.TrimEndingDirectorySeparator(gameRoot));
        var steamapps = common?.Parent;
        if (common is null || steamapps is null
            || !common.Name.Equals("common", StringComparison.OrdinalIgnoreCase)
            || !steamapps.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var manifest = Path.Combine(steamapps.FullName, string.Create(CultureInfo.InvariantCulture, $"appmanifest_{appId}.acf"));
        try
        {
            return File.Exists(manifest) ? KeyValuesParser.ParseFile(manifest)["AppState"]?.GetString("buildid") : null;
        }
        catch (Exception ex) when (ex is KeyValuesFormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
