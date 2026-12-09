using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Games.Classification;

/// <summary>
/// Recognises frameworks and framework mods by their exact, documented layout (Phase 15). Anything that does not match
/// exactly stops; nothing is guessed. Only frameworks listed in the game profile are considered.
/// <list type="bullet">
/// <item>A framework: its proxy DLL plus its own folder containing the signature file, and nothing else.</item>
/// <item>A UE4SS mod: one or more folders with <c>Scripts\main.lua</c> or <c>dlls\main.dll</c>, and nothing else.</item>
/// <item>A CSharpLoader mod: one or more folders under <c>CSharpLoader\Mods</c>, with at least one DLL, and nothing else.</item>
/// </list>
/// Documentation outside the layout is ignored; inside it (for example a mod's <c>enabled.txt</c>) it is part of the mod.
/// </summary>
internal static class FrameworkLayouts
{
    private static readonly HashSet<string> Documentation = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".pdf", ".rtf", ".nfo", ".htm", ".html",
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp",
    };

    public sealed record Match(PackageKind Kind, ClassificationStatus Status, IReadOnlyList<TargetFile> Files, IReadOnlyList<string> Ignored,
        IReadOnlyList<Requirement> Requirements, IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings);

    public static Match? TryClassify(IReadOnlyList<StagedFile> files, GameProfile profile)
    {
        foreach (var framework in profile.Frameworks)
        {
            var match = Framework(files, framework) ?? FrameworkMod(files, framework);
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

    // ───────────────────────────── The framework itself ─────────────────────────────

    private static Match? Framework(IReadOnlyList<StagedFile> files, FrameworkProfile framework)
    {
        foreach (var proxy in files.Where(f => Name(f.RelativePath).Equals(framework.ProxyFileName, StringComparison.OrdinalIgnoreCase)))
        {
            var prefix = Parent(proxy.RelativePath);
            var signature = Join(prefix, framework.FolderName + "\\" + framework.SignatureFile);
            if (files.Any(f => f.RelativePath.Equals(signature, StringComparison.OrdinalIgnoreCase)))
            {
                return Map(files, prefix, framework);
            }

            if (files.Any(f => f.RelativePath.Equals(Join(prefix, framework.SignatureFile), StringComparison.OrdinalIgnoreCase)))
            {
                return Refuse(PackageKind.Framework, ClassificationStatus.Unsupported,
                    $"This matches an older layout for {framework.DisplayName} ({framework.SignatureFile} next to {framework.ProxyFileName}). "
                    + $"Only the current layout is supported: {framework.ProxyFileName} plus a {framework.FolderName} folder. "
                    + "Use a current release from " + (framework.Homepage ?? "the official page") + ".");
            }
        }

        return null;
    }

    private static Match Map(IReadOnlyList<StagedFile> files, string prefix, FrameworkProfile framework)
    {
        var targets = new List<TargetFile>();
        var ignored = new List<string>();
        var outside = new List<string>();
        var folder = framework.FolderName + "\\";
        foreach (var file in files)
        {
            var relative = Relative(prefix, file.RelativePath);
            if (relative is not null && (relative.Equals(framework.ProxyFileName, StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith(folder, StringComparison.OrdinalIgnoreCase)))
            {
                targets.Add(new TargetFile(file.RelativePath, framework.InstallRelativePath + "\\" + relative, file.Sha256, file.SizeBytes));
            }
            else if (IsDocumentation(file.RelativePath))
            {
                ignored.Add(file.RelativePath);
            }
            else
            {
                outside.Add(file.RelativePath);
            }
        }

        if (outside.Count > 0)
        {
            return Refuse(PackageKind.Framework, ClassificationStatus.Unknown,
                $"This looks like {framework.DisplayName}, but it also contains files outside its layout, so nothing will be installed: "
                + string.Join(", ", outside.Take(10)) + ". Install the framework and other mods from separate archives.");
        }

        return new Match(PackageKind.Framework, ClassificationStatus.Ready, targets, ignored, [], [],
        [
            $"Unverified game-loaded code. The files match the {framework.DisplayName} framework layout. File names alone cannot establish the publisher. "
            + "The game can run this code with your Windows account permissions. Verify the source before approving installation.",
            $"Compatibility with the current game build is unconfirmed. After installing, start the game once and confirm it works.",
        ]);
    }

    // ───────────────────────────── Mods that run inside a framework ─────────────────────────────

    private static Match? FrameworkMod(IReadOnlyList<StagedFile> files, FrameworkProfile framework)
    {
        var roots = framework.Id switch
        {
            "ue4ss" => Ue4ssModFolders(files),
            "csharploader" => CSharpModFolders(files, framework),
            _ => [],
        };
        if (roots.Count == 0)
        {
            return null;
        }

        var kind = framework.Id == "csharploader" ? PackageKind.CSharpMod : PackageKind.ScriptMod;
        var targets = new List<TargetFile>();
        var ignored = new List<string>();
        var outside = new List<string>();
        foreach (var file in files)
        {
            var root = roots.FirstOrDefault(r => file.RelativePath.StartsWith(r.Folder + "\\", StringComparison.OrdinalIgnoreCase));
            if (root is not null)
            {
                var rest = file.RelativePath[(root.Folder.Length + 1)..];
                targets.Add(new TargetFile(file.RelativePath, framework.ModsTarget + "\\" + root.Name + "\\" + rest, file.Sha256, file.SizeBytes));
            }
            else if (IsDocumentation(file.RelativePath))
            {
                ignored.Add(file.RelativePath);
            }
            else
            {
                outside.Add(file.RelativePath);
            }
        }

        if (outside.Count > 0)
        {
            return Refuse(kind, ClassificationStatus.Unknown,
                $"This looks like a {framework.DisplayName} mod, but it also contains files outside its mod folder, so nothing will be installed: "
                + string.Join(", ", outside.Take(10)) + ".");
        }

        var problems = targets
            .GroupBy(t => ArchivePathRules.CollisionKey(t.TargetRelativePath), StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => "Two files would install to the same place: " + g.First().TargetRelativePath)
            .ToList();
        if (kind == PackageKind.CSharpMod && !targets.Any(t => t.TargetRelativePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
        {
            problems.Add("No .dll was found in the C# mod folder.");
        }

        if (problems.Count > 0)
        {
            return Refuse(kind, ClassificationStatus.Unknown, problems.ToArray());
        }

        var warnings = new List<string>
        {
            $"Contains code that runs inside the game through {framework.DisplayName}. ObsidianMM never runs it, but the game will. Install it only from a source you trust.",
        };
        if (framework.Id == "ue4ss")
        {
            foreach (var root in roots.Where(r => !targets.Any(t => t.TargetRelativePath.EndsWith("\\" + r.Name + "\\enabled.txt", StringComparison.OrdinalIgnoreCase))))
            {
                warnings.Add($"{root.Name} has no enabled.txt. UE4SS loads it only if it is listed in ue4ss\\Mods\\mods.txt, which ObsidianMM does not change.");
            }
        }

        return new Match(kind, ClassificationStatus.Ready, targets, ignored,
            [new Requirement(framework.Id, framework.DisplayName, null, $"This mod runs inside {framework.DisplayName}, which must be installed and enabled first.")],
            [], warnings);
    }

    private sealed record ModFolder(string Folder, string Name);

    /// <summary>Folders that contain <c>Scripts\main.lua</c> or <c>dlls\main.dll</c>; the folder name is the mod name.</summary>
    private static List<ModFolder> Ue4ssModFolders(IReadOnlyList<StagedFile> files)
    {
        var result = new List<ModFolder>();
        foreach (var file in files)
        {
            var segments = file.RelativePath.Split('\\');
            if (segments.Length < 3)
            {
                continue;
            }

            var marker = (segments[^2], segments[^1]) switch
            {
                var (dir, name) when dir.Equals("Scripts", StringComparison.OrdinalIgnoreCase) && name.Equals("main.lua", StringComparison.OrdinalIgnoreCase) => true,
                var (dir, name) when dir.Equals("dlls", StringComparison.OrdinalIgnoreCase) && name.Equals("main.dll", StringComparison.OrdinalIgnoreCase) => true,
                _ => false,
            };
            if (marker)
            {
                Add(result, string.Join('\\', segments[..^2]), segments[^3]);
            }
        }

        return Outermost(result);
    }

    /// <summary>Folders directly under a <c>CSharpLoader\Mods</c> folder in the archive.</summary>
    private static List<ModFolder> CSharpModFolders(IReadOnlyList<StagedFile> files, FrameworkProfile framework)
    {
        var result = new List<ModFolder>();
        foreach (var file in files)
        {
            var segments = file.RelativePath.Split('\\');
            for (var i = 0; i + 3 < segments.Length; i++)
            {
                if (segments[i].Equals(framework.FolderName, StringComparison.OrdinalIgnoreCase)
                    && segments[i + 1].Equals(framework.ModsFolder, StringComparison.OrdinalIgnoreCase))
                {
                    Add(result, string.Join('\\', segments[..(i + 3)]), segments[i + 2]);
                    break;
                }
            }
        }

        return result;
    }

    private static void Add(List<ModFolder> folders, string folder, string name)
    {
        if (!folders.Any(f => f.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase)))
        {
            folders.Add(new ModFolder(folder, name));
        }
    }

    /// <summary>A mod folder inside another mod folder belongs to the outer one.</summary>
    private static List<ModFolder> Outermost(List<ModFolder> folders) =>
        folders.Where(f => !folders.Any(o => o != f && f.Folder.StartsWith(o.Folder + "\\", StringComparison.OrdinalIgnoreCase))).ToList();

    // ───────────────────────────── Helpers ─────────────────────────────

    private static Match Refuse(PackageKind kind, ClassificationStatus status, params string[] problems) =>
        new(kind, status, [], [], [], problems, []);

    private static bool IsDocumentation(string path) => Documentation.Contains(Path.GetExtension(path)) || DocumentationNames.IsNamedDocument(path);

    private static string Name(string path) => path[(path.LastIndexOf('\\') + 1)..];

    private static string Parent(string path) => path.LastIndexOf('\\') is var i and >= 0 ? path[..i] : string.Empty;

    private static string Join(string prefix, string relative) => prefix.Length == 0 ? relative : prefix + "\\" + relative;

    private static string? Relative(string prefix, string path)
    {
        if (prefix.Length == 0)
        {
            return path;
        }

        return path.StartsWith(prefix + "\\", StringComparison.OrdinalIgnoreCase) ? path[(prefix.Length + 1)..] : null;
    }
}
