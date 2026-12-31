# Dialogs and forms

[English](forms.md) · [Русский](../ru/forms.md) · [Documentation](README.md)

## Dialogs

```csharp
if (await Dialogs.ConfirmAsync("Delete the order?", "The customer is notified.", "Delete", danger: true))
    await Store.DeleteAsync(order);

var sheet = await Dialogs.ShowSheetAsync<OrderForm>("New order");
var result = await sheet.Result;
```

`ShowSheetAsync` opens a side sheet on desktop and a bottom sheet on phones. With the default `form: true`, a click outside the sheet does not close it. Pass `form: false` for read-only details. A sheet component wraps its markup in `Sheet`, which has `ChildContent` and `Actions`.

The sheet moves in from the right edge on desktop and from the bottom edge on phones as the page behind it dims in place. With reduced motion enabled, the sheet and dimmed backdrop appear immediately. Only the body scrolls when the content is long, so the title, close button, and any footer actions stay in view.

For a plain confirmation before an action, `Button` with `Confirm` is shorter; see [Actions](actions.md).

## Forms

```razor
<Sheet>
    <Form Model="_order" OnSubmit="SaveAsync" Submit="Create" Done="Order created">
        <Field For="() => _order.Customer" />
        <Field For="() => _order.Total" />
        <Field For="() => _order.Status" />
    </Form>
</Sheet>

@code {
    private readonly OrderDraft _order = new();

    private Task SaveAsync() => Store.CreateAsync(_order);
}
```

```csharp
var order = await Dialogs.ShowFormAsync<OrderSheet, OrderDraft>("New order");
```

![New order form with a rounded Create button in a side sheet](../screenshots/sheet.png)

The [Catalogs](components.md#catalogs) example shows how to open a form and refresh the groups after saving.

`Form` validates with data annotations and accepts one submission at a time, including on Enter and while refreshing. A successful save establishes the submitted snapshot as the baseline. A successful save of the current form reports `Done` and refreshes the page when enabled. The sheet closes with the submitted model if the form has stayed current and has no later edits. Replacing the model invalidates the previous operation's result. Dismissing a sheet returns `null`.

Set `OnSubmit` or `TrySaveAsync` to enable Save. Without a handler, pressing Enter also leaves edits unsaved.

Use `TrySaveAsync` for an explicit result. It receives the submitted model and takes precedence over `OnSubmit`. Return `true` after saving or `false` to leave the form open without reporting success. Copy the values needed for persistence before the first await. A component's legacy `EventCallback` can swallow asynchronous cancellation, which the form cannot recover.

The model is an ordinary class with data annotations:

```csharp
public sealed class OrderDraft
{
    [Required, Display(Name = "Customer", Description = "As on the invoice")]
    public string Customer { get; set; } = "";

    [Range(1, 100_000)]
    public decimal Total { get; set; }

    public OrderStatus Status { get; set; }
}
```

## Errors and unsaved changes

- Throw `FieldException(field, message)` or `FieldException(errors)` for field errors. Use dotted property paths such as `Address.City`. Empty or unresolved paths appear above the submit button. Each attempt clears the previous server errors before running client validation again.
- A `PanelException` or a [registered](errors.md) exception shows its message above the button; any other exception shows a general message and is logged.
- A changed form asks before the sheet closes or the page is left. The default JSON snapshot includes public fields and serializable properties, ignores cycles and excludes `[JsonIgnore]` values. Collection edits count. Restoring the saved values clears the dirty state. A new model instance starts a new baseline.
- `IsDirty` on a `@ref` tells whether the form has changes, for example before switching views inside a page, which is not navigation.
- Any MudBlazor input with `For=` works inside `Form`, and `Form` works on a page too, for example in settings.

For ignored editable properties, changing computed values or unsupported JSON types, supply a deterministic `SnapshotKey` covering the persisted values. Keep its meaning stable for the lifetime of the model. A failed snapshot is logged and keeps the form dirty, even after a successful write.

By default the form also checks for external mutations on parameter updates. Supply `ChangeVersion` to skip this work when the version is unchanged. Increment it for external edits, including collection mutations. Field notifications and save boundaries still trigger comparison.

## Form parameters

| Parameter        | Description                                                     |
| ---------------- | --------------------------------------------------------------- |
| `Model`        | The edited object.                                              |
| `OnSubmit`     | Called with a valid model.                                      |
| `TrySaveAsync` | Optional `Func<object, Task<bool>>` returning the save result. |
| `SnapshotKey`  | Optional `Func<object, string>` producing a stable snapshot. |
| `ChangeVersion` | Optional `long?` version of external edits. |
| `Submit`       | Text of the submit button. Default "Save".                      |
| `Done`         | Message after success. Default "Saved".                         |
| `Refresh`      | Reloads the page's blocks after success. Default `true`.      |
| `Actions`      | More buttons before the submit button.                          |

## Fields

`Field` picks the input from the property type and takes its label from `[Display(Name)]` (resources included), its hint from `[Display(Description)]` and its required mark from `[Required]`.

| Type                                    | Input                                                    |
| --------------------------------------- | -------------------------------------------------------- |
| `string`                              | Text; `Lines` for several lines, `Secret` for a password. |
| Numbers                                 | Numeric field.                                           |
| `bool`, `bool?`                     | Switch, three-state checkbox.                            |
| Enums, or any type with `Options`     | Select with the `[Display(Name)]` of each member.       |
| `DateOnly`                            | Date.                                                    |
| `DateTime`, `DateTimeOffset`        | Date and time in the viewer's time zone, saved in UTC.  |

| Parameter        | Description                                                     |
| ---------------- | --------------------------------------------------------------- |
| `For`          | `() => _order.Customer`.                                      |
| `Label`, `Hint` | Override the attributes.                                     |
| `Options`      | `Option(Value, Title)` choices, for example for a `string`. |
| `Lines`, `Secret`, `Disabled` | Text input settings.                            |

Another type fails with a message that points to MudBlazor inputs.
