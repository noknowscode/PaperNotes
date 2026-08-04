namespace PaperNotes.Services;

/// <summary>
/// Restartable delay: each Signal() resets the quiet period; the callback runs
/// once after <paramref name="delay"/> of silence. Callback exceptions surface
/// through the OnError hook (the save pipeline turns them into a status word).
/// </summary>
public sealed class Debouncer(TimeSpan delay) : IDisposable
{
    private CancellationTokenSource? _cts;

    public Action<Exception>? OnError { get; set; }

    public void Signal(Func<CancellationToken, Task> callback)
    {
        // Cancel but do not dispose: a callback already past its delay may
        // still hold this token mid-save, and disposal there turns a benign
        // supersede into an ObjectDisposedException. GC finalizes timer-free
        // sources without help.
        _cts?.Cancel();
        var cts = new CancellationTokenSource();
        _cts = cts;

        _ = RunAsync(callback, cts.Token);
    }

    private async Task RunAsync(Func<CancellationToken, Task> callback, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, ct).ConfigureAwait(false);
            await callback(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer signal.
        }
        catch (Exception ex)
        {
            OnError?.Invoke(ex);
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
