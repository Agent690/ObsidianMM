using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ObsidianMM.Core.Profiles;

/// <summary>
/// Portable profile metadata (Phase 16): which mods, which versions (by archive SHA-256), enabled or not, where they came
/// from, and declared relationships. It never contains archives, file paths, commands or anything that runs. Imported
/// files are untrusted: <see cref="ProfileManifests.Parse"/> accepts only this exact, bounded shape.
/// </summary>
public sealed record ProfileManifest(string Game, string Name, bool IsTest, DateTimeOffset ExportedUtc, IReadOnlyList<ManifestMod> Mods);

/// <param name="Key">An id that is only meaningful inside this file, used by <see cref="Requires"/> and <see cref="IncompatibleWith"/>.</param>
public sealed record ManifestMod(
    string Key,
    string Name,
    string? VersionLabel,
    string ArchiveSha256,
    bool Enabled,
    ManifestNexusFile? Nexus,
    IReadOnlyList<string> Requires,
    IReadOnlyList<string> IncompatibleWith);

public sealed record ManifestNexusFile(string Game, long ModId, long FileId);

public sealed class ProfileManifestException(string message) : Exception(message);

public static partial class ProfileManifests
{
    public const string Format = "obsidianmm-profile";
    public const int CurrentVersion = 1;
    public const int MaxBytes = 1024 * 1024;
    public const int MaxMods = 2000;
    public const int MaxRelationsPerMod = 50;

    private static readonly string[] TopLevel = ["format", "version", "game", "name", "isTest", "exportedUtc", "mods"];
    private static readonly string[] ModFields = ["key", "name", "versionLabel", "archiveSha256", "enabled", "nexus", "requires", "incompatibleWith"];
    private static readonly string[] NexusFields = ["game", "modId", "fileId"];

    public static string Serialize(ProfileManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        Validate(manifest);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("format", Format);
            writer.WriteNumber("version", CurrentVersion);
            writer.WriteString("game", manifest.Game);
            writer.WriteString("name", manifest.Name);
            writer.WriteBoolean("isTest", manifest.IsTest);
            writer.WriteString("exportedUtc", manifest.ExportedUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            writer.WriteStartArray("mods");
            foreach (var mod in manifest.Mods)
            {
                writer.WriteStartObject();
                writer.WriteString("key", mod.Key);
                writer.WriteString("name", mod.Name);
                if (mod.VersionLabel is not null)
                {
                    writer.WriteString("versionLabel", mod.VersionLabel);
                }

                writer.WriteString("archiveSha256", mod.ArchiveSha256);
                writer.WriteBoolean("enabled", mod.Enabled);
                if (mod.Nexus is { } nexus)
                {
                    writer.WriteStartObject("nexus");
                    writer.WriteString("game", nexus.Game);
                    writer.WriteNumber("modId", nexus.ModId);
                    writer.WriteNumber("fileId", nexus.FileId);
                    writer.WriteEndObject();
                }

                WriteKeys(writer, "requires", mod.Requires);
                WriteKeys(writer, "incompatibleWith", mod.IncompatibleWith);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Parses and validates untrusted text. Throws <see cref="ProfileManifestException"/> with a plain reason.</summary>
    public static ProfileManifest Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (Encoding.UTF8.GetByteCount(json) > MaxBytes)
        {
            throw new ProfileManifestException("The file is too large for a profile (over 1 MB).");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8, AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow });
        }
        catch (JsonException)
        {
            throw new ProfileManifestException("This is not a valid profile file (it is not well-formed JSON).");
        }

        using (document)
        {
            var root = document.RootElement;
            Object(root, "the file", TopLevel);
            if (Str(root, "format") != Format)
            {
                throw new ProfileManifestException("This is not an ObsidianMM profile file.");
            }

            if (Int(root, "version") is not CurrentVersion)
            {
                throw new ProfileManifestException($"This profile file has format version {Int(root, "version")}; this ObsidianMM reads version {CurrentVersion}.");
            }

            if (!root.TryGetProperty("mods", out var modsElement) || modsElement.ValueKind != JsonValueKind.Array)
            {
                throw new ProfileManifestException("The profile file has no list of mods.");
            }

            if (modsElement.GetArrayLength() > MaxMods)
            {
                throw new ProfileManifestException($"The profile lists more than {MaxMods} mods.");
            }

            var mods = new List<ManifestMod>();
            foreach (var item in modsElement.EnumerateArray())
            {
                Object(item, "a mod entry", ModFields);
                ManifestNexusFile? nexus = null;
                if (item.TryGetProperty("nexus", out var n) && n.ValueKind != JsonValueKind.Null)
                {
                    Object(n, "a Nexus entry", NexusFields);
                    nexus = new ManifestNexusFile(Str(n, "game"), Long(n, "modId"), Long(n, "fileId"));
                }

                mods.Add(new ManifestMod(
                    Str(item, "key"),
                    Str(item, "name"),
                    OptionalString(item, "versionLabel"),
                    Str(item, "archiveSha256"),
                    Bool(item, "enabled"),
                    nexus,
                    Keys(item, "requires"),
                    Keys(item, "incompatibleWith")));
            }

            var exported = DateTimeOffset.TryParse(Str(root, "exportedUtc"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var when)
                ? when
                : throw new ProfileManifestException("The export date is not valid.");
            var manifest = new ProfileManifest(Str(root, "game"), Str(root, "name"), root.TryGetProperty("isTest", out var t) && t.ValueKind == JsonValueKind.True,
                exported, mods);
            Validate(manifest);
            return manifest;
        }
    }

    /// <summary>The rules both directions share: bounded, plain text; known keys; valid hashes; no requirement cycles.</summary>
    public static void Validate(ProfileManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        Text(manifest.Game, "game", 64, GameId());
        Text(manifest.Name, "profile name", 60);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mod in manifest.Mods)
        {
            Text(mod.Key, "mod key", 32, KeyPattern());
            if (!keys.Add(mod.Key))
            {
                throw new ProfileManifestException($"The mod key \"{mod.Key}\" is used twice.");
            }

            Text(mod.Name, "mod name", 200);
            if (mod.VersionLabel is not null)
            {
                Text(mod.VersionLabel, "version", 64);
            }

            if (!Sha256().IsMatch(mod.ArchiveSha256))
            {
                throw new ProfileManifestException($"{mod.Name}: the archive hash is not a SHA-256 value.");
            }

            if (mod.Nexus is { } nexus)
            {
                Text(nexus.Game, "Nexus game", 64, GameId());
                if (nexus.ModId <= 0 || nexus.FileId <= 0)
                {
                    throw new ProfileManifestException($"{mod.Name}: the Nexus Mods ids are not valid.");
                }
            }

            if (mod.Requires.Count + mod.IncompatibleWith.Count > MaxRelationsPerMod)
            {
                throw new ProfileManifestException($"{mod.Name} lists too many relationships.");
            }
        }

        var index = manifest.Mods.Select((m, i) => (m.Key, i)).ToDictionary(x => x.Key, x => (long)x.i, StringComparer.Ordinal);
        var relations = new List<ModRelation>();
        foreach (var mod in manifest.Mods)
        {
            foreach (var (other, kind) in mod.Requires.Select(k => (k, ModRelationKind.Requires)).Concat(mod.IncompatibleWith.Select(k => (k, ModRelationKind.Incompatible))))
            {
                if (!index.TryGetValue(other, out var target))
                {
                    throw new ProfileManifestException($"{mod.Name} refers to a mod that is not in the file (\"{other}\").");
                }

                if (other == mod.Key)
                {
                    throw new ProfileManifestException($"{mod.Name} refers to itself.");
                }

                relations.Add(new ModRelation(index[mod.Key], target, kind));
            }
        }

        if (ModGraph.FindCycle(relations) is { } cycle)
        {
            throw new ProfileManifestException("The requirements in this profile form a cycle: "
                + string.Join(" → ", cycle.Select(i => manifest.Mods[(int)i].Name)) + ".");
        }
    }

    // ───────────────────────────── JSON helpers ─────────────────────────────

    private static void Object(JsonElement element, string what, string[] allowed)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new ProfileManifestException($"The profile file is not valid: {what} is not an object.");
        }

        foreach (var property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
            {
                throw new ProfileManifestException($"The profile file contains an unknown field \"{Clip(property.Name)}\" in {what}, so it was not imported.");
            }
        }
    }

    private static string Str(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw new ProfileManifestException($"The profile file is missing \"{name}\".");

    private static string? OptionalString(JsonElement element, string name) =>
        !element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null ? null
        : value.ValueKind == JsonValueKind.String ? value.GetString()
        : throw new ProfileManifestException($"\"{name}\" must be text.");

    private static int? Int(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    private static long Long(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)
            ? number
            : throw new ProfileManifestException($"\"{name}\" must be a whole number.");

    private static bool Bool(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : throw new ProfileManifestException($"\"{name}\" must be true or false.");

    private static List<string> Keys(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return [];
        }

        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > MaxRelationsPerMod)
        {
            throw new ProfileManifestException($"\"{name}\" must be a short list of mod keys.");
        }

        return value.EnumerateArray().Select(k => k.ValueKind == JsonValueKind.String
            ? k.GetString()!
            : throw new ProfileManifestException($"\"{name}\" must contain mod keys.")).ToList();
    }

    private static void WriteKeys(Utf8JsonWriter writer, string name, IReadOnlyList<string> keys)
    {
        if (keys.Count == 0)
        {
            return;
        }

        writer.WriteStartArray(name);
        foreach (var key in keys)
        {
            writer.WriteStringValue(key);
        }

        writer.WriteEndArray();
    }

    private static void Text(string value, string what, int max, Regex? pattern = null)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max || value.Any(char.IsControl) || (pattern is not null && !pattern.IsMatch(value)))
        {
            throw new ProfileManifestException($"The {what} \"{Clip(value)}\" is not valid.");
        }
    }

    private static string Clip(string? value) => value is null ? string.Empty : new string(value.Take(40).Where(c => !char.IsControl(c)).ToArray());

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,63}\\z", RegexOptions.CultureInvariant, 100)]
    private static partial Regex GameId();

    [GeneratedRegex("^[A-Za-z0-9_-]{1,32}\\z", RegexOptions.CultureInvariant, 100)]
    private static partial Regex KeyPattern();

    [GeneratedRegex("^[0-9a-f]{64}\\z", RegexOptions.CultureInvariant, 100)]
    private static partial Regex Sha256();
}
