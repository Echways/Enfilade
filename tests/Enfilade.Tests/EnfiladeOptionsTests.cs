using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Enfilade.Tests;

public class EnfiladeOptionsTests
{
    [Fact]
    public void Options_come_from_the_enfilade_section()
    {
        var options = Resolve(new Dictionary<string, string?>
        {
            ["Enfilade:Brand"] = "orders",
            ["Enfilade:LoginPath"] = "login",
            ["Enfilade:Languages:0"] = "en",
            ["Enfilade:Languages:1"] = "ru",
            ["Enfilade:AutoRefreshInterval"] = "00:01:00",
        });

        Assert.Equal("orders", options.Brand);
        Assert.Equal("login", options.LoginPath);
        Assert.Equal(["en", "ru"], options.Languages);
        Assert.Equal(TimeSpan.FromMinutes(1), options.AutoRefreshInterval);
    }

    [Fact]
    public void Code_overrides_configuration()
    {
        var options = Resolve(new Dictionary<string, string?> { ["Enfilade:Brand"] = "orders" }, shell => shell.Brand = "billing");

        Assert.Equal("billing", options.Brand);
    }

    [Fact]
    public void Invalid_default_language_fails_without_a_language_list()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Resolve([], shell => shell.Language = "not/a/culture"));

        Assert.Contains("Enfilade: Language ", error.Message);
    }

    [Fact]
    public void Invalid_additional_language_reports_its_index()
    {
        var error = Assert.Throws<OptionsValidationException>(() =>
            Resolve([], shell => shell.Languages = ["en", "not/a/culture"]));

        Assert.Contains("Languages[1]", error.Message);
    }

    [Fact]
    public void Language_names_are_canonical_and_duplicates_keep_the_first_position()
    {
        var options = Resolve([], shell =>
        {
            shell.Language = "ru-ru";
            shell.Languages = ["EN", "ru-RU", "en", "RU-ru"];
        });

        Assert.Equal("ru-RU", options.Language);
        Assert.Equal(["en", "ru-RU"], options.Languages);
    }

    [Fact]
    public void Default_language_must_be_offered()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Resolve([], shell =>
        {
            shell.Language = "de";
            shell.Languages = ["en", "ru"];
        }));

        Assert.Contains("Language", error.Message);
    }

    [Fact]
    public void Auto_refresh_must_tick()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Resolve([], shell => shell.AutoRefreshInterval = TimeSpan.Zero));

        Assert.Contains(nameof(EnfiladeOptions.AutoRefreshInterval), error.Message);
    }

    [Fact]
    public void Unknown_time_zone_fails_at_startup()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Resolve([], shell => shell.TimeZone = "Mars/Olympus"));

        Assert.Contains(nameof(EnfiladeOptions.TimeZone), error.Message);
    }

    [Theory]
    [InlineData("blue")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#GG0000")]
    [InlineData("#0A7F5A\n")]
    public void Accent_must_be_a_color(string accent)
    {
        var error = Assert.Throws<OptionsValidationException>(() => Resolve([], shell => shell.Accent = accent));

        Assert.Contains(nameof(EnfiladeOptions.Accent), error.Message);
    }

    [Fact]
    public void Appearance_and_accent_come_from_configuration()
    {
        var options = Resolve(new Dictionary<string, string?> { ["Enfilade:Appearance"] = "System", ["Enfilade:Accent"] = "#0A7F5A" });

        Assert.Equal(Appearance.System, options.Appearance);
        Assert.Equal("#0A7F5A", options.Accent);
    }

    private static EnfiladeOptions Resolve(Dictionary<string, string?> settings, Action<EnfiladeOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        services.AddEnfilade(configure);
        return services.BuildServiceProvider().GetRequiredService<IOptions<EnfiladeOptions>>().Value;
    }
}
