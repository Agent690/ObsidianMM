using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace ObsidianMM.Infrastructure.Security;

/// <summary>
/// Creates folders that only the current Windows user (and SYSTEM, for backup and antivirus) can access,
/// with inherited permissions removed (THREAT_MODEL.md: private ACL staging). Refuses folders that are
/// links or junctions, so a planted reparse point cannot redirect ObsidianMM's writes.
/// </summary>
public static class PrivateDirectory
{
    public static DirectoryInfo Ensure(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException("Path must be absolute.", nameof(path));
        }

        var info = new DirectoryInfo(path);
        if (info.Exists)
        {
            RejectReparsePoint(info);
        }
        else
        {
            info.Create();
            info.Refresh();
            RejectReparsePoint(info);
        }

        if (OperatingSystem.IsWindows())
        {
            ApplyPrivateAcl(info);
        }

        return info;
    }

    /// <summary>True if the folder's ACL is protected from inheritance and grants nothing beyond the user and SYSTEM.</summary>
    [SupportedOSPlatform("windows")]
    public static bool IsPrivate(string path)
    {
        var security = new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access);
        if (!security.AreAccessRulesProtected)
        {
            return false;
        }

        var allowed = new HashSet<SecurityIdentifier>
        {
            WindowsIdentity.GetCurrent().User!,
            new(WellKnownSidType.LocalSystemSid, null),
        };

        foreach (FileSystemAccessRule rule in security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType == AccessControlType.Allow && !allowed.Contains((SecurityIdentifier)rule.IdentityReference))
            {
                return false;
            }
        }

        return true;
    }

    [SupportedOSPlatform("windows")]
    private static void ApplyPrivateAcl(DirectoryInfo info)
    {
        var user = WindowsIdentity.GetCurrent().User
            ?? throw new InvalidOperationException("Could not determine the current Windows user.");
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        info.SetAccessControl(security);
    }

    private static void RejectReparsePoint(DirectoryInfo info)
    {
        if (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget is not null)
        {
            throw new IOException($"Refusing to use '{info.FullName}' because it is a link or junction.");
        }
    }
}
