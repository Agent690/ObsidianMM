using ObsidianMM.Core.Tasks;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Integration.Tests.Storage;

public sealed class TaskQueueTests : StorageFixture
{
    private SqliteTaskQueue CreateQueue()
    {
        var db = CreateDatabase();
        db.Migrate();
        return new SqliteTaskQueue(db);
    }

    [Fact]
    public void Enqueue_is_idempotent_by_key()
    {
        var queue = CreateQueue();

        var first = queue.Enqueue("import", "import:abc", "{}", mutatesGameFiles: false);
        var again = queue.Enqueue("import", "import:abc", "{\"different\":true}", mutatesGameFiles: false);

        Assert.True(first.Created);
        Assert.False(again.Created);
        Assert.Equal(first.Id, again.Id);
        Assert.Equal("{}", queue.Get(first.Id)!.Payload);
    }

    [Fact]
    public void Jobs_are_claimed_in_order_and_only_once()
    {
        var queue = CreateQueue();
        var a = queue.Enqueue("k", "a", "{}", false).Id;
        var b = queue.Enqueue("k", "b", "{}", false).Id;

        var first = queue.TryClaimNext();
        var second = queue.TryClaimNext();

        Assert.Equal(a, first!.Id);
        Assert.Equal(TaskState.Running, first.State);
        Assert.Equal(1, first.Attempts);
        Assert.Equal(b, second!.Id);
        Assert.Null(queue.TryClaimNext());
    }

    [Fact]
    public void Complete_finishes_a_running_job_only()
    {
        var queue = CreateQueue();
        var id = queue.Enqueue("k", "a", "{}", false).Id;

        Assert.Throws<InvalidOperationException>(() => queue.Complete(id));
        queue.TryClaimNext();
        queue.Complete(id);

        Assert.Equal(TaskState.Completed, queue.Get(id)!.State);
    }

    [Fact]
    public void Failures_retry_until_the_attempt_limit()
    {
        var queue = CreateQueue();
        var id = queue.Enqueue("k", "a", "{}", false, maxAttempts: 2).Id;

        queue.TryClaimNext();
        queue.Fail(id, "network down");
        Assert.Equal(TaskState.Pending, queue.Get(id)!.State);

        queue.TryClaimNext();
        queue.Fail(id, "still down");
        var job = queue.Get(id)!;
        Assert.Equal(TaskState.Failed, job.State);
        Assert.Equal(2, job.Attempts);
        Assert.Equal("still down", job.LastError);
    }

    [Fact]
    public void Long_errors_are_truncated()
    {
        var queue = CreateQueue();
        var id = queue.Enqueue("k", "a", "{}", false, maxAttempts: 1).Id;
        queue.TryClaimNext();

        queue.Fail(id, new string('x', 10_000));

        Assert.Equal(SqliteTaskQueue.MaxErrorChars, queue.Get(id)!.LastError!.Length);
    }

    [Fact]
    public void Only_pending_jobs_can_be_cancelled()
    {
        var queue = CreateQueue();
        var pending = queue.Enqueue("k", "a", "{}", false).Id;
        var running = queue.Enqueue("k", "b", "{}", false).Id;
        queue.TryClaimNext();
        queue.TryClaimNext();
        queue.Enqueue("k", "c", "{}", false);

        Assert.False(queue.Cancel(pending)); // already claimed
        Assert.False(queue.Cancel(running));
        Assert.True(queue.Cancel(queue.Enqueue("k", "c", "{}", false).Id));
    }

    [Fact]
    public void Restart_reconciliation_requeues_fails_or_blocks_interrupted_jobs()
    {
        var queue = CreateQueue();
        var retryable = queue.Enqueue("download", "d1", "{}", mutatesGameFiles: false, maxAttempts: 3).Id;
        var exhausted = queue.Enqueue("download", "d2", "{}", mutatesGameFiles: false, maxAttempts: 1).Id;
        var deploy = queue.Enqueue("deploy", "p1", "{}", mutatesGameFiles: true, maxAttempts: 3).Id;
        var untouched = queue.Enqueue("download", "d3", "{}", mutatesGameFiles: false).Id;

        // Three jobs were running when the app "crashed"; the fourth never started.
        queue.TryClaimNext();
        queue.TryClaimNext();
        queue.TryClaimNext();

        var result = new SqliteTaskQueue(CreateDatabase()).ReconcileAfterRestart();

        Assert.Equal(new ReconcileResult(Requeued: 1, Failed: 1, RecoveryBlocked: 1), result);
        Assert.Equal(TaskState.Pending, queue.Get(retryable)!.State);
        Assert.Equal(TaskState.Failed, queue.Get(exhausted)!.State);
        Assert.Equal(TaskState.RecoveryBlocked, queue.Get(deploy)!.State);
        Assert.Equal(TaskState.Pending, queue.Get(untouched)!.State);
        Assert.Contains("recovery required", queue.Get(deploy)!.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public void Recovery_blocked_jobs_are_never_claimed()
    {
        var queue = CreateQueue();
        queue.Enqueue("deploy", "p1", "{}", mutatesGameFiles: true);
        queue.TryClaimNext();
        queue.ReconcileAfterRestart();

        Assert.Null(queue.TryClaimNext());
    }

    [Fact]
    public void Oversized_payload_is_rejected()
    {
        var queue = CreateQueue();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            queue.Enqueue("k", "big", new string('x', SqliteTaskQueue.MaxPayloadChars + 1), false));
    }
}
