using System.Runtime.CompilerServices;

namespace Enfilade.Tests;

public class LayoutLifetimeTests : PanelContext
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RegisterAsync")]
    private static extern Task RegisterAsync(Sheet sheet, Func<Task> subscribe, Func<Task> unsubscribe);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ConfirmAsync")]
    private static extern Task ConfirmAsync(CopyButton button, Func<Task<bool>> copy, Func<CancellationToken, Task> wait);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Escape_subscription_is_released_once_regardless_of_completion_order(bool early)
    {
        var sheet = new Sheet();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var released = 0;
        var registration = RegisterAsync(sheet, () => ready.Task, () =>
        {
            released++;
            return Task.CompletedTask;
        });

        if (early)
            await sheet.DisposeAsync();
        Assert.Equal(0, released);
        ready.SetResult();
        await registration;
        Assert.Equal(early ? 1 : 0, released);
        await sheet.DisposeAsync();
        await sheet.DisposeAsync();
        Assert.Equal(1, released);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failed_copy_invalidates_success_and_old_timers(bool iconOnly)
    {
        var copy = Render<CopyButton>(parameters => parameters
            .Add(button => button.Label, "Copy message")
            .Add(button => button.Value, "message")
            .Add(button => button.IconOnly, iconOnly));
        var old = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var current = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task Write(bool result, Task timer) =>
            copy.InvokeAsync(() => ConfirmAsync(copy.Instance, () => Task.FromResult(result), _ => timer));

        var first = Write(true, old.Task);
        copy.WaitForAssertion(() => Assert.Contains("copied", copy.Find("button").ClassList));
        await Write(false, Task.CompletedTask);
        Assert.DoesNotContain("copied", copy.Find("button").ClassList);
        Assert.Equal(EnfiladeText.CopyFailed, copy.Find("[role=status]").TextContent.Trim());
        Assert.DoesNotContain("sr", copy.Find("[role=status]").ClassList);

        var next = Write(true, current.Task);
        copy.WaitForAssertion(() => Assert.Contains("copied", copy.Find("button").ClassList));
        old.SetResult();
        await first;
        Assert.Equal(EnfiladeText.Copied, copy.Find("[role=status]").TextContent.Trim());
        current.SetResult();
        await next;
        Assert.Empty(copy.Find("[role=status]").TextContent.Trim());
    }

    [Fact]
    public async Task Late_success_cannot_replace_a_newer_failure()
    {
        var copy = Render<CopyButton>(parameters => parameters
            .Add(button => button.Label, "Copy")
            .Add(button => button.Value, "message"));
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var old = copy.InvokeAsync(() => ConfirmAsync(copy.Instance, () =>
        {
            started.SetResult();
            return pending.Task;
        }, _ => Task.CompletedTask));
        await started.Task;

        await copy.InvokeAsync(() => ConfirmAsync(copy.Instance,
            () => Task.FromException<bool>(new OperationCanceledException()),
            _ => Task.CompletedTask));
        pending.SetResult(true);
        await old;

        Assert.DoesNotContain("copied", copy.Find("button").ClassList);
        Assert.Equal(EnfiladeText.CopyFailed, copy.Find("[role=status]").TextContent.Trim());
    }

    [Fact]
    public async Task Disposal_during_failed_registration_still_releases_the_target_once()
    {
        var sheet = new Sheet();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var released = 0;
        var registration = RegisterAsync(sheet, () => ready.Task, () =>
        {
            released++;
            return Task.CompletedTask;
        });
        await sheet.DisposeAsync();
        ready.SetCanceled();
        await registration;
        await sheet.DisposeAsync();
        Assert.Equal(1, released);
    }
}
