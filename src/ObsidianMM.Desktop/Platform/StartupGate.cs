namespace ObsidianMM.Desktop.Platform;

/// <summary>What this process does after checking whether another ObsidianMM already owns the data folder.</summary>
internal enum StartupRole
{
    /// <summary>This process owns the data folder and runs normally.</summary>
    Owner,

    /// <summary>Another copy owns it and took the link or the request to come to the front; this process exits.</summary>
    HandedOff,

    /// <summary>Another copy owns it but did not answer; this process exits without touching anything.</summary>
    AlreadyRunning,
}

/// <summary>BUG-029 placeholder. Not implemented yet.</summary>
internal static class StartupGate
{
    /// <summary>Sent instead of a link when a plain second launch asks the open window to come to the front.</summary>
    public const string ActivateMessage = "obsidianmm:activate";

    public static StartupRole Decide(bool ownsDataFolder, string? nxm, Func<string, bool> trySend, TimeSpan patience, Action<TimeSpan> wait)
    {
        ArgumentNullException.ThrowIfNull(trySend);
        ArgumentNullException.ThrowIfNull(wait);
        return StartupRole.Owner;
    }
}
