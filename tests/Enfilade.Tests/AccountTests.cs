using System.Security.Claims;
using Enfilade.Account;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Enfilade.Tests;

public class AccountTests : PanelContext
{
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void Anonymous_visitors_do_not_load_customer_data()
    {
        AddAuthorization();
        var service = RegisterService();

        var page = Render<AccountPage>();

        Assert.Null(service.LoadedFor);
        Assert.Empty(page.FindAll(".ef-account"));
    }

    [Fact]
    public void Billing_uses_the_signed_in_customer_and_opens_a_fresh_portal()
    {
        AddAuthorization().SetAuthorized("Anna");
        var service = RegisterService();
        Navigation.NavigateTo("account?tab=billing");

        var page = Render<AccountPage>();
        page.WaitForElement(".ef-account-payment");
        page.Find("button.btn-k").Click();

        Assert.Equal("Anna", service.LoadedFor);
        Assert.Equal(("Anna", BillingPurpose.ManagePayment), service.OpenedFor);
        Assert.Equal("https://billing.example/session", Navigation.Uri);
    }

    [Fact]
    public void Unsafe_invoice_and_billing_destinations_are_rejected()
    {
        AddAuthorization().SetAuthorized("Anna");
        var service = RegisterService();
        service.BillingUrl = new("http://billing.example/portal");
        Navigation.NavigateTo("account?tab=billing");

        var page = Render<AccountPage>();
        var invoice = page.WaitForElement(".ef-account-invoice");
        Assert.Empty(invoice.QuerySelectorAll("a"));

        page.Find("button.btn-k").Click();

        Assert.EndsWith("/account?tab=billing", Navigation.Uri);
        Assert.NotEmpty(Snackbar.ShownSnackbars);
    }

    private TestAccountService RegisterService()
    {
        var service = new TestAccountService();
        Services.AddSingleton<IAccountService>(service);
        return service;
    }

    private sealed class TestAccountService : IAccountService
    {
        public string? LoadedFor { get; private set; }

        public (string? User, BillingPurpose Purpose)? OpenedFor { get; private set; }

        public Uri BillingUrl { get; set; } = new("https://billing.example/session");

        public Task<AccountSnapshot> LoadAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
        {
            LoadedFor = user.Identity?.Name;
            return Task.FromResult(new AccountSnapshot(new("Anna"))
            {
                CanManagePayment = true,
                Invoices = [new("INV-1", DateTimeOffset.UtcNow, new(12.00m, "USD"), InvoiceStatus.Paid, new("javascript:void(0)"))],
            });
        }

        public Task<Uri> OpenBillingAsync(ClaimsPrincipal user, BillingPurpose purpose, CancellationToken cancellationToken)
        {
            OpenedFor = (user.Identity?.Name, purpose);
            return Task.FromResult(BillingUrl);
        }
    }
}
