using System.Security.Claims;

namespace Enfilade.Account;

/// <summary>Provides customer data and creates billing sessions for the authenticated user.</summary>
public interface IAccountService
{
    /// <summary>Loads the profile, subscription, payment summary and recent invoices owned by the user.</summary>
    Task<AccountSnapshot> LoadAsync(ClaimsPrincipal user, CancellationToken cancellationToken);

    /// <summary>Authorizes the requested operation and creates a fresh destination for the user.</summary>
    Task<Uri> OpenBillingAsync(ClaimsPrincipal user, BillingPurpose purpose, CancellationToken cancellationToken);
}

public enum BillingPurpose
{
    Subscribe,
    ManageSubscription,
    ManagePayment,
}
