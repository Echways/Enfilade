# Enfilade.Account

A customer account area for an Enfilade Blazor Server host. It adds an account section at `/account` with an overview, subscription, billing, invoices and profile. It uses the host's Enfilade theme, time zone and language (English and Russian).

```sh
dotnet add package Enfilade.Account
```

Configure authentication and authorization on the host as usual, then add the account section alongside your other pages:

```csharp
using Enfilade;
using Enfilade.Account;

builder.Services.AddEnfilade(shell =>
{
    shell.LoginPath = "login";
    shell.SignOutPath = "logout";
})
.AddAccount<CustomerAccountService>();

// After building the app and adding authentication/authorization middleware:
app.MapEnfilade();
```

`CustomerAccountService` implements `IAccountService`. Use the authenticated principal's stable identifier to resolve the account and authorize every read and billing action. Provide a masked payment label and recent invoices in `LoadAsync`. In `OpenBillingAsync`, create a fresh checkout or billing portal session for the requested purpose. The host owns authentication, subscription state, payment processing, invoicing and profile changes.

See the [integration guide](https://github.com/Echways/Enfilade/blob/main/docs/en/account.md) for the service contract and example.
