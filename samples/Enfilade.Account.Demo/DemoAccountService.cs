using System.Security.Claims;

namespace Enfilade.Account.Demo;

internal sealed class DemoAccountService(DemoCustomer customer) : IAccountService
{
    public Task<AccountSnapshot> LoadAsync(ClaimsPrincipal user, CancellationToken cancellationToken) =>
        Task.FromResult(customer.Load(user));

    public Task<Uri> OpenBillingAsync(ClaimsPrincipal user, BillingPurpose purpose, CancellationToken cancellationToken)
    {
        DemoCustomer.EnsureAllowed(customer.Load(user), purpose);
        return Task.FromResult(new Uri($"demo/billing/{purpose}", UriKind.Relative));
    }
}

internal sealed class DemoCustomer
{
    internal const string Id = "fieldwork-demo";

    private static readonly AccountMoney Price = new(24.00m, "USD");
    private readonly object _gate = new();
    private AccountSnapshot _account = new(new AccountProfile("Alex Morgan", "alex.morgan@fieldwork.example"))
    {
        Subscription = Studio(),
        PaymentMethod = "Visa •••• 4242",
        CanManageSubscription = true,
        CanManagePayment = true,
        Invoices =
        [
            new("FW-2026-0124", DateTimeOffset.UtcNow.AddDays(-12), Price, InvoiceStatus.Paid, new("demo/invoice", UriKind.Relative)),
            new("FW-2026-0112", DateTimeOffset.UtcNow.AddDays(-42), Price, InvoiceStatus.Paid),
            new("FW-2026-0103", DateTimeOffset.UtcNow.AddDays(-72), Price, InvoiceStatus.Paid),
        ],
    };

    public DemoCustomer(bool withoutSubscription)
    {
        if (withoutSubscription)
            _account = new(_account.Profile) { CanSubscribe = true };
    }

    internal AccountSnapshot Load(ClaimsPrincipal user)
    {
        EnsureCustomer(user);
        lock (_gate)
            return _account;
    }

    internal void Apply(ClaimsPrincipal user, BillingPurpose purpose)
    {
        EnsureCustomer(user);
        lock (_gate)
        {
            EnsureAllowed(_account, purpose);
            _account = purpose switch
            {
                BillingPurpose.Subscribe => _account with
                {
                    Subscription = Studio(),
                    PaymentMethod = "Visa •••• 4242",
                    CanSubscribe = false,
                    CanManageSubscription = true,
                    CanManagePayment = true,
                },
                BillingPurpose.ManagePayment => _account with { PaymentMethod = "Visa •••• 1881" },
                _ => _account with
                {
                    Subscription = _account.Subscription!.Status == SubscriptionStatus.Ending
                        ? Studio(_account.Subscription.PeriodEndsAt)
                        : _account.Subscription with { Status = SubscriptionStatus.Ending, NextPayment = null, NextPaymentAt = null },
                },
            };
        }
    }

    internal static void EnsureAllowed(AccountSnapshot account, BillingPurpose purpose)
    {
        var allowed = purpose switch
        {
            BillingPurpose.Subscribe => account.CanSubscribe,
            BillingPurpose.ManageSubscription => account.CanManageSubscription,
            BillingPurpose.ManagePayment => account.CanManagePayment,
            _ => false,
        };
        if (!allowed)
            throw new PanelException("This demo action is unavailable.");
    }

    private static void EnsureCustomer(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true || user.FindFirstValue(ClaimTypes.NameIdentifier) != Id)
            throw new UnauthorizedAccessException();
    }

    private static AccountSubscription Studio(DateTimeOffset? existingPeriodEnd = null)
    {
        var end = existingPeriodEnd ?? DateTimeOffset.UtcNow.AddDays(18);
        return new("Studio", SubscriptionStatus.Active) { PeriodEndsAt = end, NextPayment = Price, NextPaymentAt = end };
    }
}
