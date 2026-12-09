namespace ObsidianMM.Core.Deployment;

/// <summary>A file a mod wants in the game folder. <see cref="SourcePath"/> is a verified staged copy, never a download.</summary>
/// <param name="RelativePath">Target relative to the game root, backslash-separated, already validated by archive rules.</param>
/// <param name="ModFileId">Identity of the owning mod file (ModFiles.id). Ownership is tracked per file.</param>
public sealed record DeploymentFile(string RelativePath, string SourcePath, string Sha256, long SizeBytes, long ModFileId);

public enum StepAction
{
    /// <summary>Create a file that does not exist yet.</summary>
    Add,

    /// <summary>The identical file is already deployed by another mod: record a second owner, write nothing.</summary>
    AddOwner,

    /// <summary>Delete a managed file whose last owner is leaving (backed up first).</summary>
    Remove,

    /// <summary>Another owner still needs this file: drop only this owner, keep the file.</summary>
    RemoveOwner,

    /// <summary>
    /// Repair: put a managed file back to the content its owners recorded. Ownership does not change. If something is
    /// at the target (a changed copy), it is backed up first and kept in the transaction's backup folder.
    /// </summary>
    Restore,
}

/// <summary>One step of a plan, with what the disk must look like right before it runs.</summary>
/// <param name="ExpectedSha256">Current content that must be on disk before the step (null = the file must not exist).</param>
/// <param name="NewSha256">Content after the step (null = the file must not exist).</param>
public sealed record PlannedStep(
    int Seq,
    StepAction Action,
    string RelativePath,
    string? SourcePath,
    string? ExpectedSha256,
    string? NewSha256,
    long ModFileId);

public enum PlanKind
{
    Install,
    Uninstall,
    Repair,
}

/// <summary>
/// The exact, previewable list of changes. Bound to a hash so the user approves precisely what will run;
/// any change on disk between preview and execution makes the plan stale and it is refused.
/// </summary>
public sealed record DeploymentPlan(
    long InstallationId,
    string GameRoot,
    string DeployRootRelative,
    PlanKind Kind,
    IReadOnlyList<PlannedStep> Steps,
    string PlanHash)
{
    public int FilesWritten => Steps.Count(s => s.Action == StepAction.Add);

    public int FilesRemoved => Steps.Count(s => s.Action == StepAction.Remove);

    public int FilesRestored => Steps.Count(s => s.Action == StepAction.Restore);
}

public sealed record DeploymentResult(long TransactionId, int FilesWritten, int FilesRemoved, int OwnersChanged);

public sealed record RecoveryReport(int RolledBack, int RolledForward, int Blocked, IReadOnlyList<string> Problems)
{
    public static RecoveryReport Clean { get; } = new(0, 0, 0, []);

    public bool NeedsAttention => Blocked > 0;
}

public enum RefusalReason
{
    GameRunning,
    RecoveryPending,
    Busy,
    UnsafeTarget,
    OutsideDeployRoot,
    UnmanagedCollision,
    ManagedDrift,
    ConflictingOwner,
    SourceChanged,
    StalePlan,
    NotOwned,
}

/// <summary>The change was refused before anything was modified.</summary>
public sealed class DeploymentRefusedException(RefusalReason reason, string message, string? path = null) : Exception(message)
{
    public RefusalReason Reason { get; } = reason;

    public string? RelativePath { get; } = path;
}

/// <summary>An owner row: which mod file owns a deployed path and what content it put there.</summary>
public sealed record FileOwner(long ModFileId, string Sha256);

public enum TransactionState
{
    Running,
    Committed,
    RolledBack,
    RecoveryBlocked,
}

/// <summary>Database side of deployment. Each method is atomic; the file journal covers the filesystem side.</summary>
public interface IDeploymentStore
{
    IReadOnlyList<FileOwner> GetOwners(long installationId, string relativePath);

    /// <summary>All deployed paths owned by the given mod files.</summary>
    IReadOnlyList<(string RelativePath, FileOwner Owner)> GetOwnedPaths(long installationId, IReadOnlyCollection<long> modFileIds);

    long BeginTransaction(long installationId, PlanKind kind, string planHash);

    /// <summary>
    /// Records ownership and marks the transaction committed in one database transaction. <paramref name="enabled"/>, when
    /// given, saves the mod's new on/off state in that same transaction (BUG-032).
    /// </summary>
    void Commit(long transactionId, long installationId, IReadOnlyList<(string RelativePath, FileOwner Owner)> added, IReadOnlyList<(string RelativePath, long ModFileId)> removed,
        EnabledChange? enabled = null);

    void SetState(long transactionId, TransactionState state);

    TransactionState? GetState(long transactionId);

    /// <summary>The plan hash recorded when the transaction began, or null if the database has no such transaction (BUG-033).</summary>
    string? GetPlanHash(long transactionId);

    /// <summary>Transactions still marked running, e.g. after a crash.</summary>
    IReadOnlyList<long> GetRunningTransactionIds();

    /// <summary>The installation a transaction changes, or null if the transaction is unknown.</summary>
    long? GetInstallationId(long transactionId);

    bool HasBlockedTransactions(long installationId);
}

/// <summary>Reports whether the game is running from an install folder. Deployment never runs while it is.</summary>
public interface IGameRunningProbe
{
    bool IsRunning(string gameRoot);
}

/// <summary>A mod's on/off state in the active profile, saved together with the file change that makes it true (BUG-032).</summary>
public sealed record EnabledChange(long ModVersionId, bool Enabled);
