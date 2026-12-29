using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Enfilade.Layout;
using Enfilade.Tests.Hosts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Enfilade.Tests;

public class PanelAuthorizationTests : PanelContext
{
    [Theory]
    [InlineData(true, "guest")]
    [InlineData(true, "member")]
    [InlineData(true, "admin")]
    [InlineData(false, "guest")]
    [InlineData(false, "member")]
    [InlineData(false, "admin")]
    public async Task Menu_http_and_interactive_navigation_follow_the_same_policies(bool privatePanel, string viewer)
    {
        var token = Xunit.TestContext.Current.CancellationToken;
        var login = privatePanel ? "welcome" : null;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(PanelAuthorizationTests).Assembly.GetName().Name!,
        });
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, ViewerAuthentication>("test", null);
        builder.Services.AddAuthorization(options => Policies(options, privatePanel));
        RegisterSections(builder.Services.AddEnfilade(options =>
        {
            options.LoginPath = login;
            options.ShowVersion = false;
        }));

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapEnfilade();
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("Viewer", viewer);

        Services.RemoveAll<IAuthorizationService>();
        Services.RemoveAll<IAuthorizationPolicyProvider>();
        Services.AddAuthorization(options => Policies(options, privatePanel));
        Services.AddSingleton<AuthenticationStateProvider>(new ViewerState(PrincipalFor(viewer)));
        Services.Configure<EnfiladeOptions>(options => options.LoginPath = login);
        RegisterSections(new EnfiladeBuilder(Services));

        var location = Services.GetRequiredService<NavigationManager>();
        location.NavigateTo("welcome");
        var router = Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<Routes>());
        var isAdmin = viewer == "admin";
        var signedIn = viewer != "guest";
        await CheckAsync<EveryonePage>("everyone", privatePanel ? isAdmin : signedIn);
        await CheckAsync<AdminsPage>("admins", isAdmin);
        await CheckAsync<DefaultPolicyPage>("default-policy", isAdmin);
        await CheckAsync<ReaderPage>("reader", privatePanel ? isAdmin : signedIn);
        await CheckAsync<WelcomePage>("welcome", allowed: true);

        if (privatePanel && !signedIn)
        {
            using var negotiation = await client.PostAsync("/_blazor/negotiate?negotiateVersion=1", null, token);
            Assert.Equal(HttpStatusCode.OK, negotiation.StatusCode);

            using var language = await client.GetAsync("/language/en?back=welcome", token);
            Assert.Equal(HttpStatusCode.Redirect, language.StatusCode);
            Assert.Equal("/welcome", language.Headers.Location?.OriginalString);
        }

        async Task CheckAsync<TPage>(string path, bool allowed) where TPage : IComponent
        {
            router.WaitForAssertion(() =>
            {
                Assert.NotNull(router.Find("nav a[href='welcome']"));
                Assert.Equal(allowed, router.FindAll($"nav a[href='{path}']").Count == 1);
            });

            using var response = await client.GetAsync(path, token);
            Assert.Equal(allowed ? HttpStatusCode.OK : signedIn ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized, response.StatusCode);

            await router.InvokeAsync(() => location.NavigateTo(path));
            router.WaitForAssertion(() =>
            {
                Assert.Equal(allowed, router.FindComponents<TPage>().Count == 1);
                if (!allowed && !signedIn && privatePanel)
                    Assert.EndsWith("/welcome", location.Uri, StringComparison.Ordinal);
                else if (!allowed)
                    Assert.Contains(EnfiladeText.ForbiddenHeading, router.Find("main").TextContent, StringComparison.Ordinal);
            });
        }
    }

    private static void RegisterSections(EnfiladeBuilder panel) => panel
        .AddSection<EveryonePage>("Everyone")
        .AddSection<AdminsPage>("Admins")
        .AddSection<DefaultPolicyPage>("Default")
        .AddSection<ReaderPage>("Reader")
        .AddSection<WelcomePage>("Welcome");

    private static void Policies(AuthorizationOptions options, bool privatePanel)
    {
        options.DefaultPolicy = new AuthorizationPolicyBuilder().RequireRole("admin").Build();
        if (!privatePanel)
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        options.AddPolicy("reader", policy => policy.RequireClaim("reader"));
    }

    private static ClaimsPrincipal PrincipalFor(string viewer) => viewer switch
    {
        "admin" => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, viewer), new Claim(ClaimTypes.Role, "admin"), new Claim("reader", "yes")], "test")),
        "member" => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, viewer), new Claim("reader", "yes")], "test")),
        _ => new(new ClaimsIdentity()),
    };

    private sealed class ViewerState(ClaimsPrincipal viewer) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(viewer));
    }

    private sealed class ViewerAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var user = PrincipalFor(Request.Headers["Viewer"].ToString());
            return Task.FromResult(user.Identity?.IsAuthenticated == true
                ? AuthenticateResult.Success(new AuthenticationTicket(user, Scheme.Name))
                : AuthenticateResult.NoResult());
        }
    }
}
