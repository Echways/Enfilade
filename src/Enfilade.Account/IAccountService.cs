using System.Security.Claims;

namespace Enfilade.Account;

public interface IAccountService
{
    Task<AccountSnapshot> LoadAsync(ClaimsPrincipal user, CancellationToken cancellationToken);

    Task<Uri> OpenBillingAsync(ClaimsPrincipal user, BillingPurpose purpose, CancellationToken cancellationToken);
}

public enum BillingPurpose
{
    Subscribe,
    ManageSubscription,
    ManagePayment,
}
