using PaperNotes.Services;

namespace PaperNotes.Tests;

public sealed class DebouncerTests
{
    [Fact]
    public async Task Signal_RunsCallback_AfterQuietPeriod()
    {
        using var debouncer = new Debouncer(TimeSpan.FromMilliseconds(50));
        var tcs = new TaskCompletionSource();

        debouncer.Signal(_ => { tcs.TrySetResult(); return Task.CompletedTask; });

        await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(tcs.Task.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task RapidSignals_CoalesceToOneCallback()
    {
        using var debouncer = new Debouncer(TimeSpan.FromMilliseconds(80));
        var count = 0;
        var tcs = new TaskCompletionSource();

        for (var i = 0; i < 5; i++)
        {
            debouncer.Signal(_ =>
            {
                Interlocked.Increment(ref count);
                tcs.TrySetResult();
                return Task.CompletedTask;
            });
            await Task.Delay(10);
        }

        await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(200); // window for any (incorrect) extra invocations
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task CallbackFailure_ReportsThroughOnError()
    {
        using var debouncer = new Debouncer(TimeSpan.FromMilliseconds(30));
        var tcs = new TaskCompletionSource<Exception>();
        debouncer.OnError = ex => tcs.TrySetResult(ex);

        debouncer.Signal(_ => throw new IOException("disk full"));

        var reported = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsType<IOException>(reported);
    }
}
