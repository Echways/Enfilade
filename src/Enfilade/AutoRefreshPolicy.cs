using Microsoft.Extensions.Logging;

namespace Enfilade;

internal static partial class AutoRefreshPolicy
{
    internal static bool Supported(TimeSpan interval) =>
        (long)interval.TotalMilliseconds is >= 1 and <= 0xfffffffeL;

    [LoggerMessage(Level = LogLevel.Warning, Message = "AutoRefresh visibility check failed")]
    internal static partial void VisibilityFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "AutoRefresh could not deliver an exception")]
    internal static partial void DispatchFailed(ILogger logger, Exception exception);
}
