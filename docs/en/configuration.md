# Configuration

[English](configuration.md) · [Русский](../ru/configuration.md) · [Documentation](README.md)

Options bind from the `Enfilade` configuration section. Code passed to `AddEnfilade` takes precedence. Invalid options fail at startup.

```json
{
  "Enfilade": {
    "Brand": "Orders",
    "LoginPath": "login",
    "Languages": ["en", "ru"]
  }
}
```

```csharp
builder.Services.AddEnfilade(shell => shell.Appearance = Appearance.System);
```

## Options

| Option                  | Default      | Description                                     |
| ----------------------- | ------------ | ----------------------------------------------- |
| `Brand`               | `Enfilade` | Name in the navigation and document titles.     |
| `ShowVersion`         | `true`     | Shows the version under the brand.              |
| `Version`             | —          | Version to display. Defaults to the Enfilade version. |
| `CheckForUpdates`     | `true`     | Lets users check for updates by clicking the version. |
| `Favicon`             | —           | Static asset path of the icon.                  |
| `Language`            | `en`       | Default language. Must be one of `Languages`. |
| `Languages`           | —           | Languages offered in the switch.                |
| `LoginPath`           | —           | Sign-in page. Makes the panel private.          |
| `SignOutPath`         | —           | Sign-out endpoint.                              |
| `Appearance`          | `Dark`     | `Dark`, `Light`, or `System` to follow the device.                                  |
| `Accent`              | —           | Brand color in place of Klein, as `#RRGGBB`.                                        |
| `TimeZone`            | —           | Time zone id for every viewer, such as `UTC` or `Europe/Berlin`. Without it, each viewer sees their own zone. |
| `AutoRefreshInterval` | `00:00:30` | Period of `AutoRefresh`.                      |

## Validation

The options are checked when the application starts, so a typo does not wait for a user to find it:

- `Language` is one of `Languages` (when `Languages` is set).
- `TimeZone` is a time zone the host knows.
- `Accent` is a `#RRGGBB` color.
- `AutoRefreshInterval` is greater than zero.

## Environments

Because options bind from configuration, per-environment overrides work as usual, for example a different `Brand` in `appsettings.Staging.json` so a staging panel is never mistaken for production.

## Component versions

```csharp
builder.Services.AddEnfilade()
    .AddComponentVersion("Orders", "1.2.0")
    .AddComponentVersion("Payments", "2.1.0");
```

Click the version under the brand to see the panel version followed by extensions in registration order. Each extension can call `AddComponentVersion` on the shared `EnfiladeBuilder`.

The list remains available with `CheckForUpdates = false`. Update checks apply only to the panel. Set `ShowVersion = false` to hide the version label and its dialog.

## Version checks

Clicking the default version checks GitHub for a stable Enfilade release. If you set
`Version`, register an update source to check for updates to your app.

```csharp
builder.Services.AddScoped<IVersionUpdates, MyVersionUpdates>();
```

Return `null` from `CheckAsync` only after a successful check finds no newer release.
Return a `VersionUpdate` with a version and an HTTPS release notes URL when one is available.
If the check fails, throw an exception so the dialog can report the failure.
`GitHubVersionUpdates` treats HTTP 404 as a failed check because GitHub can return
it for an inaccessible repository or a repository without a stable release.

Use `GitHubVersionUpdates` with an `HttpClient` and an `owner/repo` name to check
GitHub releases. An optional `InstallAsync` callback runs only when a user clicks
**Start update**. The host should verify permission inside that callback.
