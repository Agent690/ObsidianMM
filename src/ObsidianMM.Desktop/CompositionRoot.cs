using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop;

/// <summary>
/// The single place where services are wired together.
/// </summary>
internal static class CompositionRoot
{
    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();

        services.AddSingleton<TaskCenterViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddTransient<MainWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }
}
