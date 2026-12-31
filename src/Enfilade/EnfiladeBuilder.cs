using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Enfilade;

public sealed class EnfiladeBuilder(IServiceCollection services)
{
    public IServiceCollection Services { get; } = services ?? throw new ArgumentNullException(nameof(services));

    public EnfiladeBuilder AddSection<TPage>(string title) where TPage : IComponent => AddSection<TPage>(title, _ => { });

    public EnfiladeBuilder AddSection<TPage>(Func<string> title) where TPage : IComponent => AddSection<TPage>(title, _ => { });

    public EnfiladeBuilder AddSection<TPage>(string title, Action<SectionSetup> setup) where TPage : IComponent
    {
        ArgumentNullException.ThrowIfNull(title);
        return AddSection<TPage>(() => title, setup);
    }

    public EnfiladeBuilder AddSection<TPage>(Func<string> title, Action<SectionSetup> setup) where TPage : IComponent
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(setup);
        var details = new SectionSetup();
        setup(details);
        var section = new Section(typeof(TPage), title) { Icon = details.IconSvg, Badge = details.Counter };
        return Configure(options =>
        {
            options.Assemblies.Add(typeof(TPage).Assembly);
            options.Navigation.Add(section);
        });
    }

    public EnfiladeBuilder AddCaption(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return AddCaption(() => text);
    }

    public EnfiladeBuilder AddCaption(Func<string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Configure(options => options.Navigation.Add(new Caption(text)));
    }

    public EnfiladeBuilder AddAccountLink(string title, string href)
    {
        ArgumentNullException.ThrowIfNull(title);
        return AddAccountLink(() => title, href);
    }

    public EnfiladeBuilder AddAccountLink(Func<string> title, string href)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(href);
        return Configure(options => options.AccountLinks.Add(new AccountLink(title, href)));
    }

    public EnfiladeBuilder AddComponentVersion(string name, string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        return Configure(options => options.ComponentVersions.Add((name, version)));
    }

    public EnfiladeBuilder AddPages<TPage>() where TPage : IComponent => AddPages(typeof(TPage).Assembly);

    public EnfiladeBuilder AddPages(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return Configure(options => options.Assemblies.Add(assembly));
    }

    public EnfiladeBuilder AddStylesheet(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Configure(options => options.Stylesheets.Add(path));
    }

    public EnfiladeBuilder ShowMessageOf<TException>(Func<TException, string?> message) where TException : Exception
    {
        Services.ShowMessageOf(message);
        return this;
    }

    private EnfiladeBuilder Configure(Action<EnfiladeOptions> configure)
    {
        Services.Configure(configure);
        return this;
    }
}
