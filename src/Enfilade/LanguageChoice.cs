using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Options;

namespace Enfilade;

internal static class LanguageChoice
{
    private static readonly TimeSpan Remembered = TimeSpan.FromDays(365);

    public static string[] Spoken(EnfiladeOptions options) =>
        options.Languages.Count == 0 ? [options.Language] : [.. options.Languages];

    public static CultureInfo? Next(EnfiladeOptions options)
    {
        var spoken = Spoken(options);
        if (spoken.Length < 2)
            return null;

        var current = Array.FindIndex(spoken, name => StringComparer.OrdinalIgnoreCase.Equals(name, CultureInfo.CurrentUICulture.Name));
        return CultureInfo.GetCultureInfo(spoken[(current + 1) % spoken.Length]);
    }

    public static string Title(CultureInfo culture) => Words.Sentence(culture.NativeName);

    public static string Path(NavigationManager navigation, CultureInfo culture) =>
        $"language/{Uri.EscapeDataString(culture.Name)}?back={Uri.EscapeDataString(navigation.ToBaseRelativePath(navigation.Uri))}";

    internal static IResult Choose(HttpContext context, string culture, string? back, IOptions<EnfiladeOptions> options)
    {
        var canonical = Array.Find(Spoken(options.Value), name => StringComparer.OrdinalIgnoreCase.Equals(name, culture));
        if (canonical is null)
            return Results.NotFound();

        var home = context.Request.PathBase + "/";
        var cookiePath = context.Request.PathBase.HasValue ? context.Request.PathBase.Value! : "/";
        context.Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(canonical)),
            new CookieOptions { Path = cookiePath, MaxAge = Remembered, HttpOnly = true, IsEssential = true, SameSite = SameSiteMode.Lax });
        return Results.LocalRedirect(home + back?.TrimStart('/', '\\'));
    }
}
