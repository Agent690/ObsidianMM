using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.Updates;
using ObsidianMM.Games;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Downloads;
using ObsidianMM.Infrastructure.Installation;
using ObsidianMM.Providers.Downloads;
using ObsidianMM.Providers.GitHub;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.Composition;

/// <summary>Nexus Mods: the HTTP client, API client, downloads, watched folders, provider links and update checks.</summary>
internal static class NexusServices
{
    public static IServiceCollection AddNexus(this IServiceCollection services)
    {
        services.AddSingleton<IDownloadJobStore>(sp => new SqliteDownloadJobStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false, // Redirects are handled by hand so keys never leave api.nexusmods.com.
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            UseCookies = false,
        })
        {
            // Covers API calls and the wait for a download's response headers. Download bodies are streamed and stop
            // only when no data arrives for SafeDownloader.DefaultReadTimeout, so large files on slow lines finish (S04).
            Timeout = TimeSpan.FromMinutes(2),
        });
        services.AddSingleton<IFrameworkReleases>(sp => new GitHubFrameworkReleases(sp.GetRequiredService<HttpClient>(), sp.GetRequiredService<StoragePaths>()));
        services.AddSingleton(sp => new NexusApiClient(sp.GetRequiredService<HttpClient>(), AppInfo.Version));
        services.AddSingleton<INexus>(sp => new NexusService(
            sp.GetRequiredService<NexusApiClient>(),
            new SafeDownloader(sp.GetRequiredService<HttpClient>(), SafeDownloader.NexusHosts, 8L * 1024 * 1024 * 1024),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<IDownloadJobStore>(),
            sp.GetRequiredService<StoragePaths>(),
            domain => GameProfiles.FindByNexusDomain(domain) is not null));
        services.AddSingleton<IDownloadQueue>(sp => new NexusDownloadQueue(
            sp.GetRequiredService<INexus>(),
            sp.GetRequiredService<IDownloadJobStore>(),
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<StoragePaths>()));
        services.AddSingleton<IWatchedFolderStore>(sp => new SqliteWatchedFolderStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(sp => new DownloadFolderWatcher(
            sp.GetRequiredService<IWatchedFolderStore>(),
            sp.GetRequiredService<IContentLibrary>(),
            sp.GetRequiredService<StoragePaths>()));
        services.AddSingleton<IDownloadFolderScanner>(sp => sp.GetRequiredService<DownloadFolderWatcher>());
        services.AddSingleton(sp => new SqliteUpdateStore(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IProviderLinkStore>(sp => sp.GetRequiredService<SqliteUpdateStore>());
        services.AddSingleton<ICompatibilityStore>(sp => sp.GetRequiredService<SqliteUpdateStore>());
        services.AddSingleton<IUpdateSettingsStore>(sp => sp.GetRequiredService<SqliteUpdateStore>());
        services.AddSingleton(sp => new NexusUpdateChecker(
            sp.GetRequiredService<NexusApiClient>(),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<IProviderLinkStore>(),
            sp.GetRequiredService<IUpdateSettingsStore>()));
        services.AddSingleton<IModUpdates>(sp => new ModUpdates(
            sp.GetRequiredService<IProviderLinkStore>(),
            sp.GetRequiredService<ICompatibilityStore>(),
            sp.GetRequiredService<IUpdateSettingsStore>(),
            sp.GetRequiredService<NexusUpdateChecker>(),
            sp.GetRequiredService<IDownloadQueue>()));
        return services;
    }
}
