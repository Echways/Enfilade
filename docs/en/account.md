# Customer account

[English](account.md) · [Русский](../ru/account.md) · [Documentation](README.md)

`Enfilade.Account` adds a customer-facing section at `/account`. It includes an overview, subscription, payment method and invoices, and profile. Each tab has a direct link, for example `/account?tab=billing`.

## Connect it to a host

```sh
dotnet add package Enfilade.Account
```

```csharp
using Enfilade;
using Enfilade.Account;

// Configure the host's authentication scheme and authorization.
builder.Services.AddEnfilade(shell =>
{
    shell.LoginPath = "login";
    shell.SignOutPath = "logout";
})
.AddAccount<CustomerAccountService>();
```

Implement `IAccountService` as `CustomerAccountService`. The extension registers it as a scoped service, discovers the page and adds the navigation item. Call `MapEnfilade()` after the host's authentication and authorization middleware. The account page requires an authenticated user. Apply roles or policies to any administrative pages in a shared host. See [Authentication](authentication.md).

## Connect customer data and payments

- `LoadAsync` returns the profile, current subscription, masked payment label and recent invoices. Supply amounts in major currency units as `AccountMoney`, such as `new(24.00m, "USD")`. The decimal scale controls the displayed precision. Limit the invoices to a recent batch at the source. The UI displays the newest first.
- Set `CanSubscribe`, `CanManageSubscription` and `CanManagePayment` for the actions available to that user. `OpenBillingAsync` receives the chosen `BillingPurpose`. Create a fresh checkout session for `Subscribe`, or a customer portal session for `ManageSubscription` and `ManagePayment`. Configure the provider's return URLs to point to the corresponding account tabs.
- Use the supplied authenticated principal to resolve the customer through your identity store. Check ownership and permissions on every read and action, including the invoice and profile endpoints. Use trusted HTTPS destinations or links relative to the application's base path, such as `invoices/42`. Hand out only invoice URLs that enforce access or expire.
- Payment details entry, profile editing and subscriptions run in your application or provider. Update subscription and invoice state using the provider's verified server-side events. Returning from checkout loads a fresh snapshot.
- In an interactive server circuit, a scoped service lives across interactions. If your data access uses EF Core, create a context per operation through a factory.

## Run the demo

From the repository root:

```sh
ASPNETCORE_ENVIRONMENT=Development dotnet run --project samples/Enfilade.Account.Demo -- --urls http://127.0.0.1:5186
```

Open `http://127.0.0.1:5186/account` and sign in with the sample customer. The demo simulates subscription renewal and payment-method changes in memory. Add `--Demo:WithoutSubscription=true` to the application arguments to try the initial checkout flow.
