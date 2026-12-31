using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Enfilade.Tests;

public class EnfiladeBuilderTests
{
    [Fact]
    public void Pages_can_be_registered_by_component_without_a_menu_entry()
    {
        var options = Build(shell => shell.AddPages<Device>());
        Assert.Empty(options.Navigation);
        Assert.Equal([typeof(Device).Assembly], options.Assemblies);
    }

    [Fact]
    public void Section_title_is_evaluated_when_read()
    {
        var title = "Before";
        var options = Build(shell => shell.AddSection<Home>(() => title));
        title = "After";
        Assert.Equal(title, Assert.IsType<Section>(Assert.Single(options.Navigation)).Title());
    }

    [Fact]
    public void Section_opens_the_page_at_its_route()
    {
        var section = Assert.IsType<Section>(Assert.Single(Build(shell => shell.AddSection<Clients>(() => "Clients")).Navigation));

        Assert.Equal("clients", section.Href);
        Assert.Equal(NavLinkMatch.Prefix, section.Match);
        Assert.Equal("Clients", section.Title());
    }

    [Fact]
    public void Section_at_the_root_is_current_only_on_the_root()
    {
        var section = Assert.IsType<Section>(Assert.Single(Build(shell => shell.AddSection<Home>(() => "Home")).Navigation));

        Assert.Equal("", section.Href);
        Assert.Equal(NavLinkMatch.All, section.Match);
    }

    [Fact]
    public void Section_takes_the_route_without_parameters()
    {
        var section = Assert.IsType<Section>(Assert.Single(Build(shell => shell.AddSection<Client>(() => "Client")).Navigation));

        Assert.Equal("client", section.Href);
    }

    [Fact]
    public void Page_reachable_only_with_parameters_cannot_be_a_section()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddEnfilade().AddSection<Device>(() => "Device"));

        Assert.Contains(nameof(Device), error.Message);
    }

    [Fact]
    public void Navigation_keeps_the_order_of_registration()
    {
        var options = Build(shell => shell
            .AddSection<Home>(() => "Home")
            .AddCaption(() => "Access")
            .AddSection<Clients>(() => "Clients"));

        Assert.Collection(
            options.Navigation,
            entry => Assert.Equal("Home", Assert.IsType<Section>(entry).Title()),
            entry => Assert.Equal("Access", Assert.IsType<Caption>(entry).Text()),
            entry => Assert.Equal("Clients", Assert.IsType<Section>(entry).Title()));
    }

    [Fact]
    public void Section_brings_the_pages_of_its_assembly()
    {
        var options = Build(shell => shell.AddSection<Clients>(() => "Clients").AddSection<Home>(() => "Home"));

        Assert.Equal([typeof(Clients).Assembly], options.Assemblies);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Routing_assemblies_follow_registration_even_after_an_early_read(bool pagesFirst)
    {
        var pages = typeof(ComponentBase).Assembly;
        var sections = typeof(Clients).Assembly;
        var options = Build(panel =>
        {
            if (pagesFirst)
                panel.AddPages(pages);
            else
                panel.AddSection<Clients>("Clients");

            panel.Services.Configure<EnfiladeOptions>(current => Assert.Single(current.AdditionalAssemblies));
            panel.AddPages(typeof(EnfiladeOptions).Assembly);
            if (pagesFirst)
                panel.AddSection<Clients>("Clients");
            else
                panel.AddPages(pages);
        });

        Assert.Collection(options.AdditionalAssemblies.OrderBy(assembly => assembly != pages),
            assembly => Assert.Equal(pages, assembly),
            assembly => Assert.Equal(sections, assembly));
        options.Assemblies.Remove(pages);
        Assert.Same(sections, Assert.Single(options.AdditionalAssemblies));
    }

    [Fact]
    public void Plain_titles_need_no_lambda()
    {
        var options = Build(shell => shell.AddCaption("Access").AddSection<Clients>("Clients"));

        Assert.Equal("Access", Assert.IsType<Caption>(options.Navigation[0]).Text());
        Assert.Equal("Clients", Assert.IsType<Section>(options.Navigation[1]).Title());
    }

    [Fact]
    public void Page_finds_its_own_section()
    {
        var options = Build(shell => shell.AddSection<Home>("Home").AddSection<Clients>("Clients"));

        Assert.Equal("Clients", options.SectionOf(typeof(Clients))?.Title());
        Assert.Null(options.SectionOf(typeof(Client)));
    }

    [Fact]
    public void Stylesheets_follow_the_order_of_registration()
    {
        var options = Build(shell => shell.AddStylesheet("a.css").AddStylesheet("b.css"));

        Assert.Equal(["a.css", "b.css"], options.Stylesheets);
    }

    [Fact]
    public async Task Section_setup_keeps_icon_and_badge()
    {
        var options = Build(shell => shell.AddSection<Clients>("Clients", section => section
            .Icon("<path d=\"M0 0h24v24H0z\" />")
            .Badge<Counter>(counter => counter.CountAsync())));
        var services = new ServiceCollection().AddSingleton(new Counter(7)).BuildServiceProvider();

        var section = Assert.IsType<Section>(Assert.Single(options.Navigation));
        Assert.Equal("<path d=\"M0 0h24v24H0z\" />", section.Icon);
        Assert.Equal(7, await section.Badge!(services));
    }

    [Fact]
    public void Account_links_keep_their_order()
    {
        var options = Build(shell => shell.AddAccountLink("Profile", "profile").AddAccountLink(() => "Keys", "keys"));

        Assert.Equal(["Profile", "Keys"], options.AccountLinks.Select(link => link.Title()));
        Assert.Equal(["profile", "keys"], options.AccountLinks.Select(link => link.Href));
    }

    private static EnfiladeOptions Build(Action<EnfiladeBuilder> configure)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        configure(services.AddEnfilade());
        return services.BuildServiceProvider().GetRequiredService<IOptions<EnfiladeOptions>>().Value;
    }

    private sealed class Counter(long count)
    {
        public Task<long> CountAsync() => Task.FromResult(count);
    }

    [Route("/")]
    private sealed class Home : ComponentBase;

    [Route("/clients")]
    private sealed class Clients : ComponentBase;

    [Route("/client/{id:guid}")]
    [Route("/client")]
    private sealed class Client : ComponentBase;

    [Route("/devices/{id}")]
    private sealed class Device : ComponentBase;

    [AllowAnonymous]
    [Route("/welcome")]
    private class Welcome : ComponentBase;

    [Route("/signup")]
    private sealed class Signup : Welcome;
}
