using System.Globalization;

namespace ObsidianMM.Core.Compatibility;

/// <summary>How a compatibility check came out, from best to worst.</summary>
public enum CompatibilityLevel
{
    /// <summary>Checked and fine.</summary>
    Ok,

    /// <summary>Not known: nothing says it works or that it doesn't.</summary>
    Unknown,

    /// <summary>Probably a problem; nothing is blocked.</summary>
    Warning,

    /// <summary>Something it needs is missing or broken; enabling and launching are blocked by the existing checks.</summary>
    Blocked,
}

/// <summary>What a check looked at.</summary>
public enum CompatibilityArea
{
    GameBuild,
    Requirements,
    Files,
    Versions,
    System,
}

/// <summary>One fact from the compatibility check, and what to do about it.</summary>
public sealed record CompatibilityCheck(string Id, CompatibilityArea Area, CompatibilityLevel Level, string Text, string? Fix = null);

/// <summary>One mod's checks. Its level is its worst check; there is deliberately no score.</summary>
public sealed record ModCompatibility(long ModVersionId, string Name, IReadOnlyList<CompatibilityCheck> Checks)
{
    public CompatibilityLevel Level => Checks.Count == 0 ? CompatibilityLevel.Unknown : Checks.Max(c => c.Level);

    /// <summary>The first of the worst checks, in plain words.</summary>
    public string Summary => Checks.Count == 0 ? "Not checked yet." : Checks.First(c => c.Level == Level).Text;
}

/// <summary>The result of one compatibility check: this PC, then each installed mod.</summary>
public sealed record CompatibilityReport(DateTimeOffset CheckedUtc, IReadOnlyList<CompatibilityCheck> System, IReadOnlyList<ModCompatibility> Mods)
{
    public bool HasBlocked => System.Any(c => c.Level == CompatibilityLevel.Blocked) || Mods.Any(m => m.Level == CompatibilityLevel.Blocked);

    /// <summary>For example "1 blocked, 2 with warnings, 1 OK." Counts that are zero are left out.</summary>
    public string SummaryText
    {
        get
        {
            var mods = Mods.Count == 0
                ? "No mods installed."
                : Join(Mods.Count(m => m.Level == CompatibilityLevel.Blocked), Mods.Count(m => m.Level == CompatibilityLevel.Warning),
                    Mods.Count(m => m.Level == CompatibilityLevel.Unknown), Mods.Count(m => m.Level == CompatibilityLevel.Ok));
            var problems = System.Where(c => c.Level is CompatibilityLevel.Warning or CompatibilityLevel.Blocked).ToList();
            return problems.Count == 0
                ? mods
                : mods + " This PC: " + Join(problems.Count(c => c.Level == CompatibilityLevel.Blocked), problems.Count(c => c.Level == CompatibilityLevel.Warning), 0, 0);
        }
    }

    public ModCompatibility? For(long modVersionId) => Mods.FirstOrDefault(m => m.ModVersionId == modVersionId);

    private static string Join(int blocked, int warnings, int unknown, int ok)
    {
        var parts = new List<string>();
        Add(blocked, "blocked");
        Add(warnings, "with warnings");
        Add(unknown, "not confirmed yet");
        Add(ok, "OK");
        return string.Join(", ", parts) + ".";

        void Add(int count, string label)
        {
            if (count > 0)
            {
                parts.Add(count.ToString(CultureInfo.CurrentCulture) + " " + label);
            }
        }
    }
}

/// <summary>What the compatibility check needs to know about this PC.</summary>
public sealed record SystemFacts(bool Is64BitWindows, Version WindowsVersion, long? GameDriveFreeBytes);

/// <summary>Reads <see cref="SystemFacts"/>. Read only.</summary>
public interface ISystemFacts
{
    SystemFacts Read(string gameRoot);
}
