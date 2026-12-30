using Microsoft.Extensions.Logging;
using MudBlazor;

namespace Enfilade;

public sealed partial class CurrentPage
{
    private readonly List<PageSource> _sources = [];
    private readonly ILogger<CurrentPage>? _logger;
    private readonly ISnackbar? _snackbar;
    private long _sequence;

    internal object Gate { get; } = new();

    public CurrentPage() { }

    public CurrentPage(ILogger<CurrentPage> logger, ISnackbar snackbar)
    {
        _logger = logger;
        _snackbar = snackbar;
    }

    public long? Count
    {
        get { lock (Gate) return Shown?.Count; }
    }

    public DateTimeOffset? UpdatedAt
    {
        get { lock (Gate) return Shown?.At; }
    }

    public event Action? Changed;

    public event Func<Task>? Refreshed;

    private PageSource? Shown => _sources.FirstOrDefault(source => source.At is not null);

    public PageSource Track(Func<Task> refresh)
    {
        var source = new PageSource(this, refresh);
        lock (Gate)
            _sources.Add(source);
        return source;
    }

    public async Task RefreshAsync()
    {
        PageSource[] sources;
        long request;
        lock (Gate)
        {
            request = ++_sequence;
            sources = _sources.ToArray();
        }

        foreach (var source in sources)
        {
            try
            {
                await source.RunAsync(request);
            }
            catch (Exception exception)
            {
                Warn("source", exception);
            }
        }

        foreach (var listener in Refreshed?.GetInvocationList().Cast<Func<Task>>() ?? [])
        {
            try
            {
                await listener();
            }
            catch (Exception exception)
            {
                Warn(nameof(Refreshed), exception);
            }
        }
    }

    internal void Leave(PageSource source)
    {
        lock (Gate)
        {
            if (!_sources.Remove(source))
                return;
            source.Disposed = true;
        }
        Announce();
    }

    internal void Announce()
    {
        foreach (var listener in Changed?.GetInvocationList().Cast<Action>() ?? [])
        {
            try
            {
                listener();
            }
            catch (Exception exception)
            {
                Warn(nameof(Changed), exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Page refresh incomplete at {Stage}")]
    private static partial void LogIncomplete(ILogger logger, string stage, Exception exception);

    private void Warn(string stage, Exception exception)
    {
        try
        {
            if (_logger is not null)
                LogIncomplete(_logger, stage, exception);
        }
        catch (Exception failure) { System.Diagnostics.Debug.WriteLine(failure); }

        try
        {
            _snackbar?.Add(EnfiladeText.PageRefreshIncomplete, Severity.Warning);
        }
        catch (Exception failure) { System.Diagnostics.Debug.WriteLine(failure); }
    }
}

public sealed class PageSource : IDisposable
{
    private readonly CurrentPage _page;
    private readonly AsyncLocal<long?> _origin = new();
    private Task _tail = Task.CompletedTask;
    private long _latest;
    private long? _active;

    internal PageSource(CurrentPage page, Func<Task> refresh)
    {
        _page = page;
        Refresh = refresh;
    }

    internal Func<Task> Refresh { get; }

    internal bool Disposed { get; set; }

    internal long? Count { get; private set; }

    internal DateTimeOffset? At { get; private set; }

    internal async Task RunAsync(long request)
    {
        Task previous;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_page.Gate)
        {
            if (Disposed || _origin.Value is not null || request <= _latest)
                return;
            _latest = request;
            previous = _tail;
            _tail = completion.Task;
        }

        await previous;
        try
        {
            lock (_page.Gate)
            {
                if (Disposed)
                    return;
                _active = request;
            }

            _origin.Value = request;
            await Refresh();
        }
        finally
        {
            _origin.Value = null;
            lock (_page.Gate)
                _active = null;
            completion.SetResult();
        }
    }

    public void Report(long count, DateTimeOffset at)
    {
        lock (_page.Gate)
        {
            if (Disposed || (_origin.Value is long request && request != _active))
                return;
            Count = count;
            At = at;
        }
        _page.Announce();
    }

    public void Dispose() => _page.Leave(this);
}
