using System.Collections.Concurrent;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Enfilade;

public sealed partial class EnfiladeOptions
{
    private readonly ConcurrentDictionary<Type, bool> _guarded = new();

    private Assembly[]? _additionalAssemblies;

    public string Brand { get; set; } = "Enfilade";

    public bool ShowVersion { get; set; } = true;

    public string? Version { get; set; }

    public bool CheckForUpdates { get; set; } = true;

    public string? Favicon { get; set; }

    public string Language { get; set; } = "en";

    public IList<string> Languages { get; set; } = [];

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

    internal static bool SpeaksItsLanguage(EnfiladeOptions options) =>
        options.Languages.Count == 0 || options.Languages.Contains(options.Language, StringComparer.Ordinal);

    internal static bool KnowsItsTimeZone(EnfiladeOptions options) =>
        options.TimeZone is null || TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZone, out _);

    internal static bool HasAColorAccent(EnfiladeOptions options) => options.Accent is null || Color().IsMatch(options.Accent);

    internal static bool RefreshesAtAll(EnfiladeOptions options) => options.AutoRefreshInterval > TimeSpan.Zero;

    internal Assembly[] AdditionalAssemblies =>
        _additionalAssemblies ??= [.. Assemblies.Where(assembly => assembly != typeof(EnfiladeOptions).Assembly)];

    internal bool Guards(Type page) => LoginPath is not null && _guarded.GetOrAdd(page, static page => !Section.AllowsAnonymous(page));

    internal Section? SectionOf(Type page) => Navigation.OfType<Section>().FirstOrDefault(section => section.Page == page);

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex Color();
}
