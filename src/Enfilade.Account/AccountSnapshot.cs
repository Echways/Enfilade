namespace Enfilade.Account;

public sealed record AccountSnapshot(AccountProfile Profile)
{
    public AccountSubscription? Subscription { get; init; }

    /// <summary>A masked display label, for example “Visa •••• 4242”.</summary>
    public string? PaymentMethod { get; init; }

    public IReadOnlyList<AccountInvoice> Invoices { get; init; } = [];

    public bool CanSubscribe { get; init; }

    public bool CanManageSubscription { get; init; }

    public bool CanManagePayment { get; init; }
}

public sealed record AccountProfile(string Name, string? Email = null, Uri? ManageUrl = null);

public sealed record AccountSubscription(string Plan, SubscriptionStatus Status)
{
    public DateTimeOffset? PeriodEndsAt { get; init; }

    public AccountMoney? NextPayment { get; init; }

    public DateTimeOffset? NextPaymentAt { get; init; }
}

public sealed record AccountInvoice(string Number, DateTimeOffset IssuedAt, AccountMoney Total, InvoiceStatus Status, Uri? DocumentUrl = null);

public sealed record AccountMoney(decimal Amount, string Currency);

public enum SubscriptionStatus
{
    Trialing,
    Active,
    PastDue,
    Ending,
    Ended,
}

public enum InvoiceStatus
{
    Open,
    Paid,
    Void,
    Uncollectible,
}
