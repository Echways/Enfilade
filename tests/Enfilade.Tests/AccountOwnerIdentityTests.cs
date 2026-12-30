using System.Security.Claims;
using Enfilade.Account;
using Enfilade.Account.Demo;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Enfilade.Tests;

public class AccountOwnerIdentityTests
{
    private const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;

    private static ClaimsIdentity Identity(string? scheme, params string[] ids) =>
        new(ids.Select(id => new Claim(ClaimTypes.NameIdentifier, id)), scheme);

    private static void Denied(params ClaimsIdentity[] identities)
    {
        var customer = new DemoCustomer(withoutSubscription: false);
        var user = new ClaimsPrincipal(identities);
        Assert.Throws<UnauthorizedAccessException>(() => customer.Load(user));
        Assert.Throws<UnauthorizedAccessException>(() => customer.InvoiceText(user));
        Assert.Throws<UnauthorizedAccessException>(() => customer.Apply(user, BillingPurpose.ManagePayment, false));
    }

    [Fact]
    public void Claims_on_untrusted_identities_cannot_supply_the_owner()
    {
        Denied(Identity(Scheme), Identity(null, DemoCustomer.Id));
        Denied(Identity(Scheme), Identity("Other", DemoCustomer.Id));
        Denied(Identity("Other", DemoCustomer.Id), Identity(Scheme, "other"));
        Denied(Identity(null, DemoCustomer.Id));
        Denied(Identity("Other", DemoCustomer.Id));
        Denied(Identity(Scheme, DemoCustomer.Id, "other"));
        Denied(Identity(Scheme, DemoCustomer.Id), Identity(Scheme, "other"));
        Denied();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Additional_identity_does_not_change_the_trusted_owner(bool extraFirst)
    {
        var owner = Identity(Scheme, DemoCustomer.Id);
        var extra = Identity("Other", "other");
        var user = new ClaimsPrincipal(extraFirst
            ? new[] { extra, owner }
            : new[] { owner, extra });
        var customer = new DemoCustomer(withoutSubscription: false);
        Assert.NotNull(customer.Load(user).Subscription);
        Assert.NotNull(customer.InvoiceText(user));
        var changed = customer.Apply(user, BillingPurpose.ManagePayment, false);
        Assert.Equal("Visa •••• 1881", changed.PaymentMethod);
        Assert.Throws<PanelException>(() => customer.Apply(user, BillingPurpose.Subscribe, false));
        Assert.Same(changed, customer.Load(user));
    }
}
