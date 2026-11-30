using System.Globalization;
using System.Runtime.Versioning;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Games.Steam;

/// <summary>Supplies candidate Steam client folders. Read-only.</summary>
public interface ISteamRootLocator
{
    IReadOnlyList<string> FindSteamRoots();
}

/// <summary>Fixed roots, used by tests and by self-check (empty).</summary>
public sealed class FixedSteamRootLocator(params string[] roots) : ISteamRootLocator
{
    public IReadOnlyList<string> FindSteamRoots() => roots;
}

/// <summary>Reads the Steam client path from the current user's registry (HKCU\Software\Valve\Steam\SteamPath).</summary>
[SupportedOSPlatform("windows")]
public sealed class RegistrySteamRootLocator : ISteamRootLocator
{
    public IReadOnlyList<string> FindSteamRoots()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam", writable: false);
        if (key?.GetValue("SteamPath") is string path && !string.IsNullOrWhiteSpace(path))
        {
            return [path.Replace('/', '\\')];
        }

        return [];
    }
}

/// <summary>
/// Finds Steam installs by reading <c>steamapps\libraryfolders.vdf</c> and <c>appmanifest_&lt;appid&gt;.acf</c>.
/// Only the profile's own app ID is looked at; nothing else in the library is read.
/// </summary>
public sealed class SteamDetector(ISteamRootLocator locator) : IGameDetector
{
    private const int MaxLibraries = 64;

    public DetectionSource Source => DetectionSource.Steam;

    public IReadOnlyList<GameCandidate> Detect(GameProfile profile, ICollection<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(warnings);
        if (profile.SteamAppId is not int appId)
        {
            return [];
        }

        var results = new List<GameCandidate>();
        foreach (var library in FindLibraries(warnings))
        {
            var manifestPath = Path.Combine(library, "steamapps", string.Create(CultureInfo.InvariantCulture, $"appmanifest_{appId}.acf"));
            if (!File.Exists(manifestPath))
            {
                continue;
            }

            KvNode manifest;
            try
            {
                manifest = KeyValuesParser.ParseFile(manifestPath)["AppState"]
                    ?? throw new KeyValuesFormatException("Missing AppState.");
            }
            catch (Exception ex) when (ex is KeyValuesFormatException or IOException or UnauthorizedAccessException)
            {
                warnings.Add($"Skipped a Steam manifest that could not be read ({ex.Message}).");
                continue;
            }

            var installDir = manifest.GetString("installdir");
            if (string.IsNullOrWhiteSpace(installDir) || !IsSimpleFolderName(installDir))
            {
                warnings.Add("Skipped a Steam manifest with an unusable install folder name.");
                continue;
            }

            var root = Path.Combine(library, "steamapps", "common", installDir);
            results.Add(new GameCandidate(
                profile.AdapterId,
                root,
                [DetectionSource.Steam],
                manifest.GetString("buildid"),
                InstallValidator.Validate(profile, root)));
        }

        return results;
    }

    private IEnumerable<string> FindLibraries(ICollection<string> warnings)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var steamRoot in locator.FindSteamRoots())
        {
            if (!Path.IsPathFullyQualified(steamRoot) || !Directory.Exists(steamRoot))
            {
                continue;
            }

            if (seen.Add(Normalize(steamRoot)))
            {
                yield return steamRoot;
            }

            var vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf))
            {
                continue;
            }

            KvNode? folders = null;
            try
            {
                folders = KeyValuesParser.ParseFile(vdf)["libraryfolders"];
            }
            catch (Exception ex) when (ex is KeyValuesFormatException or IOException or UnauthorizedAccessException)
            {
                warnings.Add($"Steam library list could not be read ({ex.Message}).");
            }

            if (folders is null)
            {
                continue;
            }

            foreach (var (_, entry) in folders.Children.Take(MaxLibraries))
            {
                // Modern format: "0" { "path" "D:\\SteamLibrary" ... }. Legacy format: "1" "D:\\SteamLibrary".
                var path = entry.Value ?? entry.GetString("path");
                if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
                {
                    continue;
                }

                if (!Directory.Exists(path))
                {
                    warnings.Add($"A Steam library folder is not available (drive disconnected?): {path}");
                    continue;
                }

                if (seen.Add(Normalize(path)))
                {
                    yield return path;
                }
            }
        }
    }

    /// <summary>installdir must be a single folder name, so a crafted manifest cannot point outside steamapps\common.</summary>
    private static bool IsSimpleFolderName(string name) =>
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
        && name.IndexOfAny(['\\', '/', ':']) < 0
        && name is not ("." or "..")
        && name.Trim() == name;

    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
