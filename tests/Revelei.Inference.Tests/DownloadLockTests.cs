namespace Revelei.Inference.Tests;

/// <summary>
/// PB105: one download at a time into a models folder, whichever process asks: the app and
/// revelei-cli take the same lock, so neither resumes a .part file the other is writing.
/// </summary>
public sealed class DownloadLockTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "pb105-lock-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ASecondHolderIsRefusedUntilTheFirstLetsGo()
    {
        DownloadLock first = DownloadLock.TryAcquire(root)!;

        Assert.Null(DownloadLock.TryAcquire(root));

        first.Dispose();
        using DownloadLock? second = DownloadLock.TryAcquire(root);
        Assert.NotNull(second);
    }

    [Fact]
    public async Task AWaiterIsToldOnceAndTakesTheLockWhenItIsFreed()
    {
        DownloadLock first = DownloadLock.TryAcquire(root)!;
        int told = 0;

        Task<DownloadLock> waiting = DownloadLock.AcquireAsync(root, () => told++, TestContext.Current.CancellationToken);
        await Task.Delay(DownloadLock.Poll * 3, TestContext.Current.CancellationToken);
        Assert.False(waiting.IsCompleted);
        first.Dispose();

        using DownloadLock taken = await waiting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(1, told);
    }
}
