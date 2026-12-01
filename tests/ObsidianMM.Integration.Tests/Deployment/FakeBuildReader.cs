using ObsidianMM.Core.Games;

namespace ObsidianMM.Integration.Tests.Deployment;

/// <summary>Reports a fixed game build, so tests can simulate a game update by changing <see cref="BuildId"/>.</summary>
internal sealed class FakeBuildReader : IGameBuildReader
{
    public string? BuildId { get; set; }

    public string? ReadBuildId(GameProfile profile, string gameRoot) => BuildId;
}
