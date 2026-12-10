namespace ObsidianMM.Desktop.ViewModels;

/// <summary>
/// What a game's cover tile shows: the first letters of its first and last words ("BW" for Black Myth: Wukong).
/// No game art ships with ObsidianMM (Original Glass kit: licensed images need permission), so the initials stand in.
/// </summary>
public static class GameInitials
{
    public static string Of(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var words = name.Split([' ', ':', '-'], StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetterOrDigit(w[0])).ToList();
        return words.Count switch
        {
            0 => string.Empty,
            1 => char.ToUpperInvariant(words[0][0]).ToString(),
            _ => string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[^1][0])),
        };
    }
}
