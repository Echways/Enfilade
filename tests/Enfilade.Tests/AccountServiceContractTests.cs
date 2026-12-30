using System.Security.Claims;
using Enfilade.Account;
using Enfilade.Account.Demo;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Enfilade.Tests;

public class AccountServiceContractTests
{
    private readonly IAccountService _account = new DemoAccountService(new DemoCustomer(withoutSubscription: false));

    [Theory]
    [InlineData("another-account", CookieAuthenticationDefaults.AuthenticationScheme)]
    [InlineData(DemoCustomer.Id, "test")]
    [InlineData(DemoCustomer.Id, null)]
    public async Task Foreign_or_unauthenticated_account_cannot_read_or_open_billing(string customerId, string? scheme)
    {
        var user = Principal(customerId, scheme);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _account.LoadAsync(user, Xunit.TestContext.Current.CancellationToken));
        foreach (var purpose in Enum.GetValues<BillingPurpose>())
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _account.OpenBillingAsync(user, purpose, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Owner_can_read_and_manage_payment_but_cannot_buy_another_subscription()
    {
        var owner = Principal(DemoCustomer.Id, CookieAuthenticationDefaults.AuthenticationScheme);
        var token = Xunit.TestContext.Current.CancellationToken;

        var account = await _account.LoadAsync(owner, token);
        Assert.NotEmpty(account.Invoices);
        Assert.Equal("demo/billing/ManagePayment", (await _account.OpenBillingAsync(owner, BillingPurpose.ManagePayment, token)).OriginalString);
        await Assert.ThrowsAsync<PanelException>(() => _account.OpenBillingAsync(owner, BillingPurpose.Subscribe, token));
    }

    private static ClaimsPrincipal Principal(string id, string? scheme) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], scheme));
}
