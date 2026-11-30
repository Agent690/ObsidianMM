namespace ObsidianMM.Core.Profiles;

/// <summary>
/// A named mod setup for one installation (Phase 16). Exactly one profile is active: its states are what is deployed in the
/// game folder. Every installed mod belongs to every profile; each profile keeps its own enabled/disabled choice.
/// A test profile is an alternate configuration to try things out, not a security sandbox.
/// </summary>
public sealed record ModProfile(long Id, long InstallationId, string Name, bool IsTest, bool IsActive, long? ReturnProfileId, int EnabledCount, int ModCount);

/// <summary>A user-confirmed set of enabled mods that worked ("Last Known Good").</summary>
public sealed record RestorePoint(long Id, long InstallationId, string Label, DateTimeOffset ConfirmedUtc, string? ProfileName, IReadOnlyList<RestorePointMod> Mods);

public sealed record RestorePointMod(long ModVersionId, string Name, bool Enabled, string ArchiveSha256);

public interface IProfileStore
{
    /// <summary>All profiles of the installation; creates the default, active profile if there is none yet.</summary>
    IReadOnlyList<ModProfile> List(long installationId);

    ModProfile GetActive(long installationId);

    /// <summary>A new profile with every installed mod: either the active profile's choices, or everything disabled.</summary>
    ModProfile Create(long installationId, string name, bool isTest, bool copyActive);

    void Rename(long profileId, string name);

    /// <summary>Deletes an inactive profile. The active profile and the last profile cannot be deleted.</summary>
    void Delete(long profileId);

    /// <summary>The wanted state of each installed mod version in this profile.</summary>
    IReadOnlyDictionary<long, bool> GetStates(long profileId);

    /// <summary>Sets one mod's wanted state in an inactive profile. Changing the active profile goes through the lifecycle.</summary>
    void SetWanted(long profileId, long modVersionId, bool enabled);

    /// <summary>
    /// Finishes a switch after the files were changed: the old profile gets back the choices it had before the switch,
    /// and the new profile becomes active with what is actually deployed now (which differs only if a step failed).
    /// </summary>
    void CompleteSwitch(long installationId, long fromProfileId, long toProfileId, IReadOnlyDictionary<long, bool> fromWanted,
        IReadOnlyDictionary<long, bool> actual, long? returnProfileId);

    /// <summary>Records the current live state as Last Known Good, confirmed by the user now. Replaces the previous one.</summary>
    RestorePoint MarkLastKnownGood(long installationId, string label);

    RestorePoint? GetLastKnownGood(long installationId);
}

public enum ModRelationKind
{
    /// <summary>The mod needs the other mod enabled (any version).</summary>
    Requires,

    /// <summary>The two mods must not be enabled together.</summary>
    Incompatible,
}

/// <summary>A declared relationship between two installed mods (by mod, so it survives version switches).</summary>
public sealed record ModRelation(long ModId, long OtherModId, ModRelationKind Kind);

public interface IModRelationStore
{
    IReadOnlyList<ModRelation> List(long installationId);

    /// <summary>Adds a relationship. Refuses one that would make a cycle of requirements, or a relation to itself.</summary>
    void Add(long installationId, long modId, long otherModId, ModRelationKind kind);

    void Remove(long installationId, long modId, long otherModId, ModRelationKind kind);
}

/// <summary>Pure graph rules for declared requirements.</summary>
public static class ModGraph
{
    /// <summary>The cycle a new requirement edge would close, as a list of mod ids from <paramref name="from"/> back to it; null if none.</summary>
    public static IReadOnlyList<long>? CycleIfAdded(IEnumerable<ModRelation> relations, long from, long to)
    {
        ArgumentNullException.ThrowIfNull(relations);
        if (from == to)
        {
            return [from, from];
        }

        var edges = relations.Where(r => r.Kind == ModRelationKind.Requires)
            .GroupBy(r => r.ModId)
            .ToDictionary(g => g.Key, g => g.Select(r => r.OtherModId).ToList());

        // A path to -> ... -> from plus the new edge from -> to is a cycle.
        var previous = new Dictionary<long, long> { [to] = to };
        var queue = new Queue<long>([to]);
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            if (node == from)
            {
                var path = new List<long> { from };
                for (var n = from; n != to; n = previous[n])
                {
                    path.Add(previous[n]);
                }

                path.Reverse();
                return [from, .. path];
            }

            foreach (var next in edges.GetValueOrDefault(node, []))
            {
                if (previous.TryAdd(next, node))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return null;
    }

    /// <summary>Any cycle in the requirements, or null. Used to reject imported metadata.</summary>
    public static IReadOnlyList<long>? FindCycle(IReadOnlyCollection<ModRelation> relations)
    {
        ArgumentNullException.ThrowIfNull(relations);
        var seen = new List<ModRelation>();
        foreach (var relation in relations.Where(r => r.Kind == ModRelationKind.Requires))
        {
            if (CycleIfAdded(seen, relation.ModId, relation.OtherModId) is { } cycle)
            {
                return cycle;
            }

            seen.Add(relation);
        }

        return null;
    }

    /// <summary>Length of the longest chain of requirements below a mod (0 if it needs nothing). Cycles are not followed.</summary>
    public static int Depth(IReadOnlyCollection<ModRelation> relations, long modId)
    {
        ArgumentNullException.ThrowIfNull(relations);
        var memo = new Dictionary<long, int>();
        int Visit(long id, HashSet<long> path)
        {
            if (memo.TryGetValue(id, out var known))
            {
                return known;
            }

            if (!path.Add(id))
            {
                return 0;
            }

            var depth = relations.Where(r => r.Kind == ModRelationKind.Requires && r.ModId == id)
                .Select(r => Visit(r.OtherModId, path) + 1)
                .DefaultIfEmpty(0)
                .Max();
            path.Remove(id);
            memo[id] = depth;
            return depth;
        }

        return Visit(modId, []);
    }
}
