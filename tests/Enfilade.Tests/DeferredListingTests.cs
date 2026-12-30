using Microsoft.AspNetCore.Components;

namespace Enfilade.Tests;

public class DeferredListingTests
{
    [Fact]
    public async Task Changes_compose_until_acknowledged_and_reset_on_external_navigation()
    {
        var nav = new DeferredNavigation();
        var context = new ListingContext<int>(nav, () => null, () => true);
        await context.GoAsync(a => a with { Search = "blue" });
        var first = nav.Target;
        await context.GoAsync(a => a with { Sort = new SortOrder("name", false) });
        Assert.Equal("blue", ListingAddress.Read(nav.Target, null).Search);
        context.Acknowledge(first);
        await context.GoAsync(a => a with { Page = 2 });
        var combined = ListingAddress.Read(nav.Target, null);
        Assert.Equal("blue", combined.Search);
        Assert.Equal("name", combined.Sort?.Key);
        Assert.Equal(2, combined.Page);
        context.Acknowledge(nav.Uri);
        await context.GoAsync(a => a with { Page = 3 });
        Assert.Null(ListingAddress.Read(nav.Target, null).Search);
    }

    private sealed class DeferredNavigation : NavigationManager
    {
        public DeferredNavigation() => Initialize("https://example.test/", "https://example.test/");
        public string Target { get; private set; } = "";
        protected override void NavigateToCore(string uri, NavigationOptions options) => Target = uri;
    }
}
