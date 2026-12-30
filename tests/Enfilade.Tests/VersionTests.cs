using System.Net;
using System.Reflection;
using Enfilade.Layout;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Enfilade.Tests;

public class VersionTests : PanelContext
{
    [Theory]
    [InlineData(null)]
    [InlineData("1.2.3-rc.1")]
    public void The_layout_shows_the_configured_version_or_the_library_version(string? version)
    {
        ConfigureVersion(version, showVersion: true);
        var expected = version ?? typeof(MainLayout).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

        var layout = Render<MainLayout>();

        Assert.EndsWith(expected, layout.Find(".version").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void The_layout_hides_a_configured_version_when_disabled()
    {
        ConfigureVersion("1.2.3", showVersion: false);

        var layout = Render<MainLayout>();

        Assert.Empty(layout.FindAll(".version"));
    }

    [Fact]
    public void The_layout_checks_the_host_source_only_after_clicking()
    {
        ConfigureVersion("1.2.3", showVersion: true);
        var source = new TestUpdates();
        Services.AddSingleton<IVersionUpdates>(source);
        var layout = Render<MainLayout>();

        Assert.Null(source.CheckedVersion);
        layout.Find("button.version").Click();

        layout.WaitForAssertion(() =>
        {
            Assert.Equal("1.2.3", source.CheckedVersion);
            Assert.Contains(Words.Format(EnfiladeText.UpdateAvailable, "2.0.0"), layout.Find("[role=status]").TextContent, StringComparison.Ordinal);
        });
        Assert.False(source.Installed);
        layout.Find(".confirm-foot .pigment").Click();

        layout.WaitForAssertion(() => Assert.True(source.Installed));
    }

    [Fact]
    public void The_dialog_reports_a_missing_GitHub_release_as_a_failed_check() =>
        AssertGitHubStatus(HttpStatusCode.NotFound, "{}", EnfiladeText.UpdateCheckFailed);

    [Fact]
    public void The_dialog_reports_a_matching_GitHub_release_as_up_to_date() =>
        AssertGitHubStatus(HttpStatusCode.OK, """{"tag_name":"v1.2.3"}""", EnfiladeText.UpToDate);

    [Fact]
    public void The_dialog_reports_a_newer_GitHub_release_as_available() =>
        AssertGitHubStatus(HttpStatusCode.OK, """{"tag_name":"v1.2.4"}""",
            Words.Format(EnfiladeText.UpdateAvailable, "1.2.4"));

    private void AssertGitHubStatus(HttpStatusCode status, string body, string expected)
    {
        ConfigureVersion("1.2.3", showVersion: true);
        using var http = new HttpClient(new GitHubVersionUpdatesTests.GitHubResponse(status, body));
        Services.AddSingleton<IVersionUpdates>(new GitHubVersionUpdates(http, "Echways/Enfilade"));
        var layout = Render<MainLayout>();

        layout.Find("button.version").Click();

        layout.WaitForAssertion(() =>
            Assert.Equal(expected, layout.Find("[role=status]").TextContent.Trim()));
    }

    [Fact]
    public void A_custom_version_without_a_source_is_plain_text()
    {
        ConfigureVersion("1.2.3", showVersion: true);

        var layout = Render<MainLayout>();

        Assert.Equal("span", layout.Find(".version").LocalName);
    }

    private sealed class TestUpdates : IVersionUpdates
    {
        internal string? CheckedVersion { get; private set; }

        internal bool Installed { get; private set; }

        public Task<VersionUpdate?> CheckAsync(string currentVersion, CancellationToken cancellationToken)
        {
            CheckedVersion = currentVersion;
            return Task.FromResult<VersionUpdate?>(new VersionUpdate("2.0.0", new Uri("https://example.com/releases"), _ =>
            {
                Installed = true;
                return Task.CompletedTask;
            }));
        }
    }

    private void ConfigureVersion(string? version, bool showVersion)
    {
        AddAuthorization();
        var settings = new Dictionary<string, string?> { ["Enfilade:ShowVersion"] = showVersion.ToString() };
        if (version is not null)
            settings["Enfilade:Version"] = version;
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
    }
}
