using System.Text.Json;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Games.Epic;

/// <summary>
/// Finds Epic Games Launcher installs from its manifest folder
/// (default <c>%ProgramData%\Epic\EpicGamesLauncher\Data\Manifests\*.item</c>).
/// Matches by display name, then requires the same file checks as any other install.
/// </summary>
public sealed class EpicDetector(string? manifestsDirectory) : IGameDetector
{
    private const long MaxManifestBytes = 1024 * 1024;
    private const int MaxManifests = 1000;

    public static string? DefaultManifestsDirectory
    {
        get
        {
            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            return string.IsNullOrEmpty(programData)
                ? null
                : Path.Combine(programData, "Epic", "EpicGamesLauncher", "Data", "Manifests");
        }
    }

    public DetectionSource Source => DetectionSource.Epic;

    public IReadOnlyList<GameCandidate> Detect(GameProfile profile, ICollection<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(warnings);

        if (profile.EpicDisplayNames.Count == 0 || manifestsDirectory is null || !Directory.Exists(manifestsDirectory))
        {
            return [];
        }

        var results = new List<GameCandidate>();
        foreach (var file in Directory.EnumerateFiles(manifestsDirectory, "*.item", SearchOption.TopDirectoryOnly).Take(MaxManifests))
        {
            var manifest = TryRead(file, warnings);
            if (manifest is null)
            {
                continue;
            }

            var (displayName, installLocation, version) = manifest.Value;
            if (!profile.EpicDisplayNames.Any(n => string.Equals(n, displayName, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(installLocation) || !Path.IsPathFullyQualified(installLocation))
            {
                warnings.Add("Skipped an Epic manifest without a usable install location.");
                continue;
            }

            results.Add(new GameCandidate(
                profile.AdapterId,
                installLocation,
                [DetectionSource.Epic],
                version,
                InstallValidator.Validate(profile, installLocation)));
        }

        return results;
    }

    private static (string? DisplayName, string? InstallLocation, string? Version)? TryRead(string file, ICollection<string> warnings)
    {
        try
        {
            var info = new FileInfo(file);
            if (info.Length > MaxManifestBytes)
            {
                warnings.Add("Skipped an oversized Epic manifest.");
                return null;
            }

            using var stream = info.OpenRead();
            using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 16, AllowTrailingCommas = true });
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return (Str(doc.RootElement, "DisplayName"), Str(doc.RootElement, "InstallLocation"), Str(doc.RootElement, "AppVersionString"));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            warnings.Add($"Skipped an Epic manifest that could not be read ({ex.GetType().Name}).");
            return null;
        }
    }

    private static string? Str(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
