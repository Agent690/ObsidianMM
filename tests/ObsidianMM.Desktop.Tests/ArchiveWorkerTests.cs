using System.ComponentModel;
using ObsidianMM.Core.Archives;
using ObsidianMM.Desktop.Platform;

namespace ObsidianMM.Desktop.Tests;

public sealed class ArchiveWorkerTests
{
    [Fact]
    public async Task A_worker_that_cannot_be_stopped_is_refused_without_hanging()
    {
        using var watchdog = new CancellationTokenSource();
        try
        {
            var error = await Assert.ThrowsAsync<ArchiveRejectedException>(
                () => ArchiveWorker.StopAsync(() => false, () => throw new Win32Exception(5),
                    token => WaitForWorkerAsync(token, watchdog.Token)).WaitAsync(TimeSpan.FromSeconds(20)));

            Assert.Equal(RejectReason.TimedOut, error.Reason);
        }
        finally
        {
            await watchdog.CancelAsync();
        }
    }

    private static async Task WaitForWorkerAsync(CancellationToken token, CancellationToken watchdog)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, watchdog);
        await Task.Delay(Timeout.InfiniteTimeSpan, linked.Token);
    }
}
