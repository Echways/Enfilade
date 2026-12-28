using Microsoft.Extensions.Logging;

namespace Enfilade.Account.Demo;

internal static partial class AccountLog
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Could not load the customer account.")]
    internal static partial void LoadFailed(ILogger logger, Exception exception);
}
