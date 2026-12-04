using ObsidianMM.Infrastructure.Storage;

namespace ObsidianMM.Integration.Tests.Storage;

/// <summary>BUG-029: only one running ObsidianMM may own a data folder, so a second launch never runs start-up clean-up.</summary>
public sealed class InstanceLockTests : StorageFixture
{
    [Fact]
    public void Second_lock_on_the_same_data_folder_is_refused()
    {
        using var first = InstanceLock.TryAcquire(Paths.StateRoot);

        Assert.NotNull(first);
        Assert.Null(InstanceLock.TryAcquire(Paths.StateRoot));
    }

    [Fact]
    public void Lock_is_free_again_once_the_owner_releases_it()
    {
        var first = InstanceLock.TryAcquire(Paths.StateRoot);
        Assert.NotNull(first);
        first.Dispose();

        using var second = InstanceLock.TryAcquire(Paths.StateRoot);
        Assert.NotNull(second);
    }

    [Fact]
    public void Different_data_folders_do_not_block_each_other()
    {
        var other = Path.Combine(Root, "OtherState");

        using var first = InstanceLock.TryAcquire(Paths.StateRoot);
        using var second = InstanceLock.TryAcquire(other);

        Assert.NotNull(first);
        Assert.NotNull(second);
    }
}
