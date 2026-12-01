using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Storage;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop.Platform;
using ObsidianMM.Desktop.Themes;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Infrastructure.Diagnostics;
using ObsidianMM.Infrastructure.Settings;

namespace ObsidianMM.Desktop.Composition;

/// <summary>Windows and app-wide services: data folders, appearance, pickers, shell actions and the redacted log.</summary>
internal static class PlatformServices
{
    public static IServiceCollection AddPlatform(this IServiceCollection services, AppEnvironment environment)
    {
        services.AddSingleton(environment.Paths);
        services.AddSingleton<IAppearanceSettingsStore>(_ => new JsonAppearanceSettingsStore(environment.SettingsDirectory));
        services.AddSingleton<IThemeApplier, ThemeService>();
        services.AddSingleton<IFolderPicker, WpfFolderPicker>();
        services.AddSingleton<IFilePicker, WpfFilePicker>();
        services.AddSingleton<ISaveFilePicker, WpfSaveFilePicker>();
        services.AddSingleton<IAppLog>(_ => new FileAppLog(environment.Paths.LogsDirectory));
        services.AddSingleton<IStorageManager>(sp => new StorageManager(environment.Paths, sp.GetRequiredService<IArchiveUsage>(), sp.GetRequiredService<IAppLog>()));
        services.AddSingleton<IShellActions, ShellActions>();
        services.AddSingleton<IUrlOpener, ShellUrlOpener>();
        return services;
    }
}
