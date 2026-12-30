# Components

[English](components.md) · [Русский](../ru/components.md) · [Documentation](README.md)

![Tabs with a timeline on an order page](../screenshots/order.png)

| Component                    | Description                                                                                                           |
| ---------------------------- | --------------------------------------------------------------------------------------------------------------------- |
| `Facts`, `Fact`           | A record's labelled values: `<Fact Label="Total" Value="order.Total" />`, formatted by `ViewerTime.Of`, or own content. |
| `Tag`                      | A status label with `Tone`: `Neutral`, `Good`, `Warn` or `Bad`.                                        |
| `Notice`                   | An inline message with `Tone`, `Title`, content and `Actions`. Warnings and errors are announced as alerts.            |
| `Banner`                   | A `Notice` for the top of a page, square and tinted. `Dismissible` adds a close button; `OnDismiss` tells the host, which decides whether to remember it. |
| `Menu`, `MenuItem`         | A "⋯" menu for row actions, e.g. in a `Slot`. A `MenuItem` runs `OnClick` through `Act` and takes `Confirm`, `Done`, `Refresh`, `Danger` and `Disabled` like `Button`. For links use `MudMenuItem`. |
| `Steps`                    | A vertical progress of a process from `Step(Title, State, Detail)`; `State` is `Pending`, `Current`, `Done` or `Failed`. |
| `Wizard`, `WizardStep`     | A multi-step flow: `Steps` and the open `WizardStep` (`Title`, `Detail`, `OnLeave`) with Back, Next and Finish. `@bind-Current`, `OnFinish`, `Done`, `Confirm`. See below. |
| `Tabs`, `Tab`              | Tabs whose choice lives in the address (`tab=`, or `Name`). A `Tab` has `Title` and optional `Name`; only the open tab renders. |
| `Catalog`                  | An [expandable group](#catalogs) with a title, an optional count and an actions slot. |
| `Timeline`                 | Events from `TimelineEntry(At, Text, Who, Tone)`, newest first, in the viewer's time zone.              |
| `Pane`                     | A titled section of a page with `Hint` and `Actions`.                                                    |
| `Setting`                  | A settings row: `Title`, `Hint` and the control on the right. Group rows in `<div class="settings">`. |
| `EmptyState`               | An empty state: `Title`, `Hint` and an optional action.                                                  |
| `PageHead`                 | Page title with `Count`, `Summary`, `UpdatedAt` with `OnRefresh`, and `Actions`. Without `Count` and `UpdatedAt` it follows the page's listings. |
| `Placeholder`              | Skeleton for content that is still loading.                                                                           |
| `AutoRefresh`              | Invokes `OnTick` every `AutoRefreshInterval` while the tab is visible.                                            |
| `Sheet`                    | Layout for a sheet: `ChildContent` and `Actions`.                                                                 |
| `Figure`                   | Large number with two caption lines (`First`, `Second`). `Alarm` marks it red. `Change` (a share: `0.12` is +12%) shows the change to the previous period, good when it grows unless `LowerIsBetter`. `Spark` adds a small line of recent values. Group in `<div class="figs">`. |
| `Chart`                    | A line or bar chart over time from `Trend(Name, Readings)` of `Reading(At, Value)`. See below.                        |
| `Strips`                   | Horizontal bars for a ranking, from `Strip(Label, Value, Shown)`.                                                   |
| `Sparkline`                | A tiny chart for a table cell or a caption from `Values`: a line with its last point marked, or `Bars`. `Tone` colors it; `Summary` makes it an image for screen readers, without it it is decoration. |
| `Meter`                    | `Used / Limit` with a bar that turns ochre at 90% and red at 100%.                                                  |
| `Crumb`                    | Removable filter chip that links to the address without the filter.                                                   |
| `CopyLine`, `CopyButton` | After a successful copy, the label briefly becomes “Copied” or the icon becomes a checkmark. The button keeps its size and focus. With reduced motion, the change is instant. |
| `Output`                   | A bordered box for logs and command output: `Text` and `Empty`, the line shown when there is no text.                 |
| `CodeEditor`               | A CodeMirror editor. `Value` and `Language` (`python` for highlighting) apply at creation. Rendering again preserves the document. To change the language, save the draft with `GetValueAsync()` and recreate the editor with a new `@key` and the saved `Value`. `ReadOnly` can change at runtime. `OnChange` reports user edits. `SetValueAsync()` replaces the text even in read-only mode without firing `OnChange`. `Label` gives the editor an accessible name. Press Escape, then Tab or Shift+Tab to leave. Set the height with `.code-editor`. |
| `Adder`                    | A one-line add form: `Placeholder`, `OnAdd` with the trimmed text, `Done`, and the button label as content. Enter adds too. |
| `KeyField`                 | A secret token in groups, with a copy button.                                                                         |
| `EntranceLayout`           | Full-screen layout without navigation, for sign-in pages: `@layout EntranceLayout`.                                 |
| `LanguageLink`             | Link to the next language, for pages outside the shell.                                                               |

MudBlazor inputs, selects, switches, checkboxes, tables, menus and snackbars are themed, so the two libraries mix without visible seams.

## An overview page

Figures, a chart and a ranking make a dashboard in one component:

![An overview page with figures, a chart and a ranking](../screenshots/overview-dark.png)

```razor
@page "/"
@inject OrderStore Store

<PageHead />

<div class="figs">
    <Figure Value="_today" First="Orders" Second="today" Change="0.12" />
    <Figure Value="_refunds" First="Refunds" Second="today" Change="0.04" LowerIsBetter Alarm="_refunds > 20" />
    <Figure Text="98.2%" First="Paid" Second="last 30 days" />
</div>

<Pane Title="Orders" Hint="Last 30 days">
    <Chart Trends="[new Trend("Orders", _orders), new Trend("Refunds", _refundsSeries)]"
           Step="Period.Day" From="_monthAgo" To="_now" />
</Pane>

<Pane Title="Top customers">
    <Strips Items="_customers" />
</Pane>
```

`Figure` takes a number in `Value` or a ready string in `Text`.

## Chart

```razor
<Chart Trends="[new Trend("Orders", _orders), new Trend("Refunds", _refunds)]" Step="Period.Day" From="_monthAgo" To="_now" />
```

| Parameter         | Description                                                                                  |
| ----------------- | -------------------------------------------------------------------------------------------- |
| `Trends`        | Series of readings. Readings in one bucket are summed; empty buckets are zero.              |
| `Kind`          | `Line` (default) or `Bars`.                                                                |
| `Step`          | `Hour`, `Day` (default), `Week` (from Monday) or `Month`, bounded in the viewer's time zone. |
| `From`, `To`  | Extend the axis beyond the readings.                                                         |
| `Format`        | Axis values. Default: whole numbers by `Words.Number`.                                     |
| `Height`        | Pixels. Default `240`.                                                                     |

## Strips and meters

`Strips` draws a ranking. `Strip(Label, Value, Shown, Detail, Lit)` carries the bar's length (`Value`), the text at its end (`Shown`), a tooltip (`Detail`) and a highlight (`Lit`). Bars scale to the largest value; pass `Peak` to fix the scale and `Wide` for a wider label column.

```razor
<Strips Items="[new Strip("Acme", 4200, "4,200"), new Strip("Globex", 2900, "2,900", Lit: true)]" />
```

`Meter` shows consumption against a limit and is meant for table cells:

```razor
<Slot Title="Seats"><Meter Used="context.Seats" Limit="context.Plan.Seats" /></Slot>
```

Without a `Limit` it shows the number alone.

## Tabs and timeline

```razor
<Tabs>
    <Tab Title="Details">
        <Facts>
            <Fact Label="Customer" Value="_order.Customer" />
            <Fact Label="Total" Value="_order.Total" />
            <Fact Label="Created" Value="_order.CreatedAt" />
        </Facts>
    </Tab>
    <Tab Title="History" Name="history">
        <Timeline Entries="_events" />
    </Tab>
</Tabs>
```

The open tab is `?tab=history` in the address, so a link opens the page on the right tab and Back works as expected. Two `Tabs` on one page need distinct `Name`s.

When a tab appears, disappears or changes its `Name`, or the group changes its `Name`, `Tabs` resolves the current address again. Give dynamic tabs distinct, stable names. An unmatched value opens the first tab and stays in the address so a matching tab can appear later. To reorder a keyed group, set `Tab.Order` to each current position. Tabs with the same or unspecified order keep their registration order. Reordering can recreate a mounted panel, so store state that must survive reordering in the owning component.

After a tab switch, the underline moves to the selected label and the new panel fades in below the stationary tab bar. Opening a direct link or enabling reduced motion skips this animation.


## Row menu

A `Menu` is a "⋯" button for the actions of one row. Put it in a `Slot`; clicking it does not open the row. An item runs through `Act` like a `Button`, so a confirmation, the "done" message, failure handling and the page refresh come with it:

```razor
<Slot Title="">
    <Menu>
        <MenuItem OnClick="() => ArchiveAsync(context)" Done="Archived">Archive</MenuItem>
        <MenuItem OnClick="() => DeleteAsync(context)" Danger
                  Confirm="@(new Confirm("Delete the order?", "It cannot be restored.", "Delete", Danger: true))">Delete</MenuItem>
    </Menu>
</Slot>
```

`Label` names the button for screen readers (default "Row actions"). For a link, use `MudMenuItem Href`.

The button stays in place and is highlighted while its menu is open. The menu fades in as its contents expand subtly from the corner next to the button, including when it opens above the row near the edge of the viewport. Pressing Escape closes the menu and returns focus to the button. With reduced motion enabled, the menu appears immediately.

## Confirmation

Set `Confirm` on a `Button` or `MenuItem` to ask before running its action. The dialog opens at the center on desktop and rises into place from the bottom on phones. The page stays in place as the dialog and its backdrop fade in together. With reduced motion enabled, both appear immediately.

## Catalogs

`Catalog` displays an expandable group on the current page. Several catalogs can be open at once. Content is mounted on expansion, becomes inert as soon as collapse begins, and is disposed when the transition finishes. Reopening during collapse keeps the mounted content.

The heading, count, and action menu stay in place. The chevron turns as the panel opens beneath the heading, then the content fades in over their shared background. On collapse, the content fades out before the panel finishes closing. Enter and Space toggle the focused heading. If Tab moves focus into the content while it is opening, the transition finishes immediately so the focused control is visible. With reduced motion enabled, the catalog goes straight to its final state.

![The Clients page with Group 124 expanded and Group 134 collapsed](../screenshots/catalogs.png)

[View the same page on a phone](../screenshots/catalogs-mobile.png).

```razor
@inject IDialogService Dialogs

<PageHead Title="Clients" Count="@Groups.Sum(group => group.ClientCount)">
    <Actions>
        <Button OnClick="CreateGroupAsync" Refresh="false">New catalog</Button>
    </Actions>
</PageHead>

@foreach (var group in Groups)
{
    <Catalog @key="group.Id" Title="@group.Name" Count="@group.ClientCount">
        <Listing TItem="Client" Name="@($"clients-{group.Id}")"
                 Load="(query, token) => Store.ClientsAsync(group.Id, query, token)">
            <Columns>
                <Cell Title="Name" Value="client => client.Name" Sort />
                <Cell Title="Email" Value="client => client.Email" />
            </Columns>
        </Listing>
    </Catalog>
}

@code {
    private async Task CreateGroupAsync()
    {
        if (await Dialogs.ShowFormAsync<NewClientGroup, ClientGroupDraft>("New catalog") is not null)
            Groups = await Store.GroupsAsync();
    }
}
```

`NewClientGroup` is a [form in a sheet](forms.md) with a required name field. Save the group in the form's `OnSubmit` handler. `ShowFormAsync` returns the draft when the save succeeds. Reload the groups at that point. The `@key` preserves the expanded groups across that update.

Put a [menu](#row-menu) in the catalog's `Actions` slot for actions such as rename and delete. Give each nested `Listing` a distinct `Name` to keep its paging and filters independent. For concurrent EF Core loads, give each request its own context.

## Wizard

A `Wizard` shows `Steps` next to the open step and the buttons that move between them. Only the open `WizardStep` renders. `Current` is the index of the open step; bind it with `@bind-Current` to read or set it, or leave it out and the wizard keeps it itself.

`Title` and `Detail` update the header when their values change. The open step's title also labels the wizard body for assistive technology.

```razor
<Wizard @bind-Current="_step" OnFinish="CreateAsync" Done="Order created">
    <WizardStep Title="Customer" Detail="@_draft.Customer" OnLeave="CheckCustomer">
        <MudTextField @bind-Value="_draft.Customer" Label="Customer" />
    </WizardStep>
    <WizardStep Title="Delivery">
        <MudTextField @bind-Value="_draft.Address" Label="Address" />
    </WizardStep>
</Wizard>

@code {
    private void CheckCustomer()
    {
        if (string.IsNullOrWhiteSpace(_draft.Customer))
            throw new PanelException("Enter the customer");
    }
}
```

`OnLeave` runs when the user presses "Next", or "Finish" on the last step. A `PanelException` keeps the user on the step, marks it failed in the header and shows its message. "Next" never reloads the page. "Finish" runs `OnFinish` through `Act`, so `Done`, `Confirm` and `Refresh` work as on a `Button`; `Finish` changes its label. Back invalidates a pending leave check and is blocked while a bound transition or finish callback is being committed.

Use `WizardStep.TryLeaveAsync` and `Wizard.TryFinishAsync` for direct, result-bearing callbacks. Returning `false` or cancelling the task stops the transition or finish operation. The explicit callbacks take precedence over `OnLeave` and `OnFinish` when supplied.

Back, a change to `Current` or a change to the step sequence invalidates a pending leave check. Its result cannot advance or finish the wizard or mark another step as failed. An empty wizard has no transition buttons.

For dynamic steps, give each step a stable `@key` and set `Order` to its current position. Steps with equal `Order` keep their registration order. The default is `0`. A surviving open step stays selected across reordering and updates the bound index. Removing it selects the step at the same index, or the last remaining step.

```razor
<Wizard @bind-Current="_step">
    @foreach (var item in _steps)
    {
        <WizardStep @key="item.Id" Order="@item.Position" Title="@item.Title">@item.Content</WizardStep>
    }
</Wizard>
```
