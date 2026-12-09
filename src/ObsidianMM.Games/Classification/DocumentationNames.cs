namespace ObsidianMM.Games.Classification;

/// <summary>
/// BUG-038: common documentation files that are often shipped without an extension (for example the <c>LICENSE</c> in the
/// B1CSharpLoader release). Matched by exact file name only, so any other file without an extension is still unknown.
/// Documentation is listed as ignored and never installed.
/// </summary>
internal static class DocumentationNames
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "LICENSE", "LICENCE", "COPYING", "NOTICE", "README", "CHANGELOG", "CHANGES", "AUTHORS", "CREDITS",
    };

    /// <summary>Whether the file at this staged path (backslash-separated) is one of the names above, with no extension.</summary>
    public static bool IsNamedDocument(string relativePath)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        var name = relativePath[(relativePath.LastIndexOf('\\') + 1)..];
        return Names.Contains(name);
    }
}
