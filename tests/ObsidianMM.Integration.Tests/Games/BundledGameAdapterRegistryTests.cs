using ObsidianMM.Core.Games;
using ObsidianMM.Games;

namespace ObsidianMM.Integration.Tests.Games;

/// <summary>
/// A02a: <see cref="GameProfiles.Adapters"/> describes every bundled profile with a schema version, a classifier kind and
/// its capabilities, without changing the existing <see cref="GameProfiles.All"/>, <see cref="GameProfiles.Find"/> and
/// <see cref="GameProfiles.FindByNexusDomain"/> behaviour. Checks compare the games known today by identity and order, so a
/// reviewed game added later does not break them; only "every profile has exactly one descriptor" is compared by count.
/// </summary>
public sealed class BundledGameAdapterRegistryTests
{
    private const string Wukong = "black-myth-wukong";
    private const string StellarBlade = "stellar-blade";

    public static TheoryData<string> AdapterIds()
    {
        var data = new TheoryData<string>();
        foreach (var profile in GameProfiles.All)
        {
            data.Add(profile.AdapterId);
        }

        return data;
    }

    [Fact]
    public void Classifier_kind_values_are_fixed()
    {
        Assert.Equal(0, (int)GameClassifierKind.Unknown);
        Assert.Equal(1, (int)GameClassifierKind.UnrealPackage);
        Assert.Equal(GameClassifierKind.Unknown, default(GameClassifierKind));
    }

    [Fact]
    public void Capabilities_are_independent_flags()
    {
        Assert.True(typeof(GameAdapterCapabilities).IsDefined(typeof(FlagsAttribute), inherit: false));
        Assert.Equal(0, (int)GameAdapterCapabilities.None);
        Assert.Equal(GameAdapterCapabilities.None, default(GameAdapterCapabilities));

        GameAdapterCapabilities[] flags =
        [
            GameAdapterCapabilities.Pak,
            GameAdapterCapabilities.IoStore,
            GameAdapterCapabilities.Frameworks,
            GameAdapterCapabilities.SaveSnapshots,
        ];

        foreach (var flag in flags)
        {
            var value = (long)flag;
            Assert.True(value > 0 && (value & (value - 1)) == 0, $"{flag} must be a single bit.");
        }

        Assert.Equal(flags.Length, flags.Distinct().Count());
    }

    [Fact]
    public void Every_profile_has_one_descriptor_in_the_same_order()
    {
        var all = GameProfiles.All;
        var adapters = GameProfiles.Adapters;

        Assert.Equal(all.Count, adapters.Count);
        for (var i = 0; i < all.Count; i++)
        {
            Assert.Same(all[i], adapters[i].Profile);
        }
    }

    [Fact]
    public void Descriptors_cannot_be_changed_through_the_list()
    {
        var adapters = GameProfiles.Adapters;

        Assert.NotEmpty(adapters);
        Assert.False(adapters is BundledGameAdapter[], "Adapters must not expose a writable array.");
        Assert.False(adapters is List<BundledGameAdapter>, "Adapters must not expose a writable list.");
        if (adapters is IList<BundledGameAdapter> list)
        {
            Assert.Throws<NotSupportedException>(() => list[0] = list[0]);
            Assert.Throws<NotSupportedException>(() => list.Add(list[0]));
        }
    }

    [Fact]
    public void Current_games_keep_their_identity_and_order()
    {
        Assert.True(GameProfiles.All.Count >= 2);
        Assert.Same(GameProfiles.BlackMythWukong, GameProfiles.All[0]);
        Assert.Same(GameProfiles.StellarBlade, GameProfiles.All[1]);
        Assert.Equal(new[] { Wukong, StellarBlade }, GameProfiles.All.Take(2).Select(p => p.AdapterId));

        Assert.True(GameProfiles.Adapters.Count >= 2);
        Assert.Same(GameProfiles.BlackMythWukong, GameProfiles.Adapters[0].Profile);
        Assert.Same(GameProfiles.StellarBlade, GameProfiles.Adapters[1].Profile);
    }

    [Theory]
    [MemberData(nameof(AdapterIds))]
    public void FindAdapter_returns_the_registered_descriptor(string adapterId)
    {
        var expected = Assert.Single(GameProfiles.Adapters, a => string.Equals(a.Profile.AdapterId, adapterId, StringComparison.Ordinal));

        var found = GameProfiles.FindAdapter(adapterId);

        Assert.NotNull(found);
        Assert.Equal(expected, found);
        Assert.Same(GameProfiles.Find(adapterId), found.Profile);
    }

    [Theory]
    [InlineData("BLACK-MYTH-WUKONG")]
    [InlineData("Black-Myth-Wukong")]
    [InlineData("Stellar-Blade")]
    [InlineData("STELLAR-BLADE")]
    [InlineData(" black-myth-wukong")]
    [InlineData("stellar-blade ")]
    [InlineData("blackmythwukong")]
    [InlineData("unknown-game")]
    [InlineData("")]
    public void FindAdapter_matches_exactly_and_returns_null_otherwise(string adapterId)
    {
        Assert.Null(GameProfiles.FindAdapter(adapterId));
        Assert.Null(GameProfiles.Find(adapterId));
    }

    [Fact]
    public void Wukong_descriptor_offers_paks_iostore_frameworks_and_save_snapshots()
    {
        var adapter = GameProfiles.FindAdapter(Wukong);

        Assert.NotNull(adapter);
        Assert.Same(GameProfiles.BlackMythWukong, adapter.Profile);
        Assert.Equal(1, adapter.SchemaVersion);
        Assert.Equal(GameClassifierKind.UnrealPackage, adapter.ClassifierKind);
        Assert.Equal(
            GameAdapterCapabilities.Pak | GameAdapterCapabilities.IoStore | GameAdapterCapabilities.Frameworks | GameAdapterCapabilities.SaveSnapshots,
            adapter.Capabilities);
    }

    [Fact]
    public void Stellar_blade_descriptor_offers_paks_iostore_and_save_snapshots_but_no_frameworks()
    {
        var adapter = GameProfiles.FindAdapter(StellarBlade);

        Assert.NotNull(adapter);
        Assert.Same(GameProfiles.StellarBlade, adapter.Profile);
        Assert.Equal(1, adapter.SchemaVersion);
        Assert.Equal(GameClassifierKind.UnrealPackage, adapter.ClassifierKind);
        Assert.Equal(GameAdapterCapabilities.Pak | GameAdapterCapabilities.IoStore | GameAdapterCapabilities.SaveSnapshots, adapter.Capabilities);
        Assert.False(adapter.Capabilities.HasFlag(GameAdapterCapabilities.Frameworks));
    }

    [Fact]
    public void Descriptor_is_a_value_record()
    {
        var adapter = GameProfiles.FindAdapter(Wukong);
        Assert.NotNull(adapter);

        Assert.Equal(adapter, adapter with { });
        Assert.NotEqual(adapter, adapter with { SchemaVersion = 2 });
        Assert.NotEqual(adapter, adapter with { ClassifierKind = GameClassifierKind.Unknown });
        Assert.NotEqual(adapter, adapter with { Capabilities = GameAdapterCapabilities.None });
        Assert.NotEqual(adapter, adapter with { Profile = GameProfiles.StellarBlade });
    }

    [Fact]
    public void Existing_lookups_still_return_the_same_profiles()
    {
        Assert.Same(GameProfiles.BlackMythWukong, GameProfiles.Find(Wukong));
        Assert.Same(GameProfiles.StellarBlade, GameProfiles.Find(StellarBlade));

        Assert.Same(GameProfiles.BlackMythWukong, GameProfiles.FindByNexusDomain("blackmythwukong"));
        Assert.Same(GameProfiles.BlackMythWukong, GameProfiles.FindByNexusDomain("BlackMythWukong"));
        Assert.Same(GameProfiles.StellarBlade, GameProfiles.FindByNexusDomain("stellarblade"));
        Assert.Same(GameProfiles.StellarBlade, GameProfiles.FindByNexusDomain("STELLARBLADE"));
        Assert.Null(GameProfiles.FindByNexusDomain("unknowngame"));
        Assert.Null(GameProfiles.FindByNexusDomain(Wukong));

        Assert.Equal(new[] { GameProfiles.Ue4ssForWukong, GameProfiles.CSharpLoaderForWukong }, GameProfiles.BlackMythWukong.Frameworks);
        Assert.Empty(GameProfiles.StellarBlade.Frameworks);
        Assert.NotEmpty(GameProfiles.BlackMythWukong.SaveRoots);
        Assert.NotEmpty(GameProfiles.StellarBlade.SaveRoots);
    }
}
