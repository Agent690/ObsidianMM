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

/// <summary>Placeholder until the implementation (tests first).</summary>
public sealed record ModCompatibility(long ModVersionId, string Name, IReadOnlyList<CompatibilityCheck> Checks)
{
    public CompatibilityLevel Level => CompatibilityLevel.Ok;

    public string Summary => string.Empty;
}

/// <summary>Placeholder until the implementation (tests first).</summary>
public sealed record CompatibilityReport(DateTimeOffset CheckedUtc, IReadOnlyList<CompatibilityCheck> System, IReadOnlyList<ModCompatibility> Mods)
{
    public bool HasBlocked => false;

    public string SummaryText => string.Empty;

    public ModCompatibility? For(long modVersionId) => modVersionId < 0 ? Mods[0] : null;
}

/// <summary>What the compatibility check needs to know about this PC.</summary>
public sealed record SystemFacts(bool Is64BitWindows, Version WindowsVersion, long? GameDriveFreeBytes);

/// <summary>Reads <see cref="SystemFacts"/>. Read only.</summary>
public interface ISystemFacts
{
    SystemFacts Read(string gameRoot);
}
