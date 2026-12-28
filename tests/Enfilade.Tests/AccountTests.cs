using System.Security.Claims;
using Enfilade.Account;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Enfilade.Tests;

public class AccountTests : PanelContext
{
    [Fact]
    public void Registration_adds_styles_and_a_scoped_service_without_registering_pages()
    {
        new EnfiladeBuilder(Services).AddAccount<TestAccountService>();

        var options = Services.GetRequiredService<IOptions<EnfiladeOptions>>().Value;
        Assert.Contains("_content/Enfilade.Account/account.css", options.Stylesheets);
        Assert.Empty(options.Assemblies);
        Assert.Empty(options.Navigation);

        using var first = Services.CreateScope();
        using var second = Services.CreateScope();
        var service = first.ServiceProvider.GetRequiredService<IAccountService>();
        Assert.IsType<TestAccountService>(service);
        Assert.Same(service, first.ServiceProvider.GetRequiredService<IAccountService>());
        Assert.NotSame(service, second.ServiceProvider.GetRequiredService<IAccountService>());
    }

    [Fact]
    public void Registration_respects_the_hosts_service()
    {
        var existing = new TestAccountService();
        Services.AddSingleton<IAccountService>(existing);

        new EnfiladeBuilder(Services).AddAccount<TestAccountService>();

        Assert.Same(existing, Assert.Single(Services.GetServices<IAccountService>()));
    }

    [Fact]
    public void Payment_panel_accepts_a_host_action_without_an_account_service()
    {
        new EnfiladeBuilder(Services).AddAccount();
        var panel = Render<AccountPaymentPanel>(parameters => parameters
            .Add(component => component.PaymentMethod, "Visa •••• 4242")
            .Add(component => component.Actions, "<button>Update card</button>"));

        Assert.Contains("Visa •••• 4242", panel.Markup);
        Assert.Equal("Update card", panel.Find("button").TextContent);
        Assert.Null(Services.GetService<IAccountService>());
    }

    [Fact]
    public void Invoices_sort_newest_first_and_only_render_safe_links()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        var today = DateTimeOffset.UtcNow;
        var invoices = new AccountInvoice[]
        {
            new("INV-1", today.AddDays(-1), new(12.00m, "USD"), InvoiceStatus.Paid, new("javascript:void(0)")),
            new("INV-2", today, new(40.00m, "USD"), InvoiceStatus.Paid, new("invoices/2", UriKind.Relative)),
        };

        var panel = Render<AccountInvoicesPanel>(parameters => parameters.Add(component => component.Invoices, invoices));

        Assert.Collection(panel.FindAll("li"),
            item => Assert.Equal(navigation.BaseUri + "invoices/2", item.QuerySelector("a")?.GetAttribute("href")),
            item => Assert.Empty(item.QuerySelectorAll("a")));
    }

    [Fact]
    public void Invoice_history_keeps_the_newest_invoices_visible_and_groups_earlier_ones()
    {
        var today = DateTimeOffset.UtcNow;
        var invoices = new AccountInvoice[]
        {
            new("INV-1", today.AddDays(-2), new(12.00m, "USD"), InvoiceStatus.Paid),
            new("INV-3", today, new(12.00m, "USD"), InvoiceStatus.Paid),
            new("INV-2", today.AddDays(-1), new(12.00m, "USD"), InvoiceStatus.Paid),
        };
        var panel = Render<AccountInvoicesPanel>(parameters => parameters
            .Add(component => component.Invoices, invoices)
            .Add(component => component.RecentLimit, 1));

        Assert.Equal("INV-3", panel.Find("ul").QuerySelector("strong")?.TextContent);
        var history = panel.Find("details");
        Assert.False(history.HasAttribute("open"));
        Assert.Equal(new[] { "INV-2", "INV-1" }, history.QuerySelectorAll("strong").Select(number => number.TextContent));
    }

    [Fact]
    public void Profile_rejects_an_insecure_external_destination()
    {
        var panel = Render<AccountProfilePanel>(parameters => parameters
            .Add(component => component.Profile, new("Anna", ManageUrl: new("http://profile.example"))));

        Assert.Contains("Anna", panel.Markup);
        Assert.Empty(panel.FindAll("a"));
    }

    [Fact]
    public void Profile_prefers_a_host_action_to_the_default_editor_link()
    {
        var panel = Render<AccountProfilePanel>(parameters => parameters
            .Add(component => component.Profile, new("Anna", ManageUrl: new("profile/edit", UriKind.Relative)))
            .Add(component => component.Actions, "<button>Copy email</button>"));

        Assert.Equal("Copy email", panel.Find("button").TextContent);
        Assert.Empty(panel.FindAll("a"));
    }

    [Fact]
    public void Invoice_history_action_is_available_with_an_empty_recent_list()
    {
        var panel = Render<AccountInvoicesPanel>(parameters => parameters
            .Add(component => component.Invoices, Array.Empty<AccountInvoice>())
            .Add(component => component.Actions, "<a href=\"invoices\">All invoices</a>"));

        Assert.Equal("All invoices", panel.Find("a").TextContent);
        Assert.False(string.IsNullOrWhiteSpace(panel.Find("p.ef-account-muted").TextContent));
    }

    private sealed class TestAccountService : IAccountService
    {
        public Task<AccountSnapshot> LoadAsync(ClaimsPrincipal user, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Uri> OpenBillingAsync(ClaimsPrincipal user, BillingPurpose purpose, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
