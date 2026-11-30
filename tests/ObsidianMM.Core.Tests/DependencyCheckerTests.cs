using ObsidianMM.Core.Classification;

namespace ObsidianMM.Core.Tests;

public class DependencyCheckerTests
{
    private static DependencyNode Mod(string id, string? version = "1.0", (string, string?)[]? requires = null, string[]? incompatible = null) =>
        new(id, id.ToUpperInvariant(), version, requires ?? [], incompatible ?? []);

    [Fact]
    public void No_issues_when_requirements_are_met()
    {
        var issues = DependencyChecker.Check([Mod("ue4ss", "3.0.1"), Mod("cool", requires: [("ue4ss", "3.0")])]);
        Assert.Empty(issues);
    }

    [Fact]
    public void Missing_requirement_is_reported()
    {
        var issue = Assert.Single(DependencyChecker.Check([Mod("cool", requires: [("ue4ss", null)])]));
        Assert.Equal(DependencyIssueKind.Missing, issue.Kind);
        Assert.Equal("ue4ss", issue.OtherId);
    }

    [Fact]
    public void Too_old_version_is_reported()
    {
        var issue = Assert.Single(DependencyChecker.Check([Mod("ue4ss", "2.5"), Mod("cool", requires: [("ue4ss", "3.0")])]));
        Assert.Equal(DependencyIssueKind.VersionTooLow, issue.Kind);
    }

    [Fact]
    public void Unparseable_version_is_reported_as_unknown_not_as_ok()
    {
        var issue = Assert.Single(DependencyChecker.Check([Mod("ue4ss", "beta-nightly"), Mod("cool", requires: [("ue4ss", "3.0")])]));
        Assert.Equal(DependencyIssueKind.VersionUnknown, issue.Kind);
    }

    [Fact]
    public void Incompatible_pair_is_reported_once_even_if_both_declare_it()
    {
        var issues = DependencyChecker.Check([Mod("a", incompatible: ["b"]), Mod("b", incompatible: ["a"])]);
        Assert.Equal(DependencyIssueKind.Incompatible, Assert.Single(issues).Kind);
    }

    [Fact]
    public void Incompatibility_with_a_mod_that_is_not_installed_is_ignored() =>
        Assert.Empty(DependencyChecker.Check([Mod("a", incompatible: ["ghost"])]));

    [Fact]
    public void Cycles_are_detected_once()
    {
        var issues = DependencyChecker.Check([
            Mod("a", requires: [("b", null)]),
            Mod("b", requires: [("c", null)]),
            Mod("c", requires: [("a", null)]),
        ]);

        var cycle = Assert.Single(issues, i => i.Kind == DependencyIssueKind.Cycle);
        Assert.Contains("→", cycle.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Self_requirement_is_a_cycle() =>
        Assert.Contains(DependencyChecker.Check([Mod("a", requires: [("a", null)])]), i => i.Kind == DependencyIssueKind.Cycle);

    [Theory]
    [InlineData("1.2.3", "1.2", 1)]
    [InlineData("1.2", "1.2.0", 0)]
    [InlineData("v2", "1.9", 1)]
    [InlineData("1.0", "1.0.1", -1)]
    public void Versions_compare_numerically(string installed, string minimum, int sign) =>
        Assert.Equal(sign, Math.Sign(DependencyChecker.CompareVersions(installed, minimum)!.Value));
}

public class ClassificationResolveTests
{
    private static TargetFile T(string path) => new(path, path, new string('a', 64), 1);

    private static ClassificationResult WithVariants(bool exclusive) => new(
        "game", PackageKind.PakMod, ClassificationStatus.NeedsChoice, [],
        [new PackageVariant("v1", "A", [T(@"m\x_P.pak")]), new PackageVariant("v2", "B", [T(exclusive ? @"m\x_P.pak" : @"m\y_P.pak")])],
        exclusive, [], [], [], [], "fp");

    [Fact]
    public void Exclusive_options_allow_exactly_one()
    {
        var c = WithVariants(exclusive: true);
        Assert.Single(c.Resolve(["v2"]));
        Assert.Throws<InvalidOperationException>(() => c.Resolve(["v1", "v2"]));
        Assert.Throws<InvalidOperationException>(() => c.Resolve([]));
        Assert.Throws<InvalidOperationException>(() => c.Resolve(["nope"]));
    }

    [Fact]
    public void Non_exclusive_options_can_be_combined()
    {
        var c = WithVariants(exclusive: false);
        Assert.Equal(2, c.Resolve(["v1", "v2"]).Count);
    }

    [Fact]
    public void Unsupported_or_unknown_packages_never_resolve()
    {
        var c = WithVariants(exclusive: true) with { Status = ClassificationStatus.Unknown };
        Assert.Throws<InvalidOperationException>(() => c.Resolve(["v1"]));
        Assert.False(c.CanInstall);
    }
}
