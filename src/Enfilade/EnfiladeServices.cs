using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MudBlazor.Services;
using Enfilade.Layout;

namespace Enfilade;

public static class EnfiladeServices
{
    public const string ConfigurationSection = "Enfilade";

    public static EnfiladeBuilder AddEnfilade(this IServiceCollection services, Action<EnfiladeOptions>? configure = null)
    {
        var options = services.AddOptions<EnfiladeOptions>()
            .BindConfiguration(ConfigurationSection)
            .PostConfigure(EnfiladeOptions.NormalizeLanguages)
            .Validate(EnfiladeOptions.SpeaksItsLanguage, "Enfilade: Language must be one of Languages")
            .Validate(EnfiladeOptions.RefreshesAtAll, "Enfilade: AutoRefreshInterval is outside the supported timer range")
            .Validate(EnfiladeOptions.KnowsItsTimeZone, "Enfilade: TimeZone must be a known time zone id")
            .Validate(EnfiladeOptions.HasAColorAccent, "Enfilade: Accent must be a #RRGGBB color")
            .ValidateOnStart();
        if (configure is not null)
            options.Configure(configure);

        services.AddHttpClient(nameof(GitHubVersionUpdates), client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();
        services.AddRazorComponents().AddInteractiveServerComponents();
        services.AddMudServices(mud =>
        {
            mud.SnackbarConfiguration.PositionClass = MudBlazor.Defaults.Classes.Position.BottomLeft;
            mud.SnackbarConfiguration.HideIcon = true;
            mud.SnackbarConfiguration.ShowCloseIcon = false;
            mud.SnackbarConfiguration.ShowTransitionDuration = 160;
            mud.SnackbarConfiguration.HideTransitionDuration = 160;
        });
        services.AddScoped<Clipboard>();
        services.AddScoped<CurrentPage>();
        services.AddScoped<ViewerTime>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ErrorMessages>();
        services.AddScoped<Act>();
        services.AddOptions<RequestLocalizationOptions>().Configure<IOptions<EnfiladeOptions>>((localization, shell) =>
        {
            if (!shell.Value.ConfigureRequestLocalization)
                return;

            var spoken = LanguageChoice.Spoken(shell.Value);
            localization.SetDefaultCulture(shell.Value.Language)
                .AddSupportedCultures(spoken)
                .AddSupportedUICultures(spoken);
            localization.RequestCultureProviders = [new CookieRequestCultureProvider()];
        });
        return new EnfiladeBuilder(services);
    }

    public static IServiceCollection ShowMessageOf<TException>(this IServiceCollection services, Func<TException, string?> message)
        where TException : Exception
    {
        ArgumentNullException.ThrowIfNull(message);
        services.AddSingleton<IErrorMessage>(new ErrorMessage<TException>(message));
        return services;
    }

    public static RazorComponentsEndpointConventionBuilder MapEnfilade(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<EnfiladeOptions>>().Value;
        if (options.ConfigureRequestLocalization)
            app.UseRequestLocalization();
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapGet("/language/{culture}", LanguageChoice.Choose);
        var panel = app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode()
            .AddAdditionalAssemblies(options.AdditionalAssemblies);
        if (options.LoginPath is not null)
        {
            panel.Add(endpoint =>
            {
                if (endpoint.Metadata.OfType<ComponentTypeMetadata>().Any())
                    endpoint.Metadata.Add(SectionAccess.PanelAuthorization);
            });
        }

        return panel;
    }
}
