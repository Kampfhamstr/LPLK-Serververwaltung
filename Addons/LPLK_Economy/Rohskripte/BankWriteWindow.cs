namespace LPLK_Economy;

internal sealed class BankWriteWindow(Func<bool> isOpen, Func<CancellationToken,Task> waitForOpen)
{
    private readonly CancellationTokenSource unload = new();

    public bool IsOpen => unload.IsCancellationRequested || isOpen();

    public async Task WaitAsync()
    {
        while (!IsOpen)
        {
            try { await waitForOpen(unload.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (unload.IsCancellationRequested) { }
        }
    }

    // Unload is a synchronous engine lifecycle: finish the ledger even on shutdown with players.
    // An ordinary worker never opens its own window.
    public void BeginUnload()
    {
        unload.Cancel();
    }
}
