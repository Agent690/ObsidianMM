using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Infrastructure.Security;

/// <summary>
/// Stores each secret as a DPAPI blob (current-user scope) in a private folder. Plain text never touches disk,
/// names are validated so they cannot form paths, and blobs from another user or another app cannot be read.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class DpapiSecretStore : ISecretStore
{
    private const int MaxSecretChars = 8192;
    private const int MaxBlobBytes = 64 * 1024;

    // Binds blobs to ObsidianMM; changing this would make existing secrets unreadable.
    private static readonly byte[] AppEntropy = Encoding.UTF8.GetBytes("ObsidianMM/secret-store/v1");

    private readonly string _directory;

    public DpapiSecretStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException("Secrets directory must be absolute.", nameof(directory));
        }

        _directory = directory;
    }

    public void Set(string name, string secret)
    {
        var path = PathFor(name);
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(secret.Length, MaxSecretChars, nameof(secret));

        PrivateDirectory.Ensure(_directory);

        var plain = Encoding.UTF8.GetBytes(secret);
        byte[] blob;
        try
        {
            blob = ProtectedData.Protect(plain, Entropy(name), DataProtectionScope.CurrentUser);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }

        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(blob);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    public bool TryGet(string name, out string secret)
    {
        secret = string.Empty;
        var path = PathFor(name);
        var info = new FileInfo(path);
        if (!info.Exists || info.Length == 0 || info.Length > MaxBlobBytes)
        {
            return false;
        }

        byte[]? plain = null;
        try
        {
            plain = ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy(name), DataProtectionScope.CurrentUser);
            secret = Encoding.UTF8.GetString(plain);
            return true;
        }
        catch (CryptographicException)
        {
            // Tampered, copied from another user/machine, or stored under another name.
            return false;
        }
        finally
        {
            if (plain is not null)
            {
                CryptographicOperations.ZeroMemory(plain);
            }
        }
    }

    public bool Remove(string name)
    {
        var path = PathFor(name);
        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    private string PathFor(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!NamePattern().IsMatch(name))
        {
            throw new ArgumentException("Secret names may only use a–z, 0–9, '.', '_' and '-' (1–64 characters).", nameof(name));
        }

        return Path.Combine(_directory, name + ".secret");
    }

    // Including the name stops one secret's blob being swapped in for another.
    private static byte[] Entropy(string name) => [.. AppEntropy, .. Encoding.UTF8.GetBytes("/" + name)];

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{0,63}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
