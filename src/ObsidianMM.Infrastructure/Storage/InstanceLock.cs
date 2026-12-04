namespace ObsidianMM.Infrastructure.Storage;

/// <summary>
/// BUG-029 placeholder: one running ObsidianMM per data folder. Not implemented yet.
/// </summary>
public sealed class InstanceLock : IDisposable
{
    public const string FileName = "instance.lock";

    private InstanceLock()
    {
    }

    /// <summary>Placeholder: always succeeds.</summary>
    public static InstanceLock? TryAcquire(string stateRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateRoot);
        return new InstanceLock();
    }

    public void Dispose()
    {
    }
}
