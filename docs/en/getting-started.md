# Getting started

[English](getting-started.md) · [Русский](../ru/getting-started.md) · [Documentation](README.md)

This page takes an empty Blazor Server project to a working panel with one section.

## Requirements

- .NET 10
- A Blazor Server host (`Microsoft.NET.Sdk.Web`). Enfilade runs on interactive server rendering and brings [MudBlazor](https://mudblazor.com) with it.

## Installation

```shell
dotnet new web -n PanelHost -f net10.0 --no-https
cd PanelHost
dotnet add package Enfilade
mkdir Pages
```

## Host

Replace `Program.cs` with the following code. `PanelHost` is the project's default `RootNamespace`. If yours differs, replace `PanelHost` in the pages import. Razor imports do not apply to `Program.cs`.

```csharp
using Enfilade;
using PanelHost.Pages;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEnfilade(shell => shell.Brand = "Orders")
    .AddSection<Home>("Home");

var app = builder.Build();
app.MapEnfilade();
app.Run();
```

Add the namespaces to `_Imports.razor`:

```razor
@using Enfilade
@using MudBlazor
```

`MapEnfilade` maps the panel, its static assets, and the language endpoint. It also adds request localization and antiforgery to the pipeline, so call it after any authentication middleware.

`AddEnfilade` returns an `EnfiladeBuilder`. Everything else, from sections to error messages, is configured by chaining on it. See [Sections](sections.md).

## The first section

A section is a routable Razor component. Create `Pages/Home.razor`:

```razor
@page "/"

<PageHead />
<Pane Title="Welcome" Hint="Your first section">
    <p>The navigation, the theme and the error handling are already in place.</p>
</Pane>
```

`PageHead` takes the heading from the navigation entry, so the page and its menu item cannot drift apart. It also sets the document title to `Home · Orders`.

Run the host and open [the first section](http://127.0.0.1:5077/). The page should show `Welcome` and `Your first section`.

```shell
dotnet run -- --urls http://127.0.0.1:5077
```

## A section with data

This optional example assumes an `Order` model and a registered `ShopContext` with an `Orders` query. Create `Pages/Orders.razor` using the component below and add `OrderStore` to your project. Replace the previous `AddEnfilade` registration in `Program.cs` with the following block before `builder.Build()`:

```csharp
builder.Services.AddScoped<OrderStore>();
builder.Services.AddEnfilade(shell => shell.Brand = "Orders")
    .AddSection<Home>("Home")
    .AddSection<Orders>("Orders");
```

```razor
@page "/orders"
@inject OrderStore Store

<PageHead />
<Listing TItem="Order" Load="Store.PageAsync" SearchBy="[order => order.Customer]" Sort="-createdAt">
    <Filters>
        <Search />
    </Filters>
    <Columns>
        <Cell Title="Customer" Value="order => order.Customer" Sort />
        <Cell Title="Total" Value="order => order.Total" Sort />
        <Cell Title="Created" Value="order => order.CreatedAt" Sort />
    </Columns>
</Listing>
```

```csharp
public sealed class OrderStore(ShopContext db)
{
    public Task<ListPage<Order>> PageAsync(ListQuery<Order> query, CancellationToken token) =>
        Task.FromResult(db.Orders.ToPage(query));
}
```

Search, sorting and paging work, the state lives in the address, and the first load shows a skeleton. See [Listings](listings.md) for filters, selection and live reload.

## What to read next

| If you want to | Read |
| -------------- | ---- |
| Register more pages, icons and counters in the menu | [Sections](sections.md) |
| Run actions with confirmation and readable errors | [Actions](actions.md) |
| Build tables with filters, selection and live reload | [Listings](listings.md) |
| Edit records in a side sheet | [Dialogs and forms](forms.md) |
| Put numbers, charts and tabs on a page | [Components](components.md) |
| Close the panel behind a sign-in | [Authentication](authentication.md) |
| Switch languages and the theme | [Localization](localization.md), [Styling](styling.md) |
