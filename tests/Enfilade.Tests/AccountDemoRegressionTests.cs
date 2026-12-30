using System.Security.Claims;
using Enfilade.Account;
using Enfilade.Account.Demo;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Enfilade.Tests;

public class AccountDemoRegressionTests
{
    private static ClaimsPrincipal Owner() => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, DemoCustomer.Id)], CookieAuthenticationDefaults.AuthenticationScheme));

    [Fact]
    public async Task Stale_activation_is_rejected_and_empty_history_stays_empty()
    {
        var customer = new DemoCustomer(withoutSubscription: true);
        var service = new DemoAccountService(customer);
        var user = Owner();
        var token = CancellationToken.None;
        var before = await service.LoadAsync(user, token);
        Assert.True(before.CanSubscribe);
        Assert.Empty(before.Invoices);
        Assert.Null(customer.InvoiceText(user));

        var first = await service.OpenBillingAsync(user, BillingPurpose.Subscribe, token);
        var second = await service.OpenBillingAsync(user, BillingPurpose.Subscribe, token);
        Assert.False(first.IsAbsoluteUri);
        Assert.Equal("demo/billing/Subscribe", first.OriginalString);
        Assert.Equal(first.OriginalString, second.OriginalString);

        var active = customer.Apply(user, BillingPurpose.Subscribe, false);
        Assert.NotNull(active.Subscription);
        Assert.False(active.CanSubscribe);
        Assert.Throws<PanelException>(() => customer.Apply(user, BillingPurpose.Subscribe, false));
        await Assert.ThrowsAsync<PanelException>(() => service.OpenBillingAsync(user, BillingPurpose.Subscribe, token));
        Assert.Same(active, await service.LoadAsync(user, token));
        Assert.Empty(active.Invoices);
        Assert.Null(customer.InvoiceText(user));
    }

    [Fact]
    public void Only_the_document_in_the_current_history_is_available()
    {
        var customer = new DemoCustomer(withoutSubscription: false);
        var user = Owner();
        var account = customer.Load(user);
        var document = Assert.Single(account.Invoices, invoice => invoice.DocumentUrl is not null);
        Assert.Equal("demo/invoice", document.DocumentUrl!.OriginalString);
        Assert.Equal("FW-2026-0124\nFieldwork Studio · 24.00 USD\nPaid\nDemonstration invoice", customer.InvoiceText(user));
        customer.Apply(user, BillingPurpose.ManagePayment, false);
        Assert.Equal(document.Number, customer.InvoiceText(user)!.Split('\n')[0]);
    }

    [Theory]
    [InlineData("another-customer", "Cookies")]
    [InlineData("fieldwork-demo", null)]
    public void Unauthorized_principal_cannot_read_change_or_download(string id, string? authentication)
    {
        var customer = new DemoCustomer(withoutSubscription: false);
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, id)], authentication));
        Assert.Throws<UnauthorizedAccessException>(() => customer.Load(user));
        Assert.Throws<UnauthorizedAccessException>(() => customer.Apply(user, BillingPurpose.ManagePayment, false));
        Assert.Throws<UnauthorizedAccessException>(() => customer.InvoiceText(user));
    }
}
