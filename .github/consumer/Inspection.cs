using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using Microsoft.AspNetCore.Antiforgery;

internal static class Inspection
{
    internal static void MapChecks(this WebApplication app)
    {
        app.MapGet("/__token", (HttpContext http, IAntiforgery antiforgery) =>
            Results.Text(antiforgery.GetAndStoreTokens(http).RequestToken!));
        app.MapGet("/__text", () => new
        {
            culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            panel = Pairs("Enfilade", "EnfiladeText"),
            account = Pairs("Enfilade.Account", "AccountText")
        });
    }

    private static string[][] Pairs(string assembly, string resource)
    {
        var manager = new ResourceManager($"{assembly}.{resource}", Assembly.Load(assembly));
        var russian = manager.GetResourceSet(CultureInfo.GetCultureInfo("ru"), true, false)
            ?? throw new InvalidOperationException($"Missing ru resources for {assembly}");
        var pairs = new List<string[]>();
        foreach (DictionaryEntry item in russian)
        {
            var en = manager.GetString((string)item.Key, CultureInfo.InvariantCulture);
            if (item.Value is string ru && !string.IsNullOrWhiteSpace(en) &&
                !string.IsNullOrWhiteSpace(ru) && en != ru)
                pairs.Add([en, ru]);
        }
        return pairs.ToArray();
    }
}
