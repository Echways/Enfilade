using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Enfilade.Tests;

public sealed class EnfiladeBuilderArgumentNullTests
{
    [Fact]
    public void AddSection_ThrowsForNullTitle()
    {
        var builder = CreateBuilder();

        var exception = Assert.Throws<ArgumentNullException>(() => builder.AddSection<TestComponent>((string)null!));

        Assert.Equal("title", exception.ParamName);
    }

    [Fact]
    public void AddSection_ThrowsForNullTitleFactory()
    {
        var builder = CreateBuilder();

        var exception = Assert.Throws<ArgumentNullException>(() => builder.AddSection<TestComponent>((Func<string>)null!));

        Assert.Equal("title", exception.ParamName);
    }

    [Fact]
    public void AddSection_ThrowsForNullSetup()
    {
        var builder = CreateBuilder();

        var exception = Assert.Throws<ArgumentNullException>(() => builder.AddSection<TestComponent>("Title", null!));

        Assert.Equal("setup", exception.ParamName);
    }

    [Fact]
    public void AddCaption_ThrowsForNullText()
    {
        var builder = CreateBuilder();

        var exception = Assert.Throws<ArgumentNullException>(() => builder.AddCaption((string)null!));

        Assert.Equal("text", exception.ParamName);
    }

    [Fact]
    public void AddCaption_ThrowsForNullTextFactory()
    {
        var builder = CreateBuilder();

        var exception = Assert.Throws<ArgumentNullException>(() => builder.AddCaption((Func<string>)null!));

        Assert.Equal("text", exception.ParamName);
    }

    [Fact]
    public void AddAccountLink_ThrowsForNullHref()
    {
        var builder = CreateBuilder();

        var exception = Assert.Throws<ArgumentNullException>(() => builder.AddAccountLink("Title", null!));

        Assert.Equal("href", exception.ParamName);
    }

    [Fact]
    public void AddPages_ThrowsForNullAssembly()
    {
        var builder = CreateBuilder();

        var exception = Assert.Throws<ArgumentNullException>(() => builder.AddPages((Assembly)null!));

        Assert.Equal("assembly", exception.ParamName);
    }

    [Fact]
    public void AddStylesheet_ThrowsForNullPath()
    {
        var builder = CreateBuilder();

        var exception = Assert.Throws<ArgumentNullException>(() => builder.AddStylesheet(null!));

        Assert.Equal("path", exception.ParamName);
    }

    private static EnfiladeBuilder CreateBuilder() =>
        new ServiceCollection().AddEnfilade();

    [Route("/")]
    private sealed class TestComponent : ComponentBase;
}
