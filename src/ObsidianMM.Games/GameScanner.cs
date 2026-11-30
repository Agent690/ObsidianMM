using ObsidianMM.Core.Games;

namespace ObsidianMM.Games;

/// <summary>
/// Combines detector results with the installs the user already confirmed. Pure decision logic over read-only checks:
/// it never adds, moves or removes anything. Callers ask the user before acting on New, Moved or Ambiguous results.
/// </summary>
public sealed class GameScanner(IEnumerable<IGameDetector> detectors)
{
    private readonly IReadOnlyList<IGameDetector> _detectors = detectors.ToList();

    public ScanResult Scan(IEnumerable<GameProfile> profiles, IReadOnlyList<KnownInstallation> known)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(known);

        var warnings = new List<string>();
        var checks = new List<InstallationCheck>();
        var newCandidates = new List<GameCandidate>();
        var invalid = new List<GameCandidate>();
        var ambiguous = new List<string>();

        foreach (var profile in profiles)
        {
            var merged = Merge(_detectors.SelectMany(d => SafeDetect(d, profile, warnings)));
            var valid = merged.Where(c => c.Validation.IsValid).ToList();
            invalid.AddRange(merged.Where(c => !c.Validation.IsValid));

            var mine = known.Where(k => k.AdapterId == profile.AdapterId).ToList();
            var knownRoots = new HashSet<string>(mine.Select(k => Normalize(k.RootPath)), StringComparer.OrdinalIgnoreCase);
            var unclaimed = valid.Where(c => !knownRoots.Contains(Normalize(c.RootPath))).ToList();
            var anyPresent = false;

            foreach (var installation in mine)
            {
                var validation = InstallValidator.Validate(profile, installation.RootPath);
                if (validation.IsValid)
                {
                    anyPresent = true;
                    checks.Add(new InstallationCheck(installation, InstallationStatus.Present, [], null));
                }
                else if (unclaimed.Count == 1)
                {
                    // The old folder is gone and exactly one valid install appeared elsewhere: very likely moved.
                    checks.Add(new InstallationCheck(installation, InstallationStatus.Moved, validation.Problems, unclaimed[0].RootPath));
                    unclaimed.Clear();
                }
                else
                {
                    var problems = validation.Problems.ToList();
                    if (unclaimed.Count > 1)
                    {
                        problems.Add("Several possible new locations were found; choose the right one manually.");
                    }

                    checks.Add(new InstallationCheck(installation, InstallationStatus.Missing, problems, null));
                }
            }

            newCandidates.AddRange(unclaimed);
            if (unclaimed.Count > 1 && !anyPresent)
            {
                ambiguous.Add(profile.AdapterId);
            }
        }

        return new ScanResult(checks, newCandidates, invalid, ambiguous, warnings);
    }

    /// <summary>Validates a folder the user picked by hand.</summary>
    public static GameCandidate ValidateManual(GameProfile profile, string folder)
    {
        var validation = InstallValidator.Validate(profile, folder);
        return new GameCandidate(profile.AdapterId, validation.RootPath, [DetectionSource.Manual], null, validation);
    }

    private static IReadOnlyList<GameCandidate> SafeDetect(IGameDetector detector, GameProfile profile, List<string> warnings)
    {
        try
        {
            return detector.Detect(profile, warnings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            warnings.Add($"{detector.Source} detection was skipped ({ex.GetType().Name}).");
            return [];
        }
    }

    /// <summary>The same folder reported by several launchers (any letter case) becomes one candidate.</summary>
    private static List<GameCandidate> Merge(IEnumerable<GameCandidate> candidates)
    {
        var byRoot = new Dictionary<string, GameCandidate>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in candidates)
        {
            var key = Normalize(c.RootPath);
            if (byRoot.TryGetValue(key, out var existing))
            {
                byRoot[key] = existing with
                {
                    Sources = existing.Sources.Union(c.Sources).ToList(),
                    BuildId = existing.BuildId ?? c.BuildId,
                };
            }
            else
            {
                byRoot[key] = c;
            }
        }

        return byRoot.Values.ToList();
    }

    private static string Normalize(string path)
    {
        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path;
        }
    }
}
