using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Enfilade;

public sealed partial class EnfiladeOptions
{
    public string Brand { get; set; } = "Enfilade";

    public bool ShowVersion { get; set; } = true;

    public string? Version { get; set; }

    public bool CheckForUpdates { get; set; } = true;

    public string? Favicon { get; set; }

    public string Language { get; set; } = "en";

    public IList<string> Languages { get; set; } = [];

    public bool ConfigureRequestLocalization { get; set; } = true;

    public string? LoginPath { get; set; }

    public string? SignOutPath { get; set; }

    public string? TimeZone { get; set; }

    public Appearance Appearance { get; set; }

    public string? Accent { get; set; }

    public TimeSpan AutoRefreshInterval { get; set; } = TimeSpan.FromSeconds(30);

    public IList<string> Stylesheets { get; } = [];

    public IList<NavEntry> Navigation { get; } = [];

    public IList<AccountLink> AccountLinks { get; } = [];

    public ISet<Assembly> Assemblies { get; } = new HashSet<Assembly>();

    internal List<(string Name, string Version)> ComponentVersions { get; } = [];

    internal static void NormalizeLanguages(EnfiladeOptions options)
    {
        options.Language = Canonical(options.Language, nameof(Language));
        if (options.Languages is null)
            throw Invalid(nameof(Languages));

        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < options.Languages.Count; index++)
        {
            var name = Canonical(options.Languages[index], $"{nameof(Languages)}[{index}]");
            if (seen.Add(name))
                names.Add(name);
        }
        options.Languages = names;

        static string Canonical(string? value, string key)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw Invalid(key);

            try
            {
                var name = CultureInfo.GetCultureInfo(value).Name;
                return name.Length == 0 ? throw Invalid(key) : name;
            }
            catch (CultureNotFoundException)
            {
                throw Invalid(key);
            }
        }

        static OptionsValidationException Invalid(string key) =>
            new(Options.DefaultName, typeof(EnfiladeOptions), [$"Enfilade: {key} must name a supported culture."]);
    }

    internal static bool SpeaksItsLanguage(EnfiladeOptions options) =>
        options.Languages.Count == 0 || options.Languages.Contains(options.Language, StringComparer.OrdinalIgnoreCase);

    internal static bool KnowsItsTimeZone(EnfiladeOptions options) =>
        options.TimeZone is null || TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZone, out _);

    internal static bool HasAColorAccent(EnfiladeOptions options) => options.Accent is null || Color().IsMatch(options.Accent);

    internal static bool RefreshesAtAll(EnfiladeOptions options) => AutoRefreshPolicy.Supported(options.AutoRefreshInterval);

    internal Assembly[] AdditionalAssemblies =>
        [.. Assemblies.Where(assembly => assembly != typeof(EnfiladeOptions).Assembly)];

    internal Section? SectionOf(Type page) => Navigation.OfType<Section>().FirstOrDefault(section => section.Page == page);

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex Color();
}
