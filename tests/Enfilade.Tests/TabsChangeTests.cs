using Enfilade.Tests.Hosts;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Enfilade.Tests;

public class TabsChangeTests : PanelContext
{
    [Theory]
    [InlineData("other", "tab", true)]
    [InlineData("history", "tab", false)]
    [InlineData("history", "other", true)]
    public void Registration_and_names_resolve_the_existing_address(string name, string group, bool visible)
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/?tab=history&keep=1");
        var uri = navigation.Uri;
        var changes = 0;
        navigation.LocationChanged += (_, _) => changes++;
        var tabs = Render<TwoTabs>(p => p
            .Add(host => host.SecondName, name)
            .Add(host => host.Group, group)
            .Add(host => host.ShowHistory, visible));
        tabs.WaitForAssertion(() => Assert.Single(tabs.FindAll(".overview")));

        tabs.Render(p => p
            .Add(host => host.SecondName, "history")
            .Add(host => host.Group, "tab")
            .Add(host => host.ShowHistory, true));
        tabs.WaitForAssertion(() =>
        {
            Assert.Single(tabs.FindAll(".history"));
            Assert.Empty(tabs.FindAll(".overview"));
            Assert.Equal(uri, navigation.Uri);
            Assert.Equal(0, changes);
        });
    }
}
