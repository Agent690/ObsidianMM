using System.ComponentModel;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Desktop.Platform;

namespace ObsidianMM.Desktop.Tests;

public sealed class ArchiveWorkerTests
{
    [Fact]
    public async Task A_worker_that_cannot_be_stopped_is_refused_without_hanging()
    {
        using var watchdog = new CancellationTokenSource();
        var log = new RecordingLog();
        try
        {
            var error = await Assert.ThrowsAsync<ArchiveRejectedException>(
                () => ArchiveWorker.StopAsync(() => false, () => throw new Win32Exception(5),
                    token => WaitForWorkerAsync(token, watchdog.Token), "fixture-staging", log).WaitAsync(TimeSpan.FromSeconds(20)));

            Assert.Equal(RejectReason.TimedOut, error.Reason);
            Assert.True(error.StagingInUse);
            Assert.Contains("fixture-staging", error.Message, StringComparison.Ordinal);
            Assert.Contains(error.Message, log.Warnings);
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

    private sealed class RecordingLog : IAppLog
    {
        public List<string> Warnings { get; } = [];

        public string Folder => string.Empty;

        public void Write(LogLevel level, string area, string message)
        {
            if (level == LogLevel.Warning)
            {
                Warnings.Add(message);
            }
        }

        public IReadOnlyList<string> ReadRecent(int maxLines) => [];
    }
}
