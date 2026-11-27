namespace Revelei.Inference;

/// <summary>
/// PB105: one download at a time into a models folder, across processes. The app's downloads
/// already wait for each other on one in-process gate; revelei-cli is another process, and two
/// writers resuming the same .part file would each verify the other's bytes. Whoever holds
/// <see cref="FileName"/> open in the folder, with no sharing, is the one downloading; the file
/// stays when it is let go, since the next holder only needs to open it.
/// </summary>
public sealed class DownloadLock : IDisposable
{
    /// <summary>The file held open in the models folder.</summary>
    public const string FileName = ".downloading";

    /// <summary>What a waiter says while another process holds the folder.</summary>
    public const string Waiting = "Waiting for another download into this models folder to finish (revelei-cli's, or another Revelei window's)…";

    /// <summary>How long a waiter sleeps between tries.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(500);

    private readonly FileStream held;

    private DownloadLock(FileStream held) => this.held = held;

    /// <summary>Takes the folder's lock if nobody holds it.</summary>
    /// <param name="root">The models folder, created when missing.</param>
    /// <returns>The lock, or null while another download holds it.</returns>
    public static DownloadLock? TryAcquire(string root)
    {
        Directory.CreateDirectory(root);
        try
        {
            return new DownloadLock(new FileStream(Path.Combine(root, FileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }
        catch (IOException)
        {
            return null; // A sharing violation: another process is downloading here.
        }
    }

    /// <summary>Waits for the folder's lock.</summary>
    /// <param name="root">The models folder.</param>
    /// <param name="waiting">Told once, before the first wait, so the person knows why nothing moves.</param>
    /// <param name="cancellation">Stops the wait.</param>
    /// <returns>The lock.</returns>
    public static async Task<DownloadLock> AcquireAsync(string root, Action? waiting, CancellationToken cancellation)
    {
        bool told = false;
        while (true)
        {
            if (TryAcquire(root) is { } taken)
            {
                return taken;
            }

            if (!told)
            {
                waiting?.Invoke();
                told = true;
            }

            await Task.Delay(Poll, cancellation).ConfigureAwait(false);
        }
    }

    /// <summary>Lets the next download into the folder start.</summary>
    public void Dispose() => held.Dispose();
}
