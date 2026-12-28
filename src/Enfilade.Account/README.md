# Enfilade.Account

Razor components and data contracts for building a customer account in an Enfilade Blazor Server app. Compose an overview, subscription, payment method, invoices and profile in your own pages. The components use the Enfilade theme, viewer time zone, and English or Russian labels.

```sh
dotnet add package Enfilade.Account
```

The package brings in Enfilade as a dependency. Register the account components alongside the rest of your shell.

```csharp
using Enfilade;
using Enfilade.Account;

// Configure authentication and authorization on the host.
builder.Services.AddEnfilade()
    .AddAccount<CustomerAccountService>()
    .AddSection<CustomerPage>("Account");
```

`CustomerPage` is a Razor page in your app. Give it a route and an authorization policy. `CustomerAccountService` implements `IAccountService` and supplies the signed-in customer's data and billing destinations. Use `AddAccount()` to register the stylesheet when your app supplies data to the components directly.

See the [integration guide and screenshots](https://github.com/Echways/Enfilade/blob/main/docs/en/account.md) for the component parameters and the runnable example.
