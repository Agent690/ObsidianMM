using System.Globalization;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Core.Updates;

namespace ObsidianMM.Deployment;

/// <summary>A mod listed in an imported profile that is not installed here.</summary>
public sealed record MissingMod(string Name, string? VersionLabel, Uri? NexusPage);

public sealed record ProfileImportResult(ModProfile Profile, int Matched, IReadOnlyList<MissingMod> Missing, IReadOnlyList<string> Notes);

/// <summary>Export and import of profile metadata (Phase 16). See <see cref="ProfileManifest"/>.</summary>
public interface IProfileTransfer
{
    string Export(long installationId, string adapterId, long profileId);

    /// <summary>Imports into a new, inactive profile. Nothing is installed, downloaded or switched.</summary>
    ProfileImportResult Import(long installationId, string adapterId, string json);
}

/// <summary>
/// Exports a profile as metadata only (no archives, no paths). Imports match mods by archive SHA-256 against what is
/// installed in this game, create a new inactive profile, and list what is missing with its Nexus Mods page if known.
/// Switching to the imported profile is a separate, previewed step.
/// </summary>
public sealed class ProfileTransfer(IProfileStore profiles, IModRepository mods, IModRelationStore relations, IProviderLinkStore? links = null,
    TimeProvider? time = null) : IProfileTransfer
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public string Export(long installationId, string adapterId, long profileId)
    {
        var profile = profiles.List(installationId).FirstOrDefault(p => p.Id == profileId)
            ?? throw new InvalidOperationException("This profile no longer exists.");
        var states = profiles.GetStates(profileId);
        var installed = mods.ListInstalled(installationId).Where(m => states.ContainsKey(m.ModVersionId) && m.Name != GameVerificationService.ProbeModName).ToList();
        var key = installed.ToDictionary(m => m.ModVersionId, m => "m" + m.ModVersionId.ToString(CultureInfo.InvariantCulture));
        var declared = relations.List(installationId);

        List<string> Keys(long modId, ModRelationKind kind) => declared
            .Where(r => r.Kind == kind && r.ModId == modId)
            .SelectMany(r => installed.Where(m => m.ModId == r.OtherModId).Select(m => key[m.ModVersionId]))
            .Distinct(StringComparer.Ordinal)
            .Take(ProfileManifests.MaxRelationsPerMod)
            .ToList();

        var list = installed.Select(m => new ManifestMod(
            key[m.ModVersionId],
            Trim(m.Name, 200),
            m.VersionLabel is { Length: > 0 } v ? Trim(v, 64) : null,
            m.ArchiveSha256,
            states[m.ModVersionId],
            links?.ForVersion(m.ModVersionId) is { Provider: ProviderFileRef.Nexus } source ? new ManifestNexusFile(source.GameDomain, source.ModId, source.FileId) : null,
            Keys(m.ModId, ModRelationKind.Requires),
            Keys(m.ModId, ModRelationKind.Incompatible))).ToList();

        // A requirement between two versions of the same mod is meaningless in the file; drop it rather than refuse the export.
        list = list.Select(m => m with
        {
            Requires = m.Requires.Where(k => k != m.Key).ToList(),
            IncompatibleWith = m.IncompatibleWith.Where(k => k != m.Key).ToList(),
        }).ToList();
        return ProfileManifests.Serialize(new ProfileManifest(adapterId, profile.Name, profile.IsTest, _time.GetUtcNow(), list));
    }

    public ProfileImportResult Import(long installationId, string adapterId, string json)
    {
        var manifest = ProfileManifests.Parse(json);
        if (!string.Equals(manifest.Game, adapterId, StringComparison.Ordinal))
        {
            throw new ProfileManifestException($"This profile is for another game ({manifest.Game}).");
        }

        var installed = mods.ListInstalled(installationId);
        var bySha = installed.GroupBy(m => m.ArchiveSha256, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var matched = manifest.Mods.Where(m => bySha.ContainsKey(m.ArchiveSha256)).ToDictionary(m => m.Key, m => bySha[m.ArchiveSha256], StringComparer.Ordinal);
        var missing = manifest.Mods.Where(m => !matched.ContainsKey(m.Key))
            .Select(m => new MissingMod(m.Name, m.VersionLabel, m.Nexus is { } n
                ? new Uri($"https://www.nexusmods.com/{n.Game}/mods/{n.ModId.ToString(CultureInfo.InvariantCulture)}?tab=files")
                : null))
            .ToList();

        var existing = profiles.List(installationId).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = manifest.Name.Length > 48 ? manifest.Name[..48] : manifest.Name;
        var candidate = name + " (imported)";
        for (var i = 2; existing.Contains(candidate); i++)
        {
            candidate = string.Create(CultureInfo.InvariantCulture, $"{name} (imported {i})");
        }

        var profile = profiles.Create(installationId, candidate, manifest.IsTest, copyActive: false);
        foreach (var mod in manifest.Mods.Where(m => m.Enabled && matched.ContainsKey(m.Key)))
        {
            profiles.SetWanted(profile.Id, matched[mod.Key].ModVersionId, true);
        }

        var notes = new List<string>();
        foreach (var mod in manifest.Mods.Where(m => matched.ContainsKey(m.Key)))
        {
            foreach (var (other, kind) in mod.Requires.Select(k => (k, ModRelationKind.Requires)).Concat(mod.IncompatibleWith.Select(k => (k, ModRelationKind.Incompatible))))
            {
                if (!matched.TryGetValue(other, out var target) || target.ModId == matched[mod.Key].ModId)
                {
                    continue;
                }

                try
                {
                    relations.Add(installationId, matched[mod.Key].ModId, target.ModId, kind);
                }
                catch (InvalidOperationException ex)
                {
                    notes.Add($"{mod.Name}: {ex.Message}");
                }
            }
        }

        return new ProfileImportResult(profiles.List(installationId).Single(p => p.Id == profile.Id), matched.Count, missing, notes);
    }

    private static string Trim(string value, int max)
    {
        var clean = new string(value.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return clean.Length == 0 ? "Unnamed" : clean.Length > max ? clean[..max] : clean;
    }
}
