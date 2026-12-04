namespace ObsidianMM.Desktop.Platform;

/// <summary>BUG-029 placeholder. Not implemented yet.</summary>
internal sealed class PendingLinks
{
    public const int MaxWaiting = 8;

    public void Receive(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
    }

    public void Ready(Action<string> deliver)
    {
        ArgumentNullException.ThrowIfNull(deliver);
    }
}
