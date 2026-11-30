using ObsidianMM.Core;

namespace ObsidianMM.Application;

/// <summary>
/// Result of the non-interactive startup check used by CI (<c>--self-check</c>).
/// </summary>
public sealed record SelfCheckResult(bool Succeeded, IReadOnlyList<string> Messages);

/// <summary>
/// Verifies that the application can compose its services and read its identity.
/// It performs no filesystem, network or game operations.
/// </summary>
public static class StartupSelfCheck
{
    public static SelfCheckResult Run(Func<object?> resolveShell)
    {
        ArgumentNullException.ThrowIfNull(resolveShell);

        var messages = new List<string>();
        var ok = true;

        if (string.IsNullOrWhiteSpace(AppInfo.Version) || AppInfo.Version.EndsWith("-unknown", StringComparison.Ordinal))
        {
            ok = false;
            messages.Add("Application version could not be read.");
        }
        else
        {
            messages.Add($"{AppInfo.Name} {AppInfo.Version}");
        }

        try
        {
            if (resolveShell() is null)
            {
                ok = false;
                messages.Add("Shell could not be resolved from the service container.");
            }
            else
            {
                messages.Add("Shell resolved.");
            }
        }
        catch (InvalidOperationException ex)
        {
            ok = false;
            messages.Add($"Shell composition failed: {ex.Message}");
        }

        return new SelfCheckResult(ok, messages);
    }
}
