using ObsidianMM.Core;

namespace ObsidianMM.Core.Tests;

public class AppInfoTests
{
    [Fact]
    public void Name_and_license_match_the_project()
    {
        Assert.Equal("ObsidianMM", AppInfo.Name);
        Assert.Equal("GPL-3.0-or-later", AppInfo.License);
    }

    [Fact]
    public void Version_is_read_from_the_assembly_without_source_revision()
    {
        Assert.False(string.IsNullOrWhiteSpace(AppInfo.Version));
        Assert.DoesNotContain("+", AppInfo.Version, StringComparison.Ordinal);
        Assert.StartsWith("0.1.0", AppInfo.Version, StringComparison.Ordinal);
    }
}
