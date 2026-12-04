namespace ObsidianMM.Infrastructure.Storage;

/// <summary>
/// One running ObsidianMM per data folder (BUG-029). The owner holds <see cref="FileName"/> open with no sharing for the
/// life of the process; Windows releases it when the process ends, including after a crash, so no stale lock is left.
/// A second copy that cannot open it must not run start-up clean-up or recovery against the owner's data.
/// </summary>
public sealed class InstanceLock : IDisposable
{
    public const string FileName = "instance.lock";

    private readonly FileStream _stream;

    private InstanceLock(FileStream stream) => _stream = stream;

    /// <summary>Takes the lock, or returns null when another process already holds it.</summary>
    public static InstanceLock? TryAcquire(string stateRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateRoot);
        Directory.CreateDirectory(stateRoot);
        try
        {
            return new InstanceLock(new FileStream(Path.Combine(stateRoot, FileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }
        catch (IOException)
        {
            return null;
        }
    }

    public void Dispose() => _stream.Dispose();
}
