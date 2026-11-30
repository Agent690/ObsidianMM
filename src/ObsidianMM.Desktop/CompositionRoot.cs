using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Desktop.Themes;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Infrastructure.Settings;

namespace ObsidianMM.Desktop;

/// <summary>
/// The single place where services are wired together.
/// </summary>
internal static class CompositionRoot
{
    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();

        services.AddSingleton<IAppearanceSettingsStore>(_ => new JsonAppearanceSettingsStore(JsonAppearanceSettingsStore.DefaultDirectory));
        services.AddSingleton<IThemeApplier, ThemeService>();

        services.AddSingleton<TaskCenterViewModel>();
        services.AddSingleton<AppearanceViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddTransient<MainWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }
}
