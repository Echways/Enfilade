# Host registration and page access

[English](host-access.md) · [Русский](../ru/host-access.md)

## Routing assemblies

Finish registering pages, sections and routing assemblies before calling `MapEnfilade()`. Both `AddSection` and `AddPages` contribute assemblies. The order of these registrations does not affect the resulting set.

The assembly projection follows the current collection on each read. HTTP endpoints capture the registered assemblies during mapping. Changing options after mapping does not rebuild those endpoints. Runtime mutation of routing configuration is unsupported.

## Page authorization

Use page authorization attributes and policies evaluated against the current principal. HTTP and interactive navigation must use equivalent principals. A configured login path adds the default policy to protected pages. Explicit anonymous access takes precedence.

For equivalent decisions, keep the effective HTTP authorization metadata consistent with the page attributes and the panel policy. Policies requiring an HTTP resource, endpoint-only requirements or explicit authentication schemes are outside the shared contract. Interactive authorization cannot authenticate a circuit again with a selected HTTP scheme.

Authorize sensitive server operations independently. Menu visibility and page routing do not authorize a data operation.

## Shared localization

By default, Enfilade configures request localization and installs its middleware. This uses the standard culture cookie.

If the host owns localization, set `ConfigureRequestLocalization` to `false`. Configure the host's providers and middleware yourself. Ensure that panel requests support the configured panel cultures and the standard culture cookie. The language switch remains available.

## Editing during access checks

An asynchronous check removes the protected view until access is granted. To recover an edit, receive a nullable `[CascadingParameter] public PageDraft? Draft { get; set; }` and keep the page's editable model in `Draft.Model`. Reuse it on initialization and clear it after saving or discarding. The model stays in memory for the same URI and principal instance. Navigation, denial or a different principal starts a new draft. The host must replace the principal when switching users. A failed check displays a retry button.
