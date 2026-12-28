using Microsoft.Extensions.Logging;

namespace Enfilade.Account;

internal static partial class AccountLog
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Could not load the customer account.")]
    internal static partial void LoadFailed(ILogger logger, Exception exception);
}
