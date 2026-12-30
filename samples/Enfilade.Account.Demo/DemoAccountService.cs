using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Enfilade.Account.Demo;

internal sealed class DemoAccountService(DemoCustomer customer) : IAccountService
{
    public Task<AccountSnapshot> LoadAsync(ClaimsPrincipal user, CancellationToken cancellationToken) =>
        Task.FromResult(customer.Load(user));

    public Task<Uri> OpenBillingAsync(ClaimsPrincipal user, BillingPurpose purpose, CancellationToken cancellationToken)
    {
        DemoCustomer.EnsureAllowed(customer.Load(user), purpose);
        return Task.FromResult(new Uri(BillingPath(purpose), UriKind.Relative));
    }

    // Local simulation only. This stable route does not create a provider session.
    internal static string BillingPath(BillingPurpose purpose) => $"demo/billing/{purpose}";
}

internal sealed class DemoCustomer
{
    internal const string Id = "fieldwork-demo";
    internal const string InvoicePath = "demo/invoice";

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
            new("FW-2026-0124", DateTimeOffset.UtcNow.AddDays(-12), Price, InvoiceStatus.Paid, new(InvoicePath, UriKind.Relative)),
            new("FW-2026-0112", DateTimeOffset.UtcNow.AddDays(-42), Price, InvoiceStatus.Paid),
            new("FW-2026-0103", DateTimeOffset.UtcNow.AddDays(-72), Price, InvoiceStatus.Paid),
            new("FW-2026-0091", DateTimeOffset.UtcNow.AddDays(-102), Price, InvoiceStatus.Paid),
            new("FW-2026-0082", DateTimeOffset.UtcNow.AddDays(-132), Price, InvoiceStatus.Paid),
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

    internal string? InvoiceText(ClaimsPrincipal user)
    {
        foreach (var invoice in Load(user).Invoices)
        {
            if (invoice.DocumentUrl?.OriginalString == InvoicePath)
                return FormattableString.Invariant($"{invoice.Number}\nFieldwork Studio · {invoice.Total.Amount:F2} {invoice.Total.Currency}\n{invoice.Status}\nDemonstration invoice");
        }

        return null;
    }

    internal AccountSnapshot Apply(ClaimsPrincipal user, BillingPurpose purpose, bool renew)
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
                BillingPurpose.ManageSubscription => _account with
                {
                    Subscription = renew
                        ? Studio(_account.Subscription!.PeriodEndsAt)
                        : _account.Subscription! with { Status = SubscriptionStatus.Ending, NextPayment = null, NextPaymentAt = null },
                },
                _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
            };
            return _account;
        }
    }

    internal static void EnsureAllowed(AccountSnapshot account, BillingPurpose purpose)
    {
        if (!IsAllowed(account, purpose))
            throw new PanelException(DemoText.BillingUnavailable);
    }

    internal static bool IsAllowed(AccountSnapshot account, BillingPurpose purpose) => purpose switch
    {
        BillingPurpose.Subscribe => account.CanSubscribe,
        BillingPurpose.ManageSubscription => account.CanManageSubscription && account.Subscription is not null,
        BillingPurpose.ManagePayment => account.CanManagePayment,
        _ => false,
    };

    private static void EnsureCustomer(ClaimsPrincipal user)
    {
        var trusted = user.Identities
            .Where(identity => identity.IsAuthenticated &&
                identity.AuthenticationType == CookieAuthenticationDefaults.AuthenticationScheme)
            .Take(2)
            .ToArray();
        if (trusted.Length != 1)
            throw new UnauthorizedAccessException();

        var identifiers = trusted[0].FindAll(ClaimTypes.NameIdentifier).Take(2).ToArray();
        if (identifiers.Length != 1 || identifiers[0].Value != Id)
            throw new UnauthorizedAccessException();
    }

    private static AccountSubscription Studio(DateTimeOffset? existingPeriodEnd = null)
    {
        var end = existingPeriodEnd ?? DateTimeOffset.UtcNow.AddDays(18);
        return new("Studio", SubscriptionStatus.Active) { PeriodEndsAt = end, NextPayment = Price, NextPaymentAt = end };
    }
}
