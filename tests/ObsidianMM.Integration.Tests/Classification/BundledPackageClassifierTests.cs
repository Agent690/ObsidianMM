using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Integration.Tests.Classification;

/// <summary>
/// A02a: <see cref="BundledPackageClassifier"/> routes each archive to a classifier through the registered descriptor of
/// the canonical bundled profile. For both current games it must give exactly what <see cref="UnrealPackageClassifier"/>
/// gives today. A profile that is not the registered one (unknown id, different case, or the same id with a changed
/// target folder) is refused: nothing is mapped and nothing can be installed.
/// </summary>
public sealed class BundledPackageClassifierTests
{
    private const string ProjectToken = "{P}";

    /// <summary>The fixed reason a profile that is not the registered bundled one is refused with.</summary>
    private const string NotBundledProblem =
        "This game profile does not match a game bundled with ObsidianMM, so the archive was not checked. Nothing will be installed.";

    private static readonly UnrealPackageClassifier Reference = new();

    /// <summary>
    /// Archive layouts covering every outcome. <c>{P}</c> becomes the game's Unreal project folder ("b1", "SB"), so each
    /// layout is meaningful on each game.
    /// </summary>
    private static readonly Dictionary<string, string[]> Cases = new(StringComparer.Ordinal)
    {
        ["pak at the root"] = [@"Cool_P.pak"],
        ["pak with documentation"] = [@"Mod\Cool_P.pak", @"Mod\Readme.txt", @"Mod\preview.PNG"],
        ["full game path into mods"] = [@"CoolMod\{P}\Content\Paks\~mods\Sub\Cool_P.pak"],
        ["packed for the main Paks folder"] = [@"Mod\{P}\Content\Paks\Cool_P.pak"],
        ["pak without _P"] = [@"Mod\Cool.pak"],
        ["pak with matching sig"] = [@"Mod\Cool_P.pak", @"Mod\Cool_P.sig"],
        ["sig without pak"] = [@"Mod\Cool_P.pak", @"Mod\Other_P.sig"],
        ["complete IoStore"] = [@"Mod\Cool_P.pak", @"Mod\Cool_P.utoc", @"Mod\Cool_P.ucas"],
        ["IoStore missing ucas"] = [@"Mod\Cool_P.pak", @"Mod\Cool_P.utoc"],
        ["IoStore missing pak"] = [@"Mod\Cool_P.utoc", @"Mod\Cool_P.ucas"],
        ["IoStore missing utoc"] = [@"Mod\Cool_P.pak", @"Mod\Cool_P.ucas"],
        ["two files to one place"] = [@"Mod\Cool_P.pak", @"Mod\~mods\Cool_P.pak"],
        ["exclusive options"] = [@"Option A - Dark\Cloak_P.pak", @"Option B - Light\Cloak_P.pak"],
        ["combinable options"] = [@"Main\Cool_P.pak", @"Optional\CoolExtra_P.pak"],
        ["options with game path"] = [@"OptionA\{P}\Content\Paks\~mods\X_P.pak", @"OptionB\{P}\Content\Paks\~mods\X_P.pak"],
        ["IoStore options"] = [@"A\X_P.pak", @"A\X_P.utoc", @"A\X_P.ucas", @"B\X_P.pak", @"B\X_P.utoc", @"B\X_P.ucas"],
        ["unknown config file"] = [@"Mod\Cool_P.pak", @"Mod\Engine.ini"],
        ["unknown binary"] = [@"Mod\Cool_P.pak", @"Mod\data.bin"],
        ["documentation only"] = [@"Mod\Readme.txt"],
        ["native asi with pak"] = [@"Cool\Cool.asi", @"Cool\Cool_P.pak"],
        ["proxy dll with another dll"] = [@"dwmapi.dll", @"other.dll"],
        ["loose dll"] = [@"Other\thing.dll"],
        ["LogicMods blueprint"] = [@"Mod\{P}\Content\Paks\LogicMods\Cool.pak"],
        ["loose Lua script"] = [@"Scripts\main.lua"],
        ["UE4SS current layout"] =
        [
            @"UE4SS_v3\dwmapi.dll", @"UE4SS_v3\ue4ss\UE4SS.dll", @"UE4SS_v3\ue4ss\UE4SS-settings.ini",
            @"UE4SS_v3\ue4ss\Mods\mods.txt", @"UE4SS_v3\ue4ss\Mods\BPModLoaderMod\Scripts\main.lua", @"UE4SS_v3\README.md",
        ],
        ["UE4SS with game path"] = [@"{P}\Binaries\Win64\dwmapi.dll", @"{P}\Binaries\Win64\ue4ss\UE4SS.dll"],
        ["UE4SS with a pak"] = [@"dwmapi.dll", @"ue4ss\UE4SS.dll", @"Cool_P.pak"],
        ["CSharpLoader"] =
        [
            @"version.dll", @"CSharpLoader\CSharpManager.bin", @"CSharpLoader\CSharpModBase.dll", @"CSharpLoader\0Harmony.dll",
            @"CSharpLoader\b1cs.ini",
        ],
        ["CSharpLoader mod"] =
        [
            @"{P}\Binaries\Win64\CSharpLoader\Mods\BlackMythMap\BlackMythMap.dll", @"{P}\Binaries\Win64\CSharpLoader\Mods\BlackMythMap\config.json",
        ],
        ["UE4SS Lua mod"] = [@"Mod\ue4ss\Mods\Cool\Scripts\main.lua", @"Mod\ue4ss\Mods\Cool\enabled.txt", @"Mod\readme.txt"],
        ["UE4SS Lua mod folder"] = [@"Cool\Scripts\main.lua", @"Cool\Scripts\helper.lua"],
        ["UE4SS dll mod folder"] = [@"Cool\dlls\main.dll", @"Cool\enabled.txt"],
        ["mixed script layouts"] = [@"Cool\Scripts\main.lua", @"ue4ss\Mods\mods.txt", @"Other\thing.dll"],
    };

    public static TheoryData<string, string> CanonicalCases()
    {
        var data = new TheoryData<string, string>();
        foreach (var profile in CanonicalProfiles())
        {
            foreach (var name in Cases.Keys)
            {
                data.Add(profile.AdapterId, name);
            }
        }

        return data;
    }

    public static TheoryData<string> CanonicalIds()
    {
        var data = new TheoryData<string>();
        foreach (var profile in CanonicalProfiles())
        {
            data.Add(profile.AdapterId);
        }

        return data;
    }

    private static IEnumerable<GameProfile> CanonicalProfiles() => [GameProfiles.BlackMythWukong, GameProfiles.StellarBlade];

    private static GameProfile Canonical(string adapterId) => CanonicalProfiles().Single(p => p.AdapterId == adapterId);

    private static string ProjectFolder(GameProfile profile) => profile.ModsRelativePath.Split('\\', 2)[0];

    private static StagingResult StagingFor(GameProfile profile, string caseName) =>
        Staging(Cases[caseName].Select(p => p.Replace(ProjectToken, ProjectFolder(profile), StringComparison.Ordinal)).ToArray());

    private static StagingResult Staging(params string[] paths) => new(
        "id", @"C:\staging\id", ArchiveFormat.Zip,
        paths.Select((p, i) => new StagedFile(p, 100 + i, Convert.ToHexStringLower(BitConverter.GetBytes(i)).PadRight(64, '0'), FileTypePolicy.Classify(p))).ToList(),
        [], ScanReport.NotChecked("test"));

    [Fact]
    public void Is_a_parameterless_package_classifier()
    {
        Assert.True(typeof(IPackageClassifier).IsAssignableFrom(typeof(BundledPackageClassifier)));
        Assert.NotNull(typeof(BundledPackageClassifier).GetConstructor(Type.EmptyTypes));
        Assert.IsAssignableFrom<IPackageClassifier>(new BundledPackageClassifier());
    }

    [Theory]
    [MemberData(nameof(CanonicalCases))]
    public void Gives_the_same_result_as_the_unreal_classifier(string adapterId, string caseName)
    {
        var profile = Canonical(adapterId);
        var staging = StagingFor(profile, caseName);

        var expected = Reference.Classify(staging, profile);
        var actual = new BundledPackageClassifier().Classify(staging, profile);

        AssertSameResult(expected, actual);
    }

    [Theory]
    [MemberData(nameof(CanonicalIds))]
    public void Parity_cases_cover_every_outcome(string adapterId)
    {
        // Guards the parity theory: if the reference stopped reaching an outcome, the comparison would prove less.
        var profile = Canonical(adapterId);
        var statuses = Cases.Keys.Select(name => Reference.Classify(StagingFor(profile, name), profile).Status).ToHashSet();

        Assert.Contains(ClassificationStatus.Ready, statuses);
        Assert.Contains(ClassificationStatus.NeedsChoice, statuses);
        Assert.Contains(ClassificationStatus.Unknown, statuses);
        Assert.Contains(ClassificationStatus.Unsupported, statuses);
    }

    [Theory]
    [MemberData(nameof(CanonicalIds))]
    public void Repeated_calls_and_instances_agree(string adapterId)
    {
        var profile = Canonical(adapterId);
        var staging = StagingFor(profile, "complete IoStore");
        var classifier = new BundledPackageClassifier();

        var first = classifier.Classify(staging, profile);

        AssertSameResult(first, classifier.Classify(staging, profile));
        AssertSameResult(first, new BundledPackageClassifier().Classify(staging, profile));
    }

    [Theory]
    [InlineData("unknown-game")]
    [InlineData("Black-Myth-Wukong")]
    [InlineData("BLACK-MYTH-WUKONG")]
    [InlineData("Stellar-Blade")]
    [InlineData("")]
    public void Unregistered_adapter_is_unsupported(string adapterId)
    {
        var profile = GameProfiles.BlackMythWukong with { AdapterId = adapterId };

        foreach (var caseName in new[] { "pak at the root", "complete IoStore", "exclusive options", "UE4SS current layout" })
        {
            AssertRefused(new BundledPackageClassifier().Classify(StagingFor(profile, caseName), profile), caseName);
        }
    }

    [Theory]
    [InlineData(@"b1\Binaries\Win64")]
    [InlineData(@"SB\Content\Paks\~mods")]
    [InlineData(@"b1\Content\Paks")]
    [InlineData(@"b1\Content\Paks\~mods\Nested")]
    public void Wukong_with_a_changed_target_folder_is_unsupported(string modsRelativePath)
    {
        var spoofed = GameProfiles.BlackMythWukong with { ModsRelativePath = modsRelativePath };
        Assert.Equal(GameProfiles.BlackMythWukong.AdapterId, spoofed.AdapterId);

        foreach (var caseName in new[] { "pak at the root", "complete IoStore", "exclusive options", "UE4SS current layout", "CSharpLoader" })
        {
            AssertRefused(new BundledPackageClassifier().Classify(Staging(Cases[caseName]), spoofed), caseName);
        }
    }

    [Theory]
    [InlineData(@"SB\Content\Paks")]
    [InlineData(@"b1\Content\Paks\~mods")]
    [InlineData(@"SB\Binaries\Win64")]
    public void Stellar_blade_with_a_changed_target_folder_is_unsupported(string modsRelativePath)
    {
        var spoofed = GameProfiles.StellarBlade with { ModsRelativePath = modsRelativePath };
        Assert.Equal(GameProfiles.StellarBlade.AdapterId, spoofed.AdapterId);

        foreach (var caseName in new[] { "pak at the root", "complete IoStore", "exclusive options" })
        {
            AssertRefused(new BundledPackageClassifier().Classify(Staging(Cases[caseName]), spoofed), caseName);
        }
    }

    [Theory]
    [MemberData(nameof(CanonicalCases))]
    public void Verified_installation_profile_gives_the_same_result_as_the_unreal_classifier(string adapterId, string caseName)
    {
        // A per-build verified installation is classified with Evaluate's effective profile: a clone of the bundled
        // profile that differs only in IsVerified. It must be routed exactly like the bundled profile.
        var canonical = Canonical(adapterId);
        var effective = VerifiedClone(canonical);
        var staging = StagingFor(canonical, caseName);

        var expected = Reference.Classify(staging, effective);
        var actual = new BundledPackageClassifier().Classify(staging, effective);

        AssertSameResult(expected, actual);
    }

    [Theory]
    [MemberData(nameof(CanonicalIds))]
    public void Verified_installation_profile_is_a_distinct_clone_that_differs_only_in_verification(string adapterId)
    {
        var canonical = Canonical(adapterId);
        var effective = VerifiedClone(canonical);

        Assert.NotSame(canonical, effective);
        Assert.False(canonical.IsVerified);
        Assert.True(effective.IsVerified);
        Assert.Equal(canonical.AdapterId, effective.AdapterId);
        Assert.Equal(canonical.ModsRelativePath, effective.ModsRelativePath);
        Assert.Equal(canonical.RequiredFiles, effective.RequiredFiles);
        Assert.Equal(canonical.RequiredDirectories, effective.RequiredDirectories);
        Assert.Equal(canonical.ProcessNames, effective.ProcessNames);
        Assert.Equal(canonical.Frameworks, effective.Frameworks);
        Assert.Equal(canonical.SaveRoots, effective.SaveRoots);

        var staging = StagingFor(canonical, "complete IoStore");
        Assert.Equal(ClassificationStatus.Ready, new BundledPackageClassifier().Classify(staging, effective).Status);
    }

    [Theory]
    [InlineData(@"b1\Binaries")]
    [InlineData(@"b1\Binaries\Win64\ue4ss")]
    [InlineData(@"b1\Content\Paks\~mods")]
    public void Wukong_with_a_changed_framework_folder_is_unsupported(string installRelativePath)
    {
        var spoofed = GameProfiles.BlackMythWukong with
        {
            Frameworks = [GameProfiles.Ue4ssForWukong with { InstallRelativePath = installRelativePath }, GameProfiles.CSharpLoaderForWukong],
        };
        Assert.Equal(GameProfiles.BlackMythWukong.AdapterId, spoofed.AdapterId);
        Assert.Equal(GameProfiles.BlackMythWukong.ModsRelativePath, spoofed.ModsRelativePath);

        AssertRefusedWithReason(spoofed, "pak at the root", "complete IoStore", "UE4SS current layout", "UE4SS with game path", "CSharpLoader");
    }

    [Fact]
    public void Wukong_without_its_frameworks_is_unsupported()
    {
        var spoofed = GameProfiles.BlackMythWukong with { Frameworks = [] };

        AssertRefusedWithReason(spoofed, "pak at the root", "complete IoStore", "UE4SS current layout");
    }

    [Theory]
    [MemberData(nameof(CanonicalIds))]
    public void Known_game_with_changed_required_files_is_unsupported(string adapterId)
    {
        var canonical = Canonical(adapterId);
        var spoofed = canonical with { RequiredFiles = [$@"{ProjectFolder(canonical)}\Binaries\Win64\Other-Win64-Shipping.exe"] };

        AssertRefusedWithReason(spoofed, "pak at the root", "complete IoStore", "exclusive options");
    }

    [Theory]
    [MemberData(nameof(CanonicalIds))]
    public void Known_game_with_changed_process_names_is_unsupported(string adapterId)
    {
        var canonical = Canonical(adapterId);
        var spoofed = canonical with { ProcessNames = [.. canonical.ProcessNames, "other-game"] };

        AssertRefusedWithReason(spoofed, "pak at the root", "complete IoStore", "exclusive options");
    }

    [Theory]
    [MemberData(nameof(CanonicalIds))]
    public void Known_game_with_changed_save_folders_is_unsupported(string adapterId)
    {
        var canonical = Canonical(adapterId);
        var spoofed = canonical with
        {
            SaveRoots = [.. canonical.SaveRoots, new SaveRootTemplate("other", @"{GameRoot}\Saved\Other", "Other folder")],
        };

        AssertRefusedWithReason(spoofed, "pak at the root", "complete IoStore", "exclusive options");
    }

    [Theory]
    [MemberData(nameof(CanonicalIds))]
    public void Known_game_marked_verified_with_a_changed_target_folder_is_unsupported(string adapterId)
    {
        // Claiming verification does not make a changed profile the registered one.
        var spoofed = Canonical(adapterId) with { IsVerified = true, ModsRelativePath = @"Binaries\Win64" };

        AssertRefusedWithReason(spoofed, "pak at the root", "complete IoStore", "exclusive options");
    }

    [Fact]
    public void Wukong_marked_verified_with_a_changed_framework_folder_is_unsupported()
    {
        var spoofed = GameProfiles.BlackMythWukong with
        {
            IsVerified = true,
            Frameworks = [GameProfiles.Ue4ssForWukong, GameProfiles.CSharpLoaderForWukong with { InstallRelativePath = @"b1\Binaries" }],
        };

        AssertRefusedWithReason(spoofed, "pak at the root", "UE4SS current layout", "CSharpLoader");
    }

    [Theory]
    [MemberData(nameof(CanonicalIds))]
    public void Verified_installation_profile_with_a_changed_target_folder_is_unsupported(string adapterId)
    {
        var canonical = Canonical(adapterId);
        var spoofed = VerifiedClone(canonical) with { ModsRelativePath = $@"{ProjectFolder(canonical)}\Content\Paks" };

        AssertRefusedWithReason(spoofed, "pak at the root", "complete IoStore", "exclusive options");
    }

    [Theory]
    [MemberData(nameof(CanonicalIds))]
    public void Verified_installation_profile_with_changed_required_files_is_unsupported(string adapterId)
    {
        var canonical = Canonical(adapterId);
        var spoofed = VerifiedClone(canonical) with { RequiredFiles = [.. canonical.RequiredFiles, @"Other\Other.exe"] };

        AssertRefusedWithReason(spoofed, "pak at the root", "complete IoStore", "exclusive options");
    }

    [Fact]
    public void Null_staging_throws_like_the_unreal_classifier()
    {
        AssertSameThrow(c => c.Classify(null!, GameProfiles.BlackMythWukong), "staging");
    }

    [Fact]
    public void Null_profile_throws_like_the_unreal_classifier()
    {
        AssertSameThrow(c => c.Classify(Staging(@"Cool_P.pak"), null!), "profile");
    }

    [Fact]
    public void Null_staging_and_profile_throw_like_the_unreal_classifier()
    {
        AssertSameThrow(c => c.Classify(null!, null!), "staging");
    }

    private static void AssertSameThrow(Action<IPackageClassifier> call, string expectedParam)
    {
        var expected = Assert.ThrowsAny<ArgumentException>(() => call(Reference));
        var actual = Assert.ThrowsAny<ArgumentException>(() => call(new BundledPackageClassifier()));

        Assert.Equal(expectedParam, expected.ParamName);
        Assert.Equal(expected.GetType(), actual.GetType());
        Assert.Equal(expected.ParamName, actual.ParamName);
    }

    private static void AssertRefused(ClassificationResult result, string caseName)
    {
        Assert.Equal((caseName, ClassificationStatus.Unsupported), (caseName, result.Status));
        Assert.Equal((caseName, PackageKind.Unknown), (caseName, result.Kind));
        Assert.Equal((caseName, 0), (caseName, result.Files.Count));
        Assert.Equal((caseName, 0), (caseName, result.Variants.Count));
        Assert.Equal((caseName, 0), (caseName, result.Ignored.Count));
        Assert.Equal((caseName, 0), (caseName, result.Requirements.Count));
        Assert.Equal((caseName, 0), (caseName, result.Warnings.Count));
        Assert.Equal((caseName, string.Empty), (caseName, result.Fingerprint));
        Assert.False(result.CanInstall, caseName);

        // One fixed, plain reason. It is the same text for every caller, so no staging path, game folder or other caller
        // value can reach the message.
        var problem = Assert.Single(result.Problems);
        Assert.Equal((caseName, NotBundledProblem), (caseName, problem));
        Assert.DoesNotContain(@"\", problem, StringComparison.Ordinal);
        Assert.DoesNotContain("/", problem, StringComparison.Ordinal);
        Assert.DoesNotContain(":", problem, StringComparison.Ordinal);
    }

    /// <summary>The effective profile the real verification rules give a per-build verified installation.</summary>
    private static GameProfile VerifiedClone(GameProfile canonical)
    {
        const string fingerprint = "v1|17000001|123456789|638000000000000000";
        var record = new GameVerificationRecord(
            1, 1, canonical.AdapterId, fingerprint, "17000001", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), @"C:\backup\verify", null)
        {
            FrameworksChecked = true,
        };

        var status = GameVerificationRules.Evaluate(canonical, record, fingerprint);

        Assert.Equal(VerificationState.Verified, status.State);
        Assert.True(status.AllowsChanges);
        Assert.True(status.EffectiveProfile.IsVerified);
        Assert.NotSame(canonical, status.EffectiveProfile);
        return status.EffectiveProfile;
    }

    private static void AssertRefusedWithReason(GameProfile spoofed, params string[] caseNames)
    {
        foreach (var caseName in caseNames)
        {
            var result = new BundledPackageClassifier().Classify(StagingFor(spoofed, caseName), spoofed);
            AssertRefused(result, caseName);
            // A refused profile must say why: Problems is not empty.
            Assert.NotEqual((caseName, 0), (caseName, result.Problems.Count));
        }
    }

    private static void AssertSameResult(ClassificationResult expected, ClassificationResult actual)
    {
        Assert.Equal(expected.AdapterId, actual.AdapterId);
        Assert.Equal(expected.Kind, actual.Kind);
        Assert.Equal(expected.Status, actual.Status);
        Assert.Equal(expected.CanInstall, actual.CanInstall);
        Assert.Equal(expected.VariantsAreExclusive, actual.VariantsAreExclusive);
        Assert.Equal(expected.Fingerprint, actual.Fingerprint);
        Assert.Equal(expected.Files, actual.Files);

        Assert.Equal(expected.Variants.Count, actual.Variants.Count);
        for (var i = 0; i < expected.Variants.Count; i++)
        {
            Assert.Equal(expected.Variants[i].Id, actual.Variants[i].Id);
            Assert.Equal(expected.Variants[i].Name, actual.Variants[i].Name);
            Assert.Equal(expected.Variants[i].Files, actual.Variants[i].Files);
        }

        Assert.Equal(expected.Ignored, actual.Ignored);
        Assert.Equal(expected.Requirements, actual.Requirements);
        Assert.Equal(expected.Problems, actual.Problems);
        Assert.Equal(expected.Warnings, actual.Warnings);
    }
}
