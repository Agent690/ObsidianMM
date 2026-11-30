namespace ObsidianMM.Core.Classification;

/// <summary>A mod (or framework) as seen by dependency checks.</summary>
public sealed record DependencyNode(
    string Id,
    string Name,
    string? Version,
    IReadOnlyList<(string Id, string? MinimumVersion)> Requires,
    IReadOnlyList<string> IncompatibleWith);

public enum DependencyIssueKind
{
    Missing,
    VersionTooLow,
    VersionUnknown,
    Incompatible,
    Cycle,
}

public sealed record DependencyIssue(DependencyIssueKind Kind, string ModId, string? OtherId, string Message);

/// <summary>
/// Checks declared requirements and incompatibilities between mods. Only declared relationships are known;
/// internal asset conflicts inside .pak files cannot be detected and are never reported as "compatible".
/// </summary>
public static class DependencyChecker
{
    public static IReadOnlyList<DependencyIssue> Check(IReadOnlyCollection<DependencyNode> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var byId = new Dictionary<string, DependencyNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in mods)
        {
            byId.TryAdd(mod.Id, mod);
        }

        var issues = new List<DependencyIssue>();

        foreach (var mod in byId.Values)
        {
            foreach (var (requiredId, minimum) in mod.Requires)
            {
                if (!byId.TryGetValue(requiredId, out var required))
                {
                    issues.Add(new(DependencyIssueKind.Missing, mod.Id, requiredId, $"{mod.Name} needs {requiredId}, which is not installed."));
                    continue;
                }

                if (minimum is null)
                {
                    continue;
                }

                switch (CompareVersions(required.Version, minimum))
                {
                    case null:
                        issues.Add(new(DependencyIssueKind.VersionUnknown, mod.Id, requiredId,
                            $"{mod.Name} needs {required.Name} {minimum} or newer, but the installed version could not be compared."));
                        break;
                    case < 0:
                        issues.Add(new(DependencyIssueKind.VersionTooLow, mod.Id, requiredId,
                            $"{mod.Name} needs {required.Name} {minimum} or newer (installed: {required.Version})."));
                        break;
                }
            }
        }

        // Incompatibility: report each unordered pair once, whichever side declared it.
        var pairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in byId.Values.OrderBy(m => m.Id, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var otherId in mod.IncompatibleWith)
            {
                if (!byId.TryGetValue(otherId, out var other))
                {
                    continue;
                }

                var (first, second) = string.Compare(mod.Id, other.Id, StringComparison.OrdinalIgnoreCase) <= 0 ? (mod, other) : (other, mod);
                if (pairs.Add(first.Id + "|" + second.Id))
                {
                    issues.Add(new(DependencyIssueKind.Incompatible, first.Id, second.Id, $"{first.Name} and {second.Name} are incompatible."));
                }
            }
        }

        issues.AddRange(FindCycles(byId));
        return issues;
    }

    /// <summary>
    /// Compares dotted numeric versions part by part, treating missing parts as 0 ("1.2" equals "1.2.0").
    /// Returns null when either side is not a plain version number, so unknown versions are never treated as satisfied.
    /// </summary>
    public static int? CompareVersions(string? installed, string minimum)
    {
        var a = Parse(installed);
        var b = Parse(minimum);
        if (a is null || b is null)
        {
            return null;
        }

        for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            var x = i < a.Length ? a[i] : 0;
            var y = i < b.Length ? b[i] : 0;
            if (x != y)
            {
                return x.CompareTo(y);
            }
        }

        return 0;

        static int[]? Parse(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var parts = value.Trim().TrimStart('v', 'V').Split('.');
            var numbers = new int[parts.Length];
            for (var i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out numbers[i]))
                {
                    return null;
                }
            }

            return numbers.Length is > 0 and <= 8 ? numbers : null;
        }
    }

    private static IEnumerable<DependencyIssue> FindCycles(Dictionary<string, DependencyNode> byId)
    {
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // 0 = new, 1 = visiting, 2 = done
        var stack = new List<string>();
        var reported = new HashSet<string>(StringComparer.Ordinal);
        var issues = new List<DependencyIssue>();

        foreach (var id in byId.Keys.Order(StringComparer.OrdinalIgnoreCase))
        {
            Visit(id);
        }

        return issues;

        void Visit(string id)
        {
            state[id] = 1;
            stack.Add(id);
            foreach (var (next, _) in byId[id].Requires)
            {
                if (!byId.ContainsKey(next))
                {
                    continue;
                }

                var s = state.GetValueOrDefault(next);
                if (s == 1)
                {
                    var cycle = stack.Skip(stack.FindIndex(x => string.Equals(x, next, StringComparison.OrdinalIgnoreCase))).Append(next).ToList();
                    var key = string.Join(">", cycle.Skip(1).Order(StringComparer.OrdinalIgnoreCase));
                    if (reported.Add(key))
                    {
                        issues.Add(new(DependencyIssueKind.Cycle, id, next, "Circular requirement: " + string.Join(" → ", cycle)));
                    }
                }
                else if (s == 0)
                {
                    Visit(next);
                }
            }

            stack.RemoveAt(stack.Count - 1);
            state[id] = 2;
        }
    }
}
