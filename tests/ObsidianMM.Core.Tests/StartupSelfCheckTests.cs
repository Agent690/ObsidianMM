using ObsidianMM.Application;

namespace ObsidianMM.Core.Tests;

public class StartupSelfCheckTests
{
    [Fact]
    public void Succeeds_when_the_shell_resolves()
    {
        var result = StartupSelfCheck.Run(() => new object());

        Assert.True(result.Succeeded);
        Assert.Contains("Shell resolved.", result.Messages);
    }

    [Fact]
    public void Fails_when_the_shell_is_missing()
    {
        var result = StartupSelfCheck.Run(() => null);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public void Fails_instead_of_throwing_when_composition_fails()
    {
        var result = StartupSelfCheck.Run(() => throw new InvalidOperationException("missing registration"));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Messages, m => m.Contains("missing registration", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_a_null_resolver()
    {
        Assert.Throws<ArgumentNullException>(() => StartupSelfCheck.Run(null!));
    }
}
