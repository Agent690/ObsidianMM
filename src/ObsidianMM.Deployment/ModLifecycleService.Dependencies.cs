using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Profiles;

namespace ObsidianMM.Deployment;

/// <summary>Framework requirements and declared relationships between mods (Phases 15 and 16). See <see cref="ModLifecycleService"/>.</summary>
public sealed partial class ModLifecycleService
{
    /// <summary>
    /// Requirements between mods (Phases 15 and 16): framework mods need their framework, and mods can declare that they
    /// need, or conflict with, other mods. Refuses enabling a mod whose requirement would not be enabled, refuses removing a
    /// mod that an enabled mod still needs, refuses enabling two conflicting mods together, and orders the run: removals
    /// first (dependents before what they need), then additions (requirements first). Pure planning; nothing is changed.
    /// </summary>
    private List<ModChange> CheckDependencies(LifecycleGame game, List<ModChange> changes)
    {
        var installed = mods.ListInstalled(game.InstallationId);
        var relations = relationStore?.List(game.InstallationId) ?? [];
        var files = game.Profile.Frameworks.Count == 0 ? null : mods.GetInstalledFiles(game.InstallationId); // one read (S09)
        var roles = files is null
            ? installed.ToDictionary(m => m.ModVersionId, _ => FrameworkRole.None)
            : installed.ToDictionary(m => m.ModVersionId, m => Role(game, files.GetValueOrDefault(m.ModVersionId, [])));
        if (relations.Count == 0 && !roles.Values.Any(r => r.IsCode))
        {
            return changes;
        }

        var byVersion = installed.ToDictionary(m => m.ModVersionId);
        var modNames = installed.GroupBy(m => m.ModId).ToDictionary(g => g.Key, g => g.First().Name);

        // Requirements of one version: (label, versions that satisfy it).
        List<(string Label, HashSet<long> SatisfiedBy)> Needs(InstalledMod mod)
        {
            var needs = new List<(string, HashSet<long>)>();
            if (roles[mod.ModVersionId].Requires is { } framework)
            {
                needs.Add((framework.DisplayName, installed.Where(m => roles[m.ModVersionId].Provides?.Id == framework.Id).Select(m => m.ModVersionId).ToHashSet()));
            }

            foreach (var relation in relations.Where(r => r.Kind == ModRelationKind.Requires && r.ModId == mod.ModId))
            {
                needs.Add((modNames.GetValueOrDefault(relation.OtherModId, "a mod that is no longer installed"),
                    installed.Where(m => m.ModId == relation.OtherModId).Select(m => m.ModVersionId).ToHashSet()));
            }

            return needs;
        }

        static bool Removes(ModChange c) => c.CanApply && c.Action is LifecycleAction.Disable or LifecycleAction.Uninstall && c.Mod.Enabled;
        static bool Adds(ModChange c) => c.CanApply && c.Action == LifecycleAction.Enable && !c.Mod.Enabled;

        HashSet<long> EnabledAfter() => installed.Where(m => m.Enabled).Select(m => m.ModVersionId)
            .Concat(changes.Where(Adds).Select(c => c.Mod.ModVersionId))
            .Except(changes.Where(Removes).Select(c => c.Mod.ModVersionId))
            .ToHashSet();

        ModChange Refuse(ModChange c, string reason) => c with { Refusal = reason, Plan = null };

        // Refusing one change can make another one invalid, so repeat until nothing changes (bounded by the plan size).
        for (var round = 0; round <= changes.Count; round++)
        {
            var before = changes.Count(c => c.CanApply);
            var after = EnabledAfter();

            // 1. A mod cannot be enabled unless what it needs is enabled (now or in the same run).
            changes = changes.Select(c => Adds(c) && Needs(c.Mod).FirstOrDefault(n => !n.SatisfiedBy.Overlaps(after)) is { Label: { } missing }
                ? Refuse(c, $"Needs {missing}, which is not enabled. Enable {missing} first.")
                : c).ToList();

            // 2. Two mods declared as conflicting cannot be enabled together.
            after = EnabledAfter();
            changes = changes.Select(c =>
            {
                if (!Adds(c))
                {
                    return c;
                }

                var conflict = relations.Where(r => r.Kind == ModRelationKind.Incompatible && (r.ModId == c.Mod.ModId || r.OtherModId == c.Mod.ModId))
                    .Select(r => r.ModId == c.Mod.ModId ? r.OtherModId : r.ModId)
                    .FirstOrDefault(other => after.Any(id => id != c.Mod.ModVersionId && byVersion[id].ModId == other), -1);
                return conflict >= 0 ? Refuse(c, $"Conflicts with {modNames.GetValueOrDefault(conflict, "another mod")}, which would also be enabled.") : c;
            }).ToList();

            // 3. A mod cannot be removed while an enabled mod still needs it and nothing else provides that.
            after = EnabledAfter();
            changes = changes.Select(c =>
            {
                if (!Removes(c))
                {
                    return c;
                }

                var dependents = installed
                    .Where(m => after.Contains(m.ModVersionId))
                    .Where(m => Needs(m).Any(n => n.SatisfiedBy.Contains(c.Mod.ModVersionId) && !n.SatisfiedBy.Overlaps(after)))
                    .Select(m => m.Name)
                    .ToList();
                return dependents.Count == 0
                    ? c
                    : Refuse(c, $"{string.Join(", ", dependents)} need{(dependents.Count == 1 ? "s" : string.Empty)} {c.Mod.Name}"
                        + (roles[c.Mod.ModVersionId].Provides is { } fw ? $" ({fw.DisplayName})" : string.Empty)
                        + $". Disable {(dependents.Count == 1 ? "it" : "them")} first.");
            }).ToList();

            if (changes.Count(c => c.CanApply) == before)
            {
                break;
            }
        }

        // 4. Order: removals first, dependents before what they need; then additions, requirements first.
        var edges = installed.SelectMany(m => Needs(m).SelectMany(n => n.SatisfiedBy.Select(s => new ModRelation(m.ModVersionId, s, ModRelationKind.Requires)))).ToList();
        int Depth(ModChange c) => ModGraph.Depth(edges, c.Mod.ModVersionId);
        return changes.Where(c => !Adds(c)).OrderByDescending(Depth)
            .Concat(changes.Where(Adds).OrderBy(Depth))
            .ToList();
    }
}
