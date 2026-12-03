using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Storage;
using ObsidianMM.Deployment;
using ObsidianMM.Games;
using ObsidianMM.Games.Steam;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Games;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Infrastructure.Settings;

namespace ObsidianMM.Desktop.Composition;

/// <summary>Game detection, the chosen game, the running-game probe and the per-installation verification check.</summary>
internal static class GameServices
{
    public static IServiceCollection AddGames(this IServiceCollection services, AppEnvironment environment)
    {
        services.AddSingleton<IGameRepository>(sp => new SqliteGameRepository(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IActiveGameStore>(sp => new SqliteActiveGameStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IModListViewStore>(sp => new SqliteModListViewStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IGameThemeStore>(sp => new SqliteGameThemeStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(_ => new GameScanner(environment.Detectors));
        services.AddSingleton<IGameRunningProbe>(_ => new ProcessGameRunningProbe(GameProfiles.All.SelectMany(p => p.ProcessNames)));
        services.AddSingleton<IGameBuildReader, SteamBuildReader>();
        services.AddSingleton<IGameVerificationStore>(sp => new SqliteGameVerificationStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IGameVerification>(sp => new GameVerificationService(
            sp.GetRequiredService<DeploymentCoordinator>(),
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<IGameVerificationStore>(),
            sp.GetRequiredService<IGameRunningProbe>(),
            sp.GetRequiredService<IGameBuildReader>(),
            sp.GetRequiredService<StoragePaths>(),
            GameProfiles.Find));
        return services;
    }
}
