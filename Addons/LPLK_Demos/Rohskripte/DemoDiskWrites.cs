namespace LPLK_Demos;

internal sealed class DemoDiskWrites(Func<bool> isOpen, Func<CancellationToken, Task> wait, CancellationToken cancellation)
{
    internal const int ChunkSize = 64 * 1024;
    internal static readonly DemoDiskWrites Unrestricted = new(() => true, _ => Task.CompletedTask, CancellationToken.None);
    internal CancellationToken Cancellation => cancellation;

    // The delay or a prior operation may have used the rest of the window.
    internal async ValueTask BeforeIoAsync()
    {
        cancellation.ThrowIfCancellationRequested();
        while (!isOpen())
        {
            await wait(cancellation).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
        }
    }

    internal async Task ReplaceAsync(string path, ReadOnlyMemory<byte> data)
    {
        string temporary = path + ".timeline-incoming";
        await BeforeIoAsync().ConfigureAwait(false);
        AssertRegular(path);
        AssertRegular(temporary);
        await BeforeIoAsync().ConfigureAwait(false);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await BeforeIoAsync().ConfigureAwait(false);
        using (var output = OpenUnbuffered(temporary, FileMode.Create))
        {
            while (!data.IsEmpty)
            {
                int count = Math.Min(ChunkSize, data.Length);
                await BeforeIoAsync().ConfigureAwait(false);
                await output.WriteAsync(data[..count], cancellation).ConfigureAwait(false);
                data = data[count..];
            }
            await BeforeIoAsync().ConfigureAwait(false);
            output.Flush(flushToDisk: true);
        }
        await BeforeIoAsync().ConfigureAwait(false);
        File.Move(temporary, path, overwrite: true);
    }

    // Buffer size 1 disables FileStream's managed write buffering. WriteThrough
    // requests synchronous storage writes so completed chunks do not rely on a
    // later background flush. Disposal submits no additional managed writes.
    internal static FileStream OpenUnbuffered(string path, FileMode mode) =>
        new(path, mode, FileAccess.Write, FileShare.None, 1, FileOptions.Asynchronous | FileOptions.SequentialScan | FileOptions.WriteThrough);

    internal static void AssertRegular(string path)
    {
        if (new FileInfo(path).LinkTarget is not null)
            throw new IOException("Verlinkter Demopfad");
    }
}
