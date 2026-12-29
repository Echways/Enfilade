# Authentication

[English](authentication.md) · [Русский](../ru/authentication.md) · [Documentation](README.md)

Enfilade uses the host's authentication and does not provide its own. Cookies, OpenID Connect, Identity: whatever the host already runs.

- With `LoginPath`, Enfilade adds the host's default authorization policy to the panel's page routes. Page-level roles and named policies also apply. Mark public pages, including the sign-in page, with `[AllowAnonymous]`.
- Without `LoginPath`, page attributes determine access. A page without authorization metadata uses the host's fallback policy, if configured.
- The menu and interactive router evaluate these policies against the circuit principal. Sections the user cannot open are hidden, along with captions for groups with no visible sections.
- On a direct HTTP request, the host's authentication scheme handles challenges and forbidden responses. Configure its sign-in URL separately. During interactive navigation, a denied guest goes to `LoginPath` when configured. Other denied users see “No access”.
- Static assets and the language endpoint are mapped separately from the panel's pages and follow the host's middleware and endpoint policies.
- `SignOutPath` adds a sign-out item under the user name.

Use principal-based policies for pages that need the same visibility and access during interactive navigation. For routes that require a specific authentication scheme or an HTTP request resource, use static server-side rendering with `[ExcludeFromInteractiveRouting]` and a layout that supports static rendering. Let the host enforce the HTTP policy. Additional authorization metadata attached to endpoints by the host applies during HTTP requests.

## Example

```csharp
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options => options.LoginPath = "/login");
builder.Services.AddAuthorization();

builder.Services.AddEnfilade(shell =>
    {
        shell.LoginPath = "login";
        shell.SignOutPath = "logout";
    })
    .AddSection<Orders>("Orders")
    .AddSection<Users>("Users");

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapEnfilade();
```

```razor
@page "/users"
@attribute [Authorize(Roles = "Admin")]
```

The `Users` section is now visible to administrators only. Other users are denied access by the panel router or the HTTP middleware, depending on how they open the link.

The sign-in page is an ordinary page of the host. Use `@layout EntranceLayout` for the full-screen look without navigation, and `[AllowAnonymous]` so the redirect does not loop:

```razor
@page "/login"
@layout EntranceLayout
@attribute [AllowAnonymous]
```

`MapEnfilade` adds antiforgery and request localization to the pipeline, so call it after authentication middleware.
