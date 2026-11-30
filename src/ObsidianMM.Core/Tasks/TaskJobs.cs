namespace ObsidianMM.Core.Tasks;

/// <summary>Persistent queue states from docs/SMART_MOD_ENGINE.md.</summary>
public enum TaskState
{
    Pending,
    Running,
    Waiting,
    Failed,
    Cancelled,
    Completed,
    RecoveryBlocked,
}

public sealed record TaskJob(
    long Id,
    string Kind,
    string IdempotencyKey,
    string Payload,
    TaskState State,
    int Attempts,
    int MaxAttempts,
    bool MutatesGameFiles,
    string? LastError);

public sealed record EnqueueResult(long Id, bool Created);

public sealed record ReconcileResult(int Requeued, int Failed, int RecoveryBlocked);

/// <summary>
/// Persistent, bounded task queue. Enqueue is idempotent by key. After a crash, jobs that were running
/// are requeued, failed, or (if they could have changed game files) blocked until recovery is resolved.
/// </summary>
public interface ITaskQueue
{
    EnqueueResult Enqueue(string kind, string idempotencyKey, string payload, bool mutatesGameFiles, int maxAttempts = 3);

    TaskJob? TryClaimNext();

    void Complete(long id);

    /// <summary>Records a failure; the job is retried until it reaches its attempt limit.</summary>
    void Fail(long id, string error);

    /// <summary>Cancels a job that has not started. Returns false if it is already running or finished.</summary>
    bool Cancel(long id);

    TaskJob? Get(long id);

    ReconcileResult ReconcileAfterRestart();
}
