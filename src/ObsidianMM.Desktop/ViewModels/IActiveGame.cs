using ObsidianMM.Core.Games;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>
/// The game every page works on. Pages read <see cref="ActiveInstallation"/> when they act and listen to
/// <see cref="ActiveGameChanged"/> to drop state that belongs to the previous game. Implemented by
/// <see cref="GamesViewModel"/>; tests use a small fake.
/// </summary>
public interface IActiveGame
{
    KnownInstallation? ActiveInstallation { get; }

    /// <summary>
    /// Raised when the game in use may have changed: another game was chosen, a game was added, removed, moved or found
    /// missing. Listeners compare <see cref="ActiveInstallation"/> themselves if they only care about a different game.
    /// </summary>
    event EventHandler? ActiveGameChanged;
}
