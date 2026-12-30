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
    [InlineData(true, "guest", false, false, false, false, false)]
    [InlineData(true, "member", false, false, false, false, false)]
    [InlineData(true, "manager", true, false, true, false, false)]
    [InlineData(true, "operator", false, false, false, false, false)]
    [InlineData(true, "admin", true, true, true, true, true)]
    [InlineData(false, "guest", false, false, false, false, false)]
    [InlineData(false, "member", true, false, false, true, false)]
    [InlineData(false, "manager", true, false, true, false, false)]
    [InlineData(false, "operator", true, true, false, false, false)]
    [InlineData(false, "admin", true, true, true, true, true)]
    public async Task Menu_http_and_interactive_routes_agree_for_principal_based_policies(
        bool privatePanel, string viewer, bool plain, bool admins, bool general, bool reader, bool combined)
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
        location.NavigateTo("access-probe");
        var router = Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<Routes>());
        var signedIn = viewer != "guest";
        await CheckAsync<EveryonePage>("everyone", plain);
        await CheckAsync<AdminsPage>("admins", admins);
        await CheckAsync<DefaultPolicyPage>("default-policy", general);
        await CheckAsync<ReaderPage>("reader", reader);
        await CheckAsync<CombinedReaderPage>("combined-reader", combined);
        await CheckAsync<WelcomePage>("welcome", allowed: true);

        if (privatePanel && !signedIn)
        {
            using var negotiation = await client.PostAsync("/_blazor/negotiate?negotiateVersion=1", null, token);
            Assert.Equal(HttpStatusCode.OK, negotiation.StatusCode);

            using var language = await client.GetAsync("/language/en?back=welcome", token);
            Assert.Equal(HttpStatusCode.Redirect, language.StatusCode);
            Assert.Equal("/welcome", language.Headers.Location?.OriginalString);
        }

        void CheckMenu()
        {
            Assert.Single(router.FindAll("nav a[href='welcome']"));
            var text = string.Concat(router.FindAll("nav").Select(nav => nav.TextContent));
            CheckCaption("GroupScope", admins || plain);
            CheckCaption("GroupDefault", general);
            CheckCaption("GroupReading", reader || combined);
            CheckCaption("GroupPublic", true);
            CheckCaption("GroupEmpty", false);

            void CheckCaption(string marker, bool visible) =>
                Assert.Equal(visible ? 1 : 0, text.Split(marker, StringSplitOptions.None).Length - 1);
        }

        async Task CheckAsync<TPage>(string path, bool allowed) where TPage : IComponent
        {
            if (location.ToBaseRelativePath(location.Uri) != "access-probe")
                await router.InvokeAsync(() => location.NavigateTo("access-probe"));
            router.WaitForAssertion(() =>
            {
                Assert.Single(router.FindComponents<AccessProbePage>());
                CheckMenu();
                Assert.Equal(allowed ? 1 : 0, router.FindAll($"nav a[href='{path}']").Count);
            });

            using var response = await client.GetAsync(path, token);
            Assert.Equal(allowed ? HttpStatusCode.OK : signedIn ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized, response.StatusCode);

            await router.InvokeAsync(() => location.NavigateTo(path));
            router.WaitForAssertion(() =>
            {
                var redirected = !allowed && !signedIn && privatePanel;
                Assert.Equal(location.ToAbsoluteUri(redirected ? "welcome" : path).AbsoluteUri, location.Uri);
                Assert.Empty(router.FindComponents<AccessProbePage>());
                Assert.Equal(allowed ? 1 : 0, router.FindComponents<TPage>().Count);
                if (redirected)
                    Assert.Single(router.FindComponents<WelcomePage>());
                else if (!allowed)
                    Assert.Contains(EnfiladeText.ForbiddenHeading, router.Find("main").TextContent, StringComparison.Ordinal);
            });
        }
    }

    private static void RegisterSections(EnfiladeBuilder panel) => panel
        .AddCaption("GroupScope")
        .AddSection<AdminsPage>("Admins")
        .AddSection<EveryonePage>("Everyone")
        .AddCaption("GroupDefault")
        .AddSection<DefaultPolicyPage>("Default")
        .AddCaption("GroupReading")
        .AddSection<ReaderPage>("Reader")
        .AddSection<CombinedReaderPage>("Combined")
        .AddCaption("GroupPublic")
        .AddSection<WelcomePage>("Welcome")
        .AddCaption("GroupEmpty");

    private static void Policies(AuthorizationOptions options, bool privatePanel)
    {
        options.DefaultPolicy = new AuthorizationPolicyBuilder().RequireClaim("panel").Build();
        if (!privatePanel)
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        options.AddPolicy("reader", policy => policy.RequireClaim("reader"));
    }

    private static ClaimsPrincipal PrincipalFor(string viewer) => viewer switch
    {
        "admin" => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, viewer), new Claim(ClaimTypes.Role, "admin"), new Claim("panel", "yes"), new Claim("reader", "yes")], "test")),
        "manager" => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, viewer), new Claim("panel", "yes")], "test")),
        "operator" => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, viewer), new Claim(ClaimTypes.Role, "admin")], "test")),
        "member" => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, viewer), new Claim("reader", "yes")], "test")),
        _ => new(new ClaimsIdentity()),
    };

    [Fact]
    public async Task Current_route_and_menu_follow_changes_to_the_authenticated_principal()
    {
        var state = new ViewerState(PrincipalFor("admin"));
        Services.RemoveAll<IAuthorizationService>();
        Services.RemoveAll<IAuthorizationPolicyProvider>();
        Services.AddAuthorization(options => Policies(options, privatePanel: true));
        Services.AddSingleton<AuthenticationStateProvider>(state);
        Services.Configure<EnfiladeOptions>(options => options.LoginPath = "welcome");
        RegisterSections(new EnfiladeBuilder(Services));

        var location = Services.GetRequiredService<NavigationManager>();
        location.NavigateTo("reader");
        var router = Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<Routes>());
        AssertAllowed();

        var draft = router.FindComponent<CascadingValue<PageDraft>>().Instance.Value!;
        draft.Model = "unsaved";
        var pending = new TaskCompletionSource<AuthenticationState>(TaskCreationOptions.RunContinuationsAsynchronously);
        await router.InvokeAsync(() => state.SetPending(pending.Task));
        router.WaitForAssertion(() => Assert.Empty(router.FindComponents<ReaderPage>()));
        pending.SetResult(await state.GetAuthenticationStateAsync());
        AssertAllowed();
        Assert.Same(draft, router.FindComponent<CascadingValue<PageDraft>>().Instance.Value);

        await router.InvokeAsync(() => state.Set("manager"));
        router.WaitForAssertion(() =>
        {
            Assert.EndsWith("/reader", location.Uri, StringComparison.Ordinal);
            Assert.Empty(router.FindAll("nav a[href='reader']"));
            Assert.Empty(router.FindComponents<ReaderPage>());
            Assert.Contains(EnfiladeText.ForbiddenHeading, router.Find("main").TextContent, StringComparison.Ordinal);
        });

        await router.InvokeAsync(() => state.Set("admin"));
        AssertAllowed();

        Assert.Null(router.FindComponent<CascadingValue<PageDraft>>().Instance.Value!.Model);

        void AssertAllowed() => router.WaitForAssertion(() =>
        {
            Assert.EndsWith("/reader", location.Uri, StringComparison.Ordinal);
            Assert.Single(router.FindAll("nav a[href='reader']"));
            Assert.Single(router.FindComponents<ReaderPage>());
        });
    }

    private sealed class ViewerState(ClaimsPrincipal viewer) : AuthenticationStateProvider
    {
        private ClaimsPrincipal _current = viewer;

        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(_current));

        public void SetPending(Task<AuthenticationState> pending) => NotifyAuthenticationStateChanged(pending);

        public void Set(string viewerName)
        {
            _current = PrincipalFor(viewerName);
            NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
        }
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

[AllowAnonymous]
[Route("/access-probe")]
public sealed class AccessProbePage : ComponentBase;

[Authorize(Policy = "reader")]
[Authorize]
[Route("/combined-reader")]
public sealed class CombinedReaderPage : ComponentBase;
