using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Deployment;

namespace ObsidianMM.Deployment;

/// <summary>
/// Read-only check of where a package's files would land: exact-path collisions with files ObsidianMM did not install,
/// with other installed mods, and identical files that would be shared. Conflicts inside .pak assets (two mods changing
/// the same game asset under different file names) cannot be detected and are reported as unknown, never as "compatible".
/// </summary>
public sealed class ConflictScanner(IDeploymentStore store)
{
    public const string InternalConflictsNote =
        "ObsidianMM can only detect files with the same name. Two mods that change the same in-game asset under different file names may still conflict.";

    public IReadOnlyList<Conflict> Scan(InstallationTarget installation, string deployRootRelative, IReadOnlyList<TargetFile> files)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(files);

        var conflicts = new List<Conflict>();
        foreach (var file in files)
        {
            string full;
            try
            {
                full = SafeFiles.ResolveTarget(installation.GameRoot, deployRootRelative, file.TargetRelativePath);
            }
            catch (DeploymentRefusedException ex)
            {
                conflicts.Add(new Conflict(ConflictKind.UnmanagedFile, file.TargetRelativePath, ex.Message));
                continue;
            }

            var owners = store.GetOwners(installation.Id, file.TargetRelativePath);
            if (owners.Count > 0)
            {
                conflicts.Add(owners.Any(o => o.Sha256 == file.Sha256)
                    ? new Conflict(ConflictKind.SharedIdentical, file.TargetRelativePath, "Another installed mod has the identical file; it will be shared.")
                    : new Conflict(ConflictKind.OtherModDifferentContent, file.TargetRelativePath, "Another installed mod already provides this file with different content."));
            }
            else if (File.Exists(full))
            {
                conflicts.Add(new Conflict(ConflictKind.UnmanagedFile, file.TargetRelativePath,
                    "A file ObsidianMM did not install is already there and will not be overwritten."));
            }
        }

        return conflicts;
    }
}
