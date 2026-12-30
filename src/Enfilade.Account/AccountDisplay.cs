using System.Globalization;

namespace Enfilade.Account;

internal static class AccountDisplay
{
    internal static string Money(AccountMoney money) =>
        money.Amount.ToString($"N{money.Amount.Scale}", CultureInfo.CurrentCulture) + "\u00A0" + money.Currency;

    internal static string Timestamp(DateTimeOffset date) =>
        date.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture);

    internal static string? Link(Uri? url, string appBase)
    {
        if (url is null)
            return null;

        if (url.IsAbsoluteUri)
            return url.Scheme == Uri.UriSchemeHttps && url.Host.Length > 0 && url.UserInfo.Length == 0 ? url.AbsoluteUri : null;

        var root = new Uri(appBase);
        return Uri.TryCreate(root, url, out var destination) && root.IsBaseOf(destination) && destination.UserInfo.Length == 0
            ? destination.AbsoluteUri
            : null;
    }

    internal static (string Text, Tone Tone) Status(SubscriptionStatus status) => status switch
    {
        SubscriptionStatus.Trialing => (AccountText.Trialing, Tone.Neutral),
        SubscriptionStatus.Active => (AccountText.Active, Tone.Good),
        SubscriptionStatus.PastDue => (AccountText.PastDue, Tone.Bad),
        SubscriptionStatus.Ending => (AccountText.Ending, Tone.Warn),
        SubscriptionStatus.Ended => (AccountText.Ended, Tone.Neutral),
        _ => (AccountText.Unknown, Tone.Neutral),
    };

    internal static (string Text, Tone Tone) Status(InvoiceStatus status) => status switch
    {
        InvoiceStatus.Open => (AccountText.Open, Tone.Warn),
        InvoiceStatus.Paid => (AccountText.Paid, Tone.Good),
        InvoiceStatus.Void => (AccountText.Void, Tone.Neutral),
        InvoiceStatus.Uncollectible => (AccountText.Uncollectible, Tone.Bad),
        _ => (AccountText.Unknown, Tone.Neutral),
    };
}
