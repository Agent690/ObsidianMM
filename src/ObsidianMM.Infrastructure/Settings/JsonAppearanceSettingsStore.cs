using System.Text.Json;
using System.Text.Json.Serialization;
using ObsidianMM.Core.Appearance;

namespace ObsidianMM.Infrastructure.Settings;

/// <summary>
/// Stores appearance preferences as a small JSON file in the app data folder
/// (default <c>%LOCALAPPDATA%\ObsidianMM\appearance.json</c>).
/// Cosmetic settings only; the SQLite Settings table arrives with Phase 04 storage.
/// </summary>
public sealed class JsonAppearanceSettingsStore : IAppearanceSettingsStore
{
    public const string FileName = "appearance.json";

    /// <summary>Settings files larger than this are treated as invalid rather than parsed.</summary>
    private const long MaxFileBytes = 64 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private readonly string _directory;

    public JsonAppearanceSettingsStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException("Settings directory must be an absolute path.", nameof(directory));
        }

        _directory = directory;
    }

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ObsidianMM");

    public string FilePath => Path.Combine(_directory, FileName);

    /// <summary>
    /// Set when the last <see cref="Load"/> found a file it could not use. The file is left untouched
    /// so the user can inspect it; it is only replaced when settings are next saved.
    /// </summary>
    public string? LastLoadProblem { get; private set; }

    public AppearanceSettings Load()
    {
        LastLoadProblem = null;

        try
        {
            var info = new FileInfo(FilePath);
            if (!info.Exists)
            {
                return AppearanceSettings.Default;
            }

            if (info.Length > MaxFileBytes)
            {
                LastLoadProblem = "Appearance settings file is too large; defaults are used.";
                return AppearanceSettings.Default;
            }

            using var stream = info.OpenRead();
            var dto = JsonSerializer.Deserialize<AppearanceDto>(stream, JsonOptions);
            if (dto is null)
            {
                LastLoadProblem = "Appearance settings file is empty; defaults are used.";
                return AppearanceSettings.Default;
            }

            return new AppearanceSettings(
                dto.ThemeId ?? ThemeCatalog.DefaultId,
                dto.GlowIntensity ?? AppearanceSettings.DefaultGlow,
                dto.ReducedEffects ?? false,
                dto.UiScale ?? AppearanceSettings.DefaultUiScale,
                dto.Compact ?? false,
                Enum.TryParse<AppearanceDetail>(dto.DisplayDetail, ignoreCase: true, out var detail) ? detail : AppearanceSettings.Default.DisplayDetail).Normalize();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            LastLoadProblem = $"Appearance settings could not be read ({ex.GetType().Name}); defaults are used.";
            return AppearanceSettings.Default;
        }
    }

    /// <summary>Writes to a temporary file in the same folder, then replaces the old file, so a crash never leaves half a file.</summary>
    public void Save(AppearanceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized = settings.Normalize();

        Directory.CreateDirectory(_directory);
        var temp = Path.Combine(_directory, $"{FileName}.{Guid.NewGuid():N}.tmp");

        try
        {
            var dto = new AppearanceDto
            {
                SchemaVersion = 1,
                ThemeId = normalized.ThemeId,
                GlowIntensity = normalized.GlowIntensity,
                ReducedEffects = normalized.ReducedEffects,
                UiScale = normalized.UiScale,
                Compact = normalized.Compact,
                DisplayDetail = normalized.DisplayDetail.ToString(),
            };

            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, dto, JsonOptions);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, FilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    private sealed class AppearanceDto
    {
        public int SchemaVersion { get; set; }

        public string? ThemeId { get; set; }

        public int? GlowIntensity { get; set; }

        public bool? ReducedEffects { get; set; }

        /// <summary>Interface size in percent. Missing in files saved before it existed; those get the default.</summary>
        public int? UiScale { get; set; }

        /// <summary>Compact spacing. Missing in files saved before it existed; those stay comfortable.</summary>
        public bool? Compact { get; set; }

        /// <summary>Old settings keep all the appearance options visible.</summary>
        public string? DisplayDetail { get; set; }
    }
}
