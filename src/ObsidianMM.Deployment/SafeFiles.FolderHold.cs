using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Deployment;

public static partial class SafeFiles
{
    private const uint GenericRead = 0x80000000;
    private const uint FileShareRead = 0x1;
    private const uint FileShareWrite = 0x2;
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const uint FileAttributeDirectory = 0x10;
    private const uint FileAttributeReparsePoint = 0x400;

    /// <summary>
    /// Opens every folder from the game root down to <paramref name="directory"/> (which must exist) and keeps them open
    /// until the hold is disposed. The folders are opened for reading WITHOUT delete sharing, so while the hold lasts
    /// Windows refuses to rename, move or delete any of them: none can be swapped for a junction between ObsidianMM's
    /// checks and its write (S01, RISK-001). Each folder is opened without following reparse points and refused if it
    /// is one, so a swap made before the hold is caught as well.
    /// </summary>
    public static FolderHold HoldFolders(string root, string directory, bool createMissing = false)
    {
        var rootFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        if (!PathRules.IsSameOrInside(rootFull, full))
        {
            throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, "The folder is outside the game folder.");
        }

        if (!OperatingSystem.IsWindows())
        {
            EnsureNoLinksOnPath(rootFull, full);
            if (createMissing)
            {
                Directory.CreateDirectory(full);
                EnsureNoLinksOnPath(rootFull, full);
            }

            return new FolderHold([]);
        }

        var handles = new List<SafeFileHandle>();
        try
        {
            var current = rootFull;
            handles.Add(OpenFolder(current, "The game folder"));
            var relative = Path.GetRelativePath(rootFull, full);
            if (relative != ".")
            {
                foreach (var part in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
                {
                    current = Path.Combine(current, part);
                    if (createMissing && !Directory.Exists(current))
                    {
                        Directory.CreateDirectory(current);
                    }

                    handles.Add(OpenFolder(current, $"A folder on the way ({part})"));
                }
            }

            return new FolderHold(handles);
        }
        catch
        {
            foreach (var handle in handles)
            {
                handle.Dispose();
            }

            throw;
        }
    }

    private static SafeFileHandle OpenFolder(string path, string what)
    {
        var native = path.StartsWith(@"\\", StringComparison.Ordinal) ? path : @"\\?\" + path;
        var handle = CreateFile(native, GenericRead, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting,
            FileFlagBackupSemantics | FileFlagOpenReparsePoint, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new IOException($"{what} could not be locked for the change; another program may be using it.", new Win32Exception(error));
        }

        if (!GetFileInformationByHandle(handle, out var info))
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new IOException("Could not read folder information.", new Win32Exception(error));
        }

        if ((info.FileAttributes & FileAttributeReparsePoint) != 0 || (info.FileAttributes & FileAttributeDirectory) == 0)
        {
            handle.Dispose();
            throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, $"{what} is a link or junction, not a real folder.");
        }

        return handle;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes,
        uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);
}

/// <summary>Folders held open by <see cref="SafeFiles.HoldFolders"/>; disposing releases them.</summary>
public sealed class FolderHold : IDisposable
{
    private readonly List<SafeFileHandle> _handles;

    internal FolderHold(List<SafeFileHandle> handles) => _handles = handles;

    /// <summary>How many folders are held (0 off Windows, where the path check is used instead).</summary>
    public int Count => _handles.Count;

    public void Dispose()
    {
        for (var i = _handles.Count - 1; i >= 0; i--)
        {
            _handles[i].Dispose();
        }

        _handles.Clear();
    }
}
