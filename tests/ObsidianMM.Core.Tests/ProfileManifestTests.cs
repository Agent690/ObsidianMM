using ObsidianMM.Core.Profiles;

namespace ObsidianMM.Core.Tests;

public class ProfileManifestTests
{
    private static readonly string ShaA = new('a', 64);
    private static readonly string ShaB = new('b', 64);

    private static ProfileManifest Sample() => new("black-myth-wukong", "My setup", false, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
    [
        new ManifestMod("a", "Mod A", "1.0", ShaA, true, new ManifestNexusFile("blackmythwukong", 10, 20), ["b"], []),
        new ManifestMod("b", "Mod B", null, ShaB, false, null, [], []),
    ]);

    [Fact]
    public void Round_trips_exactly_and_contains_no_paths()
    {
        var json = ProfileManifests.Serialize(Sample());
        var back = ProfileManifests.Parse(json);

        Assert.Equal("My setup", back.Name);
        Assert.Equal(2, back.Mods.Count);
        Assert.Equal(new[] { "b" }, back.Mods[0].Requires);
        Assert.Equal(20, back.Mods[0].Nexus!.FileId);
        Assert.Null(back.Mods[1].VersionLabel);
        Assert.Contains("\"format\": \"obsidianmm-profile\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\\\\", json, StringComparison.Ordinal);
    }

    public static TheoryData<string, string> Rejected => new()
    {
        { "not json", "{" },
        { "wrong format", """{"format":"something-else","version":1,"game":"g","name":"n","exportedUtc":"2026-01-01T00:00:00Z","mods":[]}""" },
        { "newer version", """{"format":"obsidianmm-profile","version":2,"game":"g","name":"n","exportedUtc":"2026-01-01T00:00:00Z","mods":[]}""" },
        { "unknown field", """{"format":"obsidianmm-profile","version":1,"game":"g","name":"n","exportedUtc":"2026-01-01T00:00:00Z","mods":[],"run":"cmd.exe"}""" },
        { "unknown mod field", """{"format":"obsidianmm-profile","version":1,"game":"g","name":"n","exportedUtc":"2026-01-01T00:00:00Z","mods":[{"key":"a","name":"A","archiveSha256":"AAAA","enabled":true,"path":"C:\\x"}]}""" },
        { "bad hash", """{"format":"obsidianmm-profile","version":1,"game":"g","name":"n","exportedUtc":"2026-01-01T00:00:00Z","mods":[{"key":"a","name":"A","archiveSha256":"not-a-hash","enabled":true}]}""" },
        { "hash with a trailing newline", """{"format":"obsidianmm-profile","version":1,"game":"g","name":"n","exportedUtc":"2026-01-01T00:00:00Z","mods":[{"key":"a","name":"A","archiveSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\n","enabled":true}]}""" },
        { "bad game", """{"format":"obsidianmm-profile","version":1,"game":"../../x","name":"n","exportedUtc":"2026-01-01T00:00:00Z","mods":[]}""" },
        { "control characters", """{"format":"obsidianmm-profile","version":1,"game":"g","name":"n\u0007","exportedUtc":"2026-01-01T00:00:00Z","mods":[]}""" },
        { "missing mods", """{"format":"obsidianmm-profile","version":1,"game":"g","name":"n","exportedUtc":"2026-01-01T00:00:00Z"}""" },
        { "too deep", "[[[[[[[[[[[[1]]]]]]]]]]]]" },
    };

    [Theory]
    [MemberData(nameof(Rejected))]
    public void Untrusted_files_are_rejected_with_a_reason(string why, string json)
    {
        var ex = Assert.Throws<ProfileManifestException>(() => ProfileManifests.Parse(json));
        Assert.False(string.IsNullOrWhiteSpace(ex.Message), why);
    }

    [Fact]
    public void Duplicate_keys_unknown_references_and_self_references_are_rejected()
    {
        var sample = Sample();
        Assert.Throws<ProfileManifestException>(() => ProfileManifests.Serialize(sample with { Mods = [sample.Mods[0], sample.Mods[0]] }));
        Assert.Throws<ProfileManifestException>(() => ProfileManifests.Serialize(sample with { Mods = [sample.Mods[0] with { Requires = ["nope"] }, sample.Mods[1]] }));
        Assert.Throws<ProfileManifestException>(() => ProfileManifests.Serialize(sample with { Mods = [sample.Mods[0] with { Requires = ["a"] }, sample.Mods[1]] }));
    }

    [Fact]
    public void A_requirement_cycle_in_a_file_is_rejected_and_named()
    {
        var sample = Sample();
        var cyclic = sample with { Mods = [sample.Mods[0], sample.Mods[1] with { Requires = ["a"] }] };

        var ex = Assert.Throws<ProfileManifestException>(() => ProfileManifests.Serialize(cyclic));

        Assert.Contains("cycle", ex.Message, StringComparison.Ordinal);
        Assert.Contains("Mod A", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Files_that_are_too_large_or_list_too_many_mods_are_rejected()
    {
        Assert.Throws<ProfileManifestException>(() => ProfileManifests.Parse(new string(' ', ProfileManifests.MaxBytes + 1)));

        var many = Enumerable.Range(0, ProfileManifests.MaxMods + 1)
            .Select(i => $$"""{"key":"k{{i}}","name":"M","archiveSha256":"{{ShaA}}","enabled":false}""");
        var json = $$"""{"format":"obsidianmm-profile","version":1,"game":"g","name":"n","exportedUtc":"2026-01-01T00:00:00Z","mods":[{{string.Join(",", many)}}]}""";
        Assert.Throws<ProfileManifestException>(() => ProfileManifests.Parse(json));
    }

    // ───────────────────────────── Graph rules ─────────────────────────────

    [Fact]
    public void Cycles_are_found_before_they_are_added()
    {
        IReadOnlyList<ModRelation> chain = [new(1, 2, ModRelationKind.Requires), new(2, 3, ModRelationKind.Requires)];

        Assert.Equal(new long[] { 3, 1, 2, 3 }, ModGraph.CycleIfAdded(chain, 3, 1));
        Assert.Null(ModGraph.CycleIfAdded(chain, 1, 3));
        Assert.Equal(new long[] { 4, 4 }, ModGraph.CycleIfAdded(chain, 4, 4));
        Assert.Null(ModGraph.CycleIfAdded([new(1, 2, ModRelationKind.Incompatible)], 2, 1)); // Conflicts are not requirements.
    }

    [Fact]
    public void Depth_counts_the_longest_requirement_chain()
    {
        IReadOnlyCollection<ModRelation> relations = [new(1, 2, ModRelationKind.Requires), new(2, 3, ModRelationKind.Requires), new(1, 3, ModRelationKind.Requires)];

        Assert.Equal(2, ModGraph.Depth(relations, 1));
        Assert.Equal(1, ModGraph.Depth(relations, 2));
        Assert.Equal(0, ModGraph.Depth(relations, 3));
        Assert.Null(ModGraph.FindCycle(relations));
        Assert.NotNull(ModGraph.FindCycle([.. relations, new(3, 1, ModRelationKind.Requires)]));
    }
}
