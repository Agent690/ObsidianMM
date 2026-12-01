namespace ObsidianMM.Core.Games;

/// <summary>
/// Remembers which added game the user is working on, so every page acts on that one game. Only an id is stored; if that
/// installation is gone or missing, the first present game is used instead.
/// </summary>
public interface IActiveGameStore
{
    long? ActiveInstallationId { get; set; }
}
