using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;
using ObsidianMM.Desktop.Platform;

namespace ObsidianMM.Desktop.Tests;

/// <summary>BUG-041: a sender that connects and never finishes must not block link hand-over.</summary>
public sealed class SingleInstanceTests : IDisposable
{
    private static readonly TimeSpan ReadLimit = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly string _pipe = "ObsidianMM-test-" + Guid.NewGuid().ToString("N")[..12];
    private readonly BlockingCollection<string> _received = [];
    private readonly SingleInstance _instance;

    public SingleInstanceTests()
    {
        _instance = new SingleInstance(_pipe, ReadLimit);
        _instance.Listen(_received.Add);
    }

    public void Dispose()
    {
        _instance.Dispose();
        _received.Dispose();
    }

    [Fact]
    public void A_message_is_delivered()
    {
        Assert.True(SendWithin(Patience, "nxm://blackmythwukong/mods/1/files/2"));

        Assert.True(_received.TryTake(out var message, Patience));
        Assert.Equal("nxm://blackmythwukong/mods/1/files/2", message);
    }

    [Fact]
    public void A_sender_that_never_finishes_does_not_block_the_next_one()
    {
        using var stuck = new NamedPipeClientStream(".", _pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        stuck.Connect((int)Patience.TotalMilliseconds);

        Assert.True(SendWithin(Patience, "nxm://blackmythwukong/mods/3/files/4"), "The next sender could not connect while the stuck one held the pipe.");

        Assert.True(_received.TryTake(out var message, Patience));
        Assert.Equal("nxm://blackmythwukong/mods/3/files/4", message);
    }

    [Fact]
    public void Part_of_a_message_from_a_stalled_sender_is_not_delivered()
    {
        using (var stalled = new NamedPipeClientStream(".", _pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly))
        {
            stalled.Connect((int)Patience.TotalMilliseconds);
            var part = Encoding.UTF8.GetBytes("nxm://blackmythwukong/mods/5");
            stalled.Write(part);
            stalled.Flush();

            Assert.True(SendWithin(Patience, "nxm://blackmythwukong/mods/6/files/7"), "The next sender could not connect while the stalled one held the pipe.");
        }

        Assert.True(_received.TryTake(out var message, Patience));
        Assert.Equal("nxm://blackmythwukong/mods/6/files/7", message);
        Assert.False(_received.TryTake(out _, ReadLimit * 2));
    }

    /// <summary>Retries like a second launch would, until the listener accepts the connection or patience runs out.</summary>
    private bool SendWithin(TimeSpan patience, string message)
    {
        var until = DateTime.UtcNow + patience;
        while (DateTime.UtcNow < until)
        {
            if (SingleInstance.TrySend(_pipe, message))
            {
                return true;
            }

            Thread.Sleep(100);
        }

        return false;
    }
}
