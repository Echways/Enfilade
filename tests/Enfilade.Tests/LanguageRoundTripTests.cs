using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Enfilade.Tests;

public class LanguageRoundTripTests
{
    [Fact]
    public void Host_can_keep_its_own_localization_providers()
    {
        var services = WebApplication.CreateBuilder().Services;
        services.Configure<RequestLocalizationOptions>(o => o.RequestCultureProviders = [new QueryStringRequestCultureProvider()]);
        services.AddEnfilade(shell => shell.ConfigureRequestLocalization = false);
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<RequestLocalizationOptions>>().Value;
        Assert.IsType<QueryStringRequestCultureProvider>(Assert.Single(options.RequestCultureProviders));
    }

    [Fact]
    public void Language_cookie_covers_the_mount_root_and_children_only()
    {
        var context = new DefaultHttpContext();
        context.Request.PathBase = "/admin";
        LanguageChoice.Choose(context, "en", null, Options.Create(new EnfiladeOptions()));
        var cookies = new CookieContainer();
        var root = new Uri("https://example.test/admin");
        cookies.SetCookies(root, context.Response.Headers.SetCookie.ToString());
        Assert.NotEmpty(cookies.GetCookieHeader(root));
        Assert.NotEmpty(cookies.GetCookieHeader(new Uri(root, "/admin/orders")));
        Assert.Empty(cookies.GetCookieHeader(new Uri(root, "/administrator")));
    }

    [Fact]
    public async Task Switch_links_write_the_canonical_cookie_and_restore_the_culture()
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddEnfilade(shell =>
        {
            shell.Language = "EN";
            shell.Languages = ["en", "ru-ru"];
        });
        await using var app = builder.Build();
        app.UseRequestLocalization();
        app.MapGet("/language/{culture}", (HttpContext context, string culture, string? back, IOptions<EnfiladeOptions> options) =>
            LanguageChoice.Choose(context, culture, back, options));
        app.MapGet("/welcome", () => CultureInfo.CurrentUICulture.Name);
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        var options = app.Services.GetRequiredService<IOptions<EnfiladeOptions>>().Value;
        var navigation = new TestNavigation();
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            await FollowAsync("ru-RU");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
            await FollowAsync("en");
            await CheckCookieAsync("language/RU-ru?back=welcome", "ru-RU");
            using var unknown = await client.GetAsync("/language/de?back=welcome", token);
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
            Assert.False(unknown.Headers.Contains("Set-Cookie"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }

        async Task FollowAsync(string expected)
        {
            var next = LanguageChoice.Next(options);
            Assert.NotNull(next);
            Assert.Equal(expected, next.Name);
            var path = LanguageChoice.Path(navigation, next);
            Assert.Equal($"language/{expected}?back=welcome", path);
            await CheckCookieAsync(path, expected);
        }

        async Task CheckCookieAsync(string path, string expected)
        {
            using var response = await client.GetAsync(path, token);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/welcome", response.Headers.Location?.OriginalString);
            var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).Split(';')[0];
            var value = CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(expected));
            Assert.Equal($"{CookieRequestCultureProvider.DefaultCookieName}={value}", Uri.UnescapeDataString(cookie));
            using var request = new HttpRequestMessage(HttpMethod.Get, "/welcome");
            request.Headers.Add("Cookie", cookie);
            using var page = await client.SendAsync(request, token);
            Assert.Equal(expected, await page.Content.ReadAsStringAsync(token));
        }
    }

    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/", "http://localhost/welcome");
    }
}
