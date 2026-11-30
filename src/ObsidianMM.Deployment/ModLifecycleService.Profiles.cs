using ObsidianMM.Core.Lifecycle;

namespace ObsidianMM.Deployment;

/// <summary>Profile switching and Last Known Good (Phase 16). See <see cref="ModLifecycleService"/>.</summary>
public sealed partial class ModLifecycleService
{
    private async Task<LifecyclePlan> UndoProfileSwitchAsync(LifecycleGame game, HistoryEntry entry, CancellationToken cancellationToken)
    {
        var back = await PlanProfileSwitchAsync(game, entry.ModVersionIds[0], cancellationToken).ConfigureAwait(false);
        return back with { Title = $"Undo profile switch (back to \"{back.ProfileSwitch?.ToName}\")", UndoesEntryId = entry.Id };
    }

    public async Task<LifecyclePlan> PlanProfileSwitchAsync(LifecycleGame game, long toProfileId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (profiles is null)
        {
            return Blocked(game, "Switch profile", "Profiles are not available.");
        }

        var all = profiles.List(game.InstallationId);
        var from = all.Single(p => p.IsActive);
        if (all.FirstOrDefault(p => p.Id == toProfileId) is not { } to)
        {
            return Blocked(game, "Switch profile", "This profile no longer exists.");
        }

        var title = $"Switch to profile \"{to.Name}\"";
        if (to.Id == from.Id)
        {
            return Blocked(game, title, $"\"{to.Name}\" is already the active profile.");
        }

        var changes = await StateChangesAsync(game, profiles.GetStates(to.Id), cancellationToken).ConfigureAwait(false);
        var returnTo = to.IsTest ? (from.IsTest ? from.ReturnProfileId : from.Id) : null;
        var plan = WholeOrNothing(Seal(game, title, changes, HistoryKind.Profile, null, null, []), "switch profiles");
        return plan with { ProfileSwitch = new ProfileSwitchInfo(from.Id, to.Id, to.Name, profiles.GetStates(from.Id), returnTo) };
    }

    public async Task<LifecyclePlan> PlanLastKnownGoodAsync(LifecycleGame game, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        const string Title = "Restore Last Known Good";
        if (profiles?.GetLastKnownGood(game.InstallationId) is not { } point)
        {
            return Blocked(game, Title, "There is no Last Known Good setup yet. When everything works in game, mark it on the Profiles page.");
        }

        var installed = mods.ListInstalled(game.InstallationId).ToDictionary(m => m.ModVersionId);
        var gone = point.Mods.Where(m => m.Enabled && (!installed.TryGetValue(m.ModVersionId, out var now) || now.ArchiveSha256 != m.ArchiveSha256))
            .Select(m => m.Name).ToList();
        if (gone.Count > 0)
        {
            return Blocked(game, Title, "These mods were enabled in the Last Known Good setup but are no longer installed, so it cannot be restored exactly: "
                + string.Join(", ", gone) + ". Install them again first.");
        }

        // Mods installed after the restore point were not part of it, so they are disabled.
        var wanted = installed.Keys.ToDictionary(id => id, id => point.Mods.Any(m => m.ModVersionId == id && m.Enabled));
        var changes = await StateChangesAsync(game, wanted, cancellationToken).ConfigureAwait(false);
        var plan = WholeOrNothing(Seal(game, $"{Title} ({point.Label}, {point.ConfirmedUtc.ToLocalTime():g})", changes, null, null, null, []), "restore it");
        return plan.Changes.Any(c => c.CanApply) || plan.Blockers.Count > 0
            ? plan
            : plan with { Blockers = ["The game already matches the Last Known Good setup."] };
    }

    /// <summary>A profile or restore point is applied completely or not at all: any refused change blocks the plan.</summary>
    private static LifecyclePlan WholeOrNothing(LifecyclePlan plan, string what)
    {
        var refused = plan.Changes.Where(c => c.Refusal is not null).Select(c => $"{c.Mod.Name}: {c.Refusal}").ToList();
        return refused.Count == 0
            ? plan
            : plan with { Blockers = [.. plan.Blockers, $"Some mods cannot be changed, so ObsidianMM will not {what} halfway:", .. refused] };
    }

    /// <summary>Enable and disable changes that turn the live state into <paramref name="wanted"/> (missing entries mean disabled).</summary>
    private async Task<List<ModChange>> StateChangesAsync(LifecycleGame game, IReadOnlyDictionary<long, bool> wanted, CancellationToken cancellationToken)
    {
        var changes = new List<ModChange>();
        foreach (var mod in mods.ListInstalled(game.InstallationId).Where(m => m.Name != "ObsidianMM verification probe"))
        {
            var want = wanted.GetValueOrDefault(mod.ModVersionId);
            if (want != mod.Enabled)
            {
                changes.Add(await PlanChangeAsync(game, mod, want ? LifecycleAction.Enable : LifecycleAction.Disable, cancellationToken).ConfigureAwait(false));
            }
        }

        return CheckDependencies(game, changes);
    }
}
