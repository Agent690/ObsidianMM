using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Games.Classification;

/// <summary>
/// Classifies staged archives for Unreal Engine games that load mods from a <c>~mods</c> folder (Black Myth: Wukong).
/// Rules, in order:
/// <list type="number">
/// <item>Documentation (readme, images) is ignored, never deployed.</item>
/// <item>Frameworks and framework mods in an exact, known layout (<see cref="FrameworkLayouts"/>) → mapped next to the game executable.</item>
/// <item>Any other native code (DLL/ASI) or scripts (Lua, LogicMods) → not supported.</item>
/// <item>Any other unrecognised file → unknown layout; stop.</item>
/// <item>.pak/.utoc/.ucas/.sig files are mapped into the mods folder. Paths after an existing <c>~mods</c> folder are kept;
/// otherwise files go directly into <c>~mods</c>.</item>
/// <item>IoStore files must come as complete .pak + .utoc + .ucas sets.</item>
/// <item>Payload in more than one folder → the archive offers options; the user chooses. Nothing is guessed.</item>
/// </list>
/// Read-only: it only looks at the staged file list.
/// </summary>
public sealed class UnrealPackageClassifier : IPackageClassifier
{
    private static readonly HashSet<string> Documentation = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".pdf", ".rtf", ".nfo", ".htm", ".html",
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp",
    };

    private static readonly HashSet<string> Payload = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pak", ".utoc", ".ucas", ".sig",
    };

    private const int MaxListed = 10;

    public ClassificationResult Classify(StagingResult staging, GameProfile profile)
    {
        ArgumentNullException.ThrowIfNull(staging);
        ArgumentNullException.ThrowIfNull(profile);

        var framework = FrameworkLayouts.TryClassify(staging.Files, profile);
        if (framework is not null)
        {
            return FromFramework(profile, framework, Fingerprint(staging.Files));
        }

        var ignored = new List<string>();
        var payload = new List<StagedFile>();
        var code = new List<StagedFile>();
        var unknown = new List<string>();

        foreach (var file in staging.Files)
        {
            var ext = Path.GetExtension(file.RelativePath);
            if (file.Risk == FileRisk.GameLoadedCode)
            {
                code.Add(file);
            }
            else if (Documentation.Contains(ext) || DocumentationNames.IsNamedDocument(file.RelativePath))
            {
                ignored.Add(file.RelativePath);
            }
            else if (Segments(file.RelativePath).Any(s => s.Equals("LogicMods", StringComparison.OrdinalIgnoreCase)))
            {
                code.Add(file); // Blueprint mods are loaded by UE4SS, not by the game itself.
            }
            else if (Payload.Contains(ext))
            {
                payload.Add(file);
            }
            else
            {
                unknown.Add(file.RelativePath);
            }
        }

        var fingerprint = Fingerprint(payload.Concat(code));

        if (code.Count > 0)
        {
            var native = code.Any(f => IsNative(f.RelativePath));
            IReadOnlyList<Requirement> requirements = native
                ? []
                : [new Requirement("ue4ss", "UE4SS", null, "Lua and Blueprint (LogicMods) mods run inside the UE4SS framework.")];
            var reason = native
                ? "Contains native code (DLL/ASI) that runs inside the game, but not in a framework layout ObsidianMM knows for this game, so it cannot be installed."
                : "This is a script or Blueprint (LogicMods) mod in a layout ObsidianMM does not support for this game, so it cannot be installed. "
                    + "Supported: UE4SS mod folders with Scripts\\main.lua or dlls\\main.dll.";
            return Result(profile, native ? PackageKind.Framework : PackageKind.ScriptMod, ClassificationStatus.Unsupported,
                [], [], false, ignored, requirements, [reason], [], fingerprint);
        }

        if (unknown.Count > 0)
        {
            return Result(profile, PackageKind.Unknown, ClassificationStatus.Unknown, [], [], false, ignored, [],
                ["Unrecognised files, so nothing will be installed: " + List(unknown)], [], fingerprint);
        }

        if (payload.Count == 0)
        {
            return Result(profile, PackageKind.Unknown, ClassificationStatus.Unknown, [], [], false, ignored, [],
                ["No .pak files were found in this archive."], [], fingerprint);
        }

        var problems = new List<string>();
        var warnings = new List<string>();
        var groups = new SortedDictionary<string, List<TargetFile>>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in payload)
        {
            var (group, sub, outsideMods) = Map(file.RelativePath);
            if (outsideMods)
            {
                warnings.Add($"{file.RelativePath} is packed for the game's main Paks folder; it will go into ~mods instead, which Unreal loads with priority.");
            }

            var target = ArchivePathRules.Normalize(profile.ModsRelativePath + "\\" + sub, out var reason);
            if (target is null)
            {
                problems.Add($"{file.RelativePath}: {reason}");
                continue;
            }

            if (!groups.TryGetValue(group, out var list))
            {
                groups[group] = list = [];
            }

            list.Add(new TargetFile(file.RelativePath, target, file.Sha256, file.SizeBytes));
        }

        foreach (var (group, files) in groups)
        {
            CheckGroup(group, files, problems, warnings);
        }

        var kind = payload.Any(f => Path.GetExtension(f.RelativePath).Equals(".utoc", StringComparison.OrdinalIgnoreCase))
            ? PackageKind.IoStoreMod
            : PackageKind.PakMod;

        if (problems.Count > 0)
        {
            return Result(profile, kind, ClassificationStatus.Unknown, [], [], false, ignored, [], problems, warnings, fingerprint);
        }

        if (groups.Count == 1)
        {
            return Result(profile, kind, ClassificationStatus.Ready, groups.Values.Single(), [], false, ignored, [], [], warnings, fingerprint);
        }

        // Several payload folders: the archive offers options. Exclusive if any two options install the same file name.
        var variants = groups.Select((g, i) => new PackageVariant(
            string.Create(CultureInfo.InvariantCulture, $"v{i + 1}"),
            DisplayName(g.Key, ProjectFolder(profile)),
            g.Value)).ToList();
        var exclusive = variants
            .SelectMany(v => v.Files.Select(f => (v.Id, Key: ArchivePathRules.CollisionKey(f.TargetRelativePath))))
            .GroupBy(x => x.Key, StringComparer.Ordinal)
            .Any(g => g.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() > 1);

        return Result(profile, kind, ClassificationStatus.NeedsChoice, [], variants, exclusive, ignored, [], [], warnings, fingerprint);
    }

    /// <summary>
    /// Splits an archive path into (option group, path inside ~mods). Paths that already contain a <c>~mods</c> folder keep
    /// what follows it; anything else is placed directly in <c>~mods</c> and grouped by its folder in the archive.
    /// </summary>
    internal static (string Group, string SubPath, bool OutsideMods) Map(string relativePath)
    {
        var segments = Segments(relativePath);
        var modsIndex = Array.FindLastIndex(segments, s => s.Equals("~mods", StringComparison.OrdinalIgnoreCase));
        if (modsIndex >= 0 && modsIndex < segments.Length - 1)
        {
            return (string.Join('\\', segments[..modsIndex]), string.Join('\\', segments[(modsIndex + 1)..]), false);
        }

        var pakIndex = Array.FindLastIndex(segments, s => s.Equals("Paks", StringComparison.OrdinalIgnoreCase));
        var outside = pakIndex >= 1 && segments[pakIndex - 1].Equals("Content", StringComparison.OrdinalIgnoreCase) && pakIndex == segments.Length - 2;
        return (string.Join('\\', segments[..^1]), segments[^1], outside);
    }

    /// <summary>
    /// Human name for an option folder: "OptionA\\b1\\Content\\Paks" becomes "OptionA" for Wukong, and
    /// "OptionA\\SB\\Content\\Paks" becomes "OptionA" for Stellar Blade.
    /// </summary>
    internal static string DisplayName(string group, string projectFolder = "b1")
    {
        var project = System.Text.RegularExpressions.Regex.Escape(projectFolder);
        var trimmed = System.Text.RegularExpressions.Regex.Replace(
            group, @"(^|\\)(" + project + @"\\)?Content(\\Paks)?$", string.Empty, System.Text.RegularExpressions.RegexOptions.IgnoreCase,
            TimeSpan.FromMilliseconds(100));
        return trimmed.Length == 0 ? "Main files" : trimmed.Replace('\\', '/');
    }

    /// <summary>The Unreal project folder, the first segment of the mods path ("b1", "SB").</summary>
    internal static string ProjectFolder(GameProfile profile) => profile.ModsRelativePath.Split('\\', 2)[0];

    private static bool IsNative(string path)
    {
        var ext = Path.GetExtension(path);
        return ext.Equals(".dll", StringComparison.OrdinalIgnoreCase) || ext.Equals(".asi", StringComparison.OrdinalIgnoreCase);
    }

    private static void CheckGroup(string group, List<TargetFile> files, List<string> problems, List<string> warnings)
    {
        var label = group.Length == 0 ? "the archive" : group.Replace('\\', '/');

        var duplicates = files.GroupBy(f => ArchivePathRules.CollisionKey(f.TargetRelativePath), StringComparer.Ordinal).Where(g => g.Count() > 1);
        foreach (var dup in duplicates)
        {
            problems.Add($"Two files in {label} would install to the same place: {dup.First().TargetRelativePath}");
        }

        // IoStore: each stem with a .utoc or .ucas needs all three of .pak, .utoc and .ucas.
        var sets = files.GroupBy(f => Path.ChangeExtension(f.TargetRelativePath, null), StringComparer.OrdinalIgnoreCase);
        foreach (var set in sets)
        {
            var exts = set.Select(f => Path.GetExtension(f.TargetRelativePath).ToLowerInvariant()).ToHashSet();
            var name = Path.GetFileName(set.Key);
            if (exts.Contains(".utoc") || exts.Contains(".ucas"))
            {
                var missing = new[] { ".pak", ".utoc", ".ucas" }.Where(e => !exts.Contains(e)).ToList();
                if (missing.Count > 0)
                {
                    problems.Add($"Incomplete IoStore set {name}: missing {string.Join(", ", missing)}.");
                }
            }

            if (exts.Contains(".sig") && !exts.Contains(".pak"))
            {
                problems.Add($"{name}.sig has no matching .pak.");
            }

            if (exts.Contains(".pak") && !name.EndsWith("_P", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add($"{name}.pak does not end in _P. Unreal may not load it as a mod.");
            }
        }
    }

    private static ClassificationResult FromFramework(GameProfile profile, FrameworkLayouts.Match match, string fingerprint)
    {
        var problems = match.Problems.ToList();
        var files = new List<TargetFile>();
        foreach (var file in match.Files)
        {
            var target = ArchivePathRules.Normalize(file.TargetRelativePath, out var reason);
            if (target is null)
            {
                problems.Add($"{file.SourceRelativePath}: {reason}");
                continue;
            }

            files.Add(file with { TargetRelativePath = target });
        }

        var status = problems.Count > 0 && match.Status == ClassificationStatus.Ready ? ClassificationStatus.Unknown : match.Status;
        return Result(profile, match.Kind, status, status == ClassificationStatus.Ready ? files : [], [], false, [.. match.Ignored],
            match.Requirements, problems, match.Warnings, fingerprint);
    }

    private static ClassificationResult Result(
        GameProfile profile, PackageKind kind, ClassificationStatus status, IReadOnlyList<TargetFile> files,
        IReadOnlyList<PackageVariant> variants, bool exclusive, List<string> ignored, IReadOnlyList<Requirement> requirements,
        IReadOnlyList<string> problems, IReadOnlyList<string> warnings, string fingerprint) =>
        new(profile.AdapterId, kind, status, files, variants, exclusive, ignored, requirements, problems,
            warnings.Distinct(StringComparer.Ordinal).ToList(), fingerprint);

    private static string Fingerprint(IEnumerable<StagedFile> files)
    {
        var lines = files
            .Select(f => f.RelativePath.ToUpperInvariant() + ":" + f.Sha256)
            .Order(StringComparer.Ordinal);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));
    }

    private static string[] Segments(string relativePath) => relativePath.Split('\\', StringSplitOptions.RemoveEmptyEntries);

    private static string List(List<string> items) =>
        string.Join(", ", items.Take(MaxListed)) + (items.Count > MaxListed ? $" and {items.Count - MaxListed} more" : string.Empty);
}
