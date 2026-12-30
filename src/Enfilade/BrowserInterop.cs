using Microsoft.JSInterop;

namespace Enfilade;

internal static class BrowserInterop
{
    internal static bool Expected(Exception error) =>
        error is JSException
            or OperationCanceledException
            or InvalidOperationException
            or TimeoutException;
}
