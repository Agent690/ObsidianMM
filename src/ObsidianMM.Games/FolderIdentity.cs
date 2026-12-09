using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ObsidianMM.Games;

/// <summary>
/// Tells whether two paths name the same folder on disk, however they are spelled: letter case, a trailing separator,
/// an 8.3 short name, a <c>subst</c> drive, or a junction or symbolic link on the way (BUG-040). On Windows the folder's
/// volume serial number and file id decide. Where those cannot be read (the folder is missing, or the file system has
/// no file ids) the full paths are compared, ignoring case.
/// </summary>
public static partial class FolderIdentity
{
    private const uint FileReadAttributes = 0x80;
    private const uint FileShareReadWriteDelete = 0x7;
    private const uint OpenExisting = 3;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const int FileIdInfoClass = 18;
    private const uint FileIdInfoSize = 24;

    public static bool IsSameFolder(string first, string second)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(first);
        ArgumentException.ThrowIfNullOrWhiteSpace(second);

        if (TryGetId(first) is { } a && TryGetId(second) is { } b)
        {
            return a.VolumeSerialNumber == b.VolumeSerialNumber && a.FileIdLow == b.FileIdLow && a.FileIdHigh == b.FileIdHigh;
        }

        return string.Equals(Normalise(first), Normalise(second), StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalise(string path)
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

    private static FileIdInfo? TryGetId(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var full = Normalise(path);
        if (!Path.IsPathFullyQualified(full))
        {
            return null;
        }

        // Opened for attributes only, following links (that is the point), with every kind of sharing allowed.
        var native = full.StartsWith(@"\\", StringComparison.Ordinal) ? full : @"\\?\" + full;
        using var handle = CreateFile(native, FileReadAttributes, FileShareReadWriteDelete, IntPtr.Zero, OpenExisting,
            FileFlagBackupSemantics, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            return null;
        }

        return GetFileInformationByHandleEx(handle, FileIdInfoClass, out var info, FileIdInfoSize) ? info : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileIdInfo
    {
        public ulong VolumeSerialNumber;
        public ulong FileIdLow;
        public ulong FileIdHigh;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes,
        uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass, out FileIdInfo info, uint bufferSize);
}
