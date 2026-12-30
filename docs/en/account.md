# Customer account

[English](account.md) · [Русский](../ru/account.md) · [Documentation](README.md)

`Enfilade.Account` is a Razor component library for building customer pages inside Enfilade. The host chooses the routes, page layout, authorization policies and payment integration. The components use the shell's theme, viewer time zone, and English or Russian labels.

![Customer account overview in the Fieldwork demo](../screenshots/account-overview.png)

## Install and register

```sh
dotnet add package Enfilade.Account
```

The package depends on `Enfilade` and targets .NET 10. If the host references `Enfilade` directly, use the same release of both packages.

```csharp
using Enfilade;
using Enfilade.Account;

// Configure the host's authentication scheme and authorization.
builder.Services.AddEnfilade(shell => shell.LoginPath = "login")
    .AddAccount<CustomerAccountService>()
    .AddSection<CustomerPage>("Account");

// After UseAuthentication() and UseAuthorization():
app.MapEnfilade();
```

`AddAccount<CustomerAccountService>()` loads the stylesheet and registers a scoped `IAccountService` if the host hasn't already registered one. Use `AddAccount()` for just the stylesheet when supplying the data directly. Register each routed page through Enfilade and apply `[Authorize]` or a policy to customer pages. The `/account` route in the demo comes from the demo's `AccountPage`. See [Authentication](authentication.md).

## Compose a page

Import `Enfilade.Account` in Razor and render the pieces you need. This excerpt uses a snapshot that the host has already loaded for the authenticated customer.

```razor
@using Enfilade.Account

<AccountOverview Snapshot="snapshot" />

<AccountSubscriptionPanel Subscription="snapshot.Subscription" />

<AccountPaymentPanel PaymentMethod="@snapshot.PaymentMethod">
    <Actions>
        @if (snapshot.CanManagePayment)
        {
            <Button OnClick="OpenPaymentPortalAsync" Refresh="false">Manage payment method</Button>
        }
    </Actions>
</AccountPaymentPanel>

<AccountInvoicesPanel Invoices="snapshot.Invoices" />
<AccountProfilePanel Profile="snapshot.Profile" />
```

| Component | Contents and customization |
| --- | --- |
| `AccountOverview` | Subscription, next payment and profile summary. The optional `SubscriptionLink`, `PaymentLink` and `ProfileLink` fragments can point to your own pages or tabs. |
| `AccountSubscriptionPanel` | Plan name, status, period and next payment, with guidance for overdue payment or disabled auto-renewal. Pass `Actions` for operations such as choosing a plan or managing renewal. |
| `AccountPaymentPanel` | A masked payment method or an empty state. Pass `Actions` to open your payment settings. |
| `AccountInvoicesPanel` | Recent invoices, newest first, with localized statuses and optional document links. Use `Actions` to link to a full invoice history. |
| `AccountProfilePanel` | Name, email and an optional link to the host's profile editor. Pass `Actions` to replace the `ManageUrl` link with your own controls. |

Set `RecentLimit="3"` to show the three newest invoices and group any remaining supplied invoices under **Earlier invoices**.

![Billing and invoices in the Fieldwork demo on a phone](../screenshots/account-billing-mobile.png)

## Connect customer data and payments

- `LoadAsync` returns the profile, current subscription, masked payment label and recent invoices. Supply amounts in major currency units as `AccountMoney`, such as `new(24.00m, "USD")`. The decimal scale controls the displayed precision. Limit the invoices to a recent batch at the source.
- Resolve the customer from the authenticated principal's stable identifier. Check ownership and permissions on every read and action, including requests to invoice and profile endpoints. Use trusted HTTPS destinations or links relative to the application's base path, such as `invoices/42`. Invoice links should enforce access or expire.
- Use `CanSubscribe`, `CanManageSubscription` and `CanManagePayment` to decide which actions to render. In `OpenBillingAsync`, authorize the operation and create a fresh checkout or portal session. In the action handler, validate the destination against the host's trusted billing origins before navigating. Configure the provider to return to your account page and reload the snapshot on return.
- If the service uses EF Core, create a context per operation through a factory. A scoped service in an interactive server circuit lives across interactions.

Use `BillingDestination.TryResolve` in the action handler. Pass the application's base URI (including its trailing slash), and list the exact HTTPS origins of your provider, including a port if it uses a non-default one. Navigate to the returned URI only on success.

Relative references are app-base-relative. They may include a query or fragment if the reference is well formed and resolves within the application. Root-relative paths, dot segments, encoded separators and repeatedly encoded path segments are rejected. The base must be an absolute HTTP or HTTPS URI with a trailing slash and without credentials, query or fragment. Trusted absolute destinations must use HTTPS and match the configured host and effective port. An omitted HTTPS port is equivalent to 443. Each configured trusted origin must have a root path and no credentials, query or fragment.

Pass a non-null collection of trusted origins even for relative destinations. Use an empty collection to permit only relative links. The scheme and IDN host are compared case-insensitively. Absolute destinations must omit credentials.

```csharp
var destination = await account.OpenBillingAsync(user, purpose, token);
if (!BillingDestination.TryResolve(destination, new Uri(navigation.BaseUri),
        [new Uri("https://billing.example/")], out var validated))
    throw new PanelException("The billing destination is unavailable.");

navigation.NavigateTo(validated.AbsoluteUri, forceLoad: true);
```

Keep ownership and operation checks in `IAccountService` and at any invoice or billing endpoint. The [demo service contract tests](../../tests/Enfilade.Tests/AccountServiceContractTests.cs) exercise a valid owner, another authenticated account and an anonymous caller.

## Run the demo

All browser sessions share one sample customer until the process restarts. A change made in one session is visible on the next read in another. The demo accepts one authenticated Cookies identity with a single customer identifier. Other identities cannot supply that identifier.

The demo uses stable local links to simulate billing operations with in-memory state. Production implementations of `IAccountService.OpenBillingAsync` must authorize the operation and create a fresh checkout or portal session with their payment provider. The demo reads the invoice document from its current invoice history.

```sh
ASPNETCORE_ENVIRONMENT=Development dotnet run --project samples/Enfilade.Account.Demo -- --urls http://127.0.0.1:5186
```

Open `http://127.0.0.1:5186/account` and sign in with the sample customer. Try disabling and resuming auto-renewal, changing the demo payment method, or copying the email address from the profile. Add `--Demo:WithoutSubscription=true` to the application arguments to try the initial checkout flow. The [demo source](../../samples/Enfilade.Account.Demo) shows how the host composes the tabs and handles these actions.
