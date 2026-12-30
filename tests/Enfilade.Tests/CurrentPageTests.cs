namespace Enfilade.Tests;

public class CurrentPageTests
{
    private static readonly DateTimeOffset Moment = new(2026, 10, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Disposed_source_in_a_pending_snapshot_is_skipped()
    {
        var page = new CurrentPage();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        using var first = page.Track(async () =>
        {
            entered.SetResult();
            await release.Task;
        });
        using var second = page.Track(() => { calls++; return Task.CompletedTask; });

        var pass = page.RefreshAsync();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        second.Dispose();
        release.SetResult();
        await pass.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Overlapping_refreshes_serialize_and_ignore_a_late_report()
    {
        var page = new CurrentPage();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var publish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task late = Task.CompletedTask;
        var calls = 0;
        PageSource? source = null;
        async Task Load()
        {
            var number = ++calls;
            if (number == 1)
            {
                late = ReportLater();
                await release.Task;
            }
            source!.Report(number, Moment);
        }

        async Task ReportLater()
        {
            await publish.Task;
            source!.Report(1, Moment);
        }

        using var registration = page.Track(Load);
        source = registration;
        var first = page.RefreshAsync();
        var second = page.RefreshAsync();
        Assert.Equal(1, calls);
        release.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        publish.SetResult();
        await late.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(2, calls);
        Assert.Equal(2, page.Count);
        Assert.Equal(Moment, page.UpdatedAt);
    }

    [Fact]
    public async Task Reentrant_refresh_does_not_wait_on_its_own_source()
    {
        var page = new CurrentPage();
        var calls = 0;
        using var source = page.Track(async () =>
        {
            if (++calls == 1)
                await page.RefreshAsync();
        });

        await page.RefreshAsync().WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Changed_listeners_are_isolated_and_disposed_reports_are_ignored()
    {
        var page = new CurrentPage();
        var changed = 0;
        page.Changed += () => throw new InvalidOperationException();
        page.Changed += () => changed++;
        var source = page.Track(() => Task.CompletedTask);
        source.Report(2, Moment);
        Assert.Equal(1, changed);
        source.Dispose();
        source.Report(3, Moment);
        source.Dispose();
        Assert.Equal(2, changed);
        Assert.Null(page.Count);
    }

    [Fact]
    public void Page_shows_what_the_first_live_source_reported()
    {
        var page = new CurrentPage();
        using var first = page.Track(() => Task.CompletedTask);
        using var second = page.Track(() => Task.CompletedTask);
        first.Report(12, Moment);
        second.Report(3, Moment);

        Assert.Equal(12, page.Count);
        Assert.Equal(Moment, page.UpdatedAt);
    }

    [Fact]
    public void Disposed_source_leaves_the_page()
    {
        var page = new CurrentPage();
        var source = page.Track(() => Task.CompletedTask);
        source.Report(12, Moment);
        source.Dispose();

        Assert.Null(page.Count);
    }

    [Fact]
    public async Task Refresh_runs_every_source_then_tells_listeners()
    {
        var page = new CurrentPage();
        var calls = new List<string>();
        using var a = page.Track(() => { calls.Add("a"); return Task.CompletedTask; });
        using var b = page.Track(() => { calls.Add("b"); return Task.CompletedTask; });
        page.Refreshed += () => { calls.Add("listener"); return Task.CompletedTask; };

        await page.RefreshAsync();

        Assert.Equal(["a", "b", "listener"], calls);
    }
}
