using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using Xunit;

namespace Enfilade.Tests;

public sealed class TabOrderTests : BunitContext
{
    public TabOrderTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
    }

    private static RenderFragment Items(string keys, bool ordered = true, string b = "b") => builder =>
    {
        foreach (var key in keys)
        {
            builder.OpenComponent<Tab>(0);
            builder.SetKey(key);
            builder.AddAttribute(1, nameof(Tab.Title), key.ToString());
            builder.AddAttribute(2, nameof(Tab.Name), key == 'b' ? b : key.ToString());
            if (ordered)
                builder.AddAttribute(3, nameof(Tab.Order), keys.IndexOf(key));
            builder.AddAttribute(4, nameof(Tab.ChildContent), (RenderFragment)(body =>
            {
                body.OpenElement(0, "p");
                body.AddAttribute(1, "class", "probe");
                body.AddContent(2, key.ToString());
                body.CloseElement();
            }));
            builder.CloseComponent();
        }
    };

    private static void Check(IRenderedComponent<Tabs> cut, string order, string active) =>
        cut.WaitForAssertion(() =>
        {
            var panels = cut.FindComponent<MudTabs>().Instance.Panels;
            Assert.Equal(order.Length, panels.Count);
            Assert.Equal(order, string.Concat(cut.FindAll(".mud-tab").Select(tab => tab.TextContent.Trim())));
            Assert.Equal(active, cut.Find(".mud-tab-active").TextContent.Trim());
            Assert.Equal(active, Assert.Single(cut.FindAll(".probe")).TextContent);
        });

    [Fact]
    public async Task NamedSelectionSurvivesOrderAndMembershipChanges()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/?keep=1&tab=b");
        var writes = 0;
        nav.LocationChanged += (_, _) => writes++;
        var cut = Render<Tabs>(p => p.Add(x => x.ChildContent, Items("abc")));
        Check(cut, "abc", "b");

        void Show(string keys, string b = "b") =>
            cut.Render(p => p.Add(x => x.ChildContent, Items(keys, b: b)));
        Show("cab");
        Check(cut, "cab", "b");
        Show("bca");
        Check(cut, "bca", "b");
        Show("ac");
        Check(cut, "ac", "a");
        Show("abc");
        Check(cut, "abc", "b");
        Show("cab", "beta");
        Check(cut, "cab", "c");
        Show("cab");
        Check(cut, "cab", "b");
        Assert.EndsWith("?keep=1&tab=b", nav.Uri);
        Assert.Equal(0, writes);

        await cut.InvokeAsync(() => cut.FindAll(".mud-tab")[1].Click());
        Check(cut, "cab", "a");
        Assert.EndsWith("?keep=1&tab=a", nav.Uri);
        Assert.Equal(1, writes);
        nav.NavigateTo("/?keep=1&tab=b");
        Check(cut, "cab", "b");
        nav.NavigateTo("/?keep=1&tab=unknown");
        Check(cut, "cab", "c");
        Assert.Equal(3, writes);
    }

    [Fact]
    public void UnorderedKeyedTabsRetainRegistrationOrder()
    {
        var cut = Render<Tabs>(p => p.Add(x => x.ChildContent, Items("abc", false)));
        cut.Render(p => p.Add(x => x.ChildContent, Items("cab", false)));
        Check(cut, "abc", "a");
    }

    [Fact]
    public async Task StaticHostRetainsNumericFallbackAndFirstTabUrl()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/?keep=1&tab=1");
        var cut = Render<Hosts.TwoTabs>();
        Assert.Equal("История заказа", cut.Find(".history").TextContent);
        await cut.InvokeAsync(() => cut.FindAll(".mud-tab")[0].Click());
        cut.WaitForAssertion(() => Assert.Equal("Обзор заказа", cut.Find(".overview").TextContent));
        Assert.EndsWith("?keep=1", nav.Uri);
    }
}
