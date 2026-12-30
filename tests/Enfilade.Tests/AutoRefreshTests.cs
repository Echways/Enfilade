using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;

namespace Enfilade.Tests;

public class AutoRefreshTests : PanelContext
{
    private readonly Clock _clock = new();
    private readonly Visibility _visibility = new();

    public AutoRefreshTests()
    {
        Services.Configure<EnfiladeOptions>(options => options.AutoRefreshInterval = TimeSpan.FromMilliseconds(20));
        Services.AddSingleton<TimeProvider>(_clock);
        Services.AddSingleton<IJSRuntime>(_visibility);
    }

    [Fact]
    public async Task Failed_tick_reaches_the_error_boundary()
    {
        var boundary = Render<ErrorBoundary>(parameters => parameters
            .Add<AutoRefresh>(boundary => boundary.ChildContent, refresh => refresh
                .Add(refresh => refresh.OnTick, (Func<Task>)(() => throw new InvalidOperationException("Счётчик недоступен"))))
            .Add(boundary => boundary.ErrorContent, (Exception exception) => $"<p class=\"failed\">{exception.Message}</p>"));

        await boundary.InvokeAsync(_clock.Fire);
        boundary.WaitForAssertion(() => Assert.Equal("Счётчик недоступен", boundary.Find(".failed").TextContent), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Hidden_and_failed_visibility_checks_skip_only_their_own_ticks()
    {
        Services.AddFakeLogging();
        var ticks = 0;
        _visibility.Read = call => call switch
        {
            1 => Task.FromResult(false),
            2 => Task.FromException<bool>(new JSException("temporarily unavailable")),
            _ => Task.FromResult(true),
        };
        var cut = Render<AutoRefresh>(parameters => parameters.Add(refresh => refresh.OnTick, () => { ticks++; }));

        for (var i = 1; i <= 5; i++)
        {
            await cut.InvokeAsync(_clock.Fire);
            Assert.Equal(i, await _visibility.NextAsync());
            await cut.InvokeAsync(() => Assert.Equal(Math.Max(0, i - 2), ticks));
        }
        Assert.Contains(Services.GetFakeLogCollector().GetSnapshot(),
            record => record.Level == LogLevel.Warning && record.Exception is JSException);
    }

    [Fact]
    public async Task Disposal_during_visibility_check_prevents_a_late_tick()
    {
        var visible = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _visibility.Read = _ => visible.Task;
        var ticks = 0;
        var cut = Render<AutoRefresh>(parameters => parameters.Add(refresh => refresh.OnTick, () => { ticks++; }));

        await cut.InvokeAsync(_clock.Fire);
        Assert.Equal(1, await _visibility.NextAsync());
        await cut.InvokeAsync(cut.Instance.Dispose);
        var stopped = cut.Instance.DisposeAsync();
        visible.SetResult(true);
        await stopped.AsTask().WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(0, ticks);
        Assert.True(_clock.Stopped);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(9999L)]
    [InlineData(42949672950000L)]
    public void Unsupported_intervals_are_rejected_by_options(long ticks)
    {
        Services.Configure<EnfiladeOptions>(options => options.AutoRefreshInterval = TimeSpan.FromTicks(ticks));
        Assert.Throws<OptionsValidationException>(() => { _ = Services.GetRequiredService<IOptions<EnfiladeOptions>>().Value; });
    }

    [Theory]
    [InlineData(10000L)]
    [InlineData(42949672940000L)]
    public void Supported_boundaries_are_accepted_by_options(long ticks)
    {
        var interval = TimeSpan.FromTicks(ticks);
        Services.Configure<EnfiladeOptions>(options => options.AutoRefreshInterval = interval);
        Assert.Equal(interval, Services.GetRequiredService<IOptions<EnfiladeOptions>>().Value.AutoRefreshInterval);
    }

    private sealed class Visibility : IJSRuntime
    {
        public Func<int, Task<bool>> Read { get; set; } = _ => Task.FromResult(true);
        private readonly System.Threading.Channels.Channel<int> _calls = System.Threading.Channels.Channel.CreateUnbounded<int>();
        private int _count;
        public ValueTask<int> NextAsync() => _calls.Reader.ReadAsync(Xunit.TestContext.Current.CancellationToken);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, default, args);

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Assert.Equal("enfilade.visible", identifier);
            _calls.Writer.TryWrite(++_count);
            return (TValue)(object)await Read(_count);
        }
    }

    private sealed class Clock : TimeProvider, ITimer
    {
        private TimerCallback? _tick;
        private object? _state;

        public bool Stopped => _tick is null;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Assert.Equal(TimeSpan.FromMilliseconds(20), dueTime);
            Assert.Equal(dueTime, period);
            _tick = callback;
            _state = state;
            return this;
        }

        public void Fire() => (_tick ?? throw new InvalidOperationException())(_state);
        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
        public void Dispose() => _tick = null;
        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
