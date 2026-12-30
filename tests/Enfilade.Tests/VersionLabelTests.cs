using Enfilade.Layout;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Enfilade.Tests;

public class VersionLabelTests : PanelContext
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Component_versions_and_update_checks_are_independent(bool components, bool check)
    {
        var updates = new Updates();
        Services.AddSingleton<IVersionUpdates>(updates);
        Services.Configure<EnfiladeOptions>(options =>
        {
            options.Version = "3.0";
            options.CheckForUpdates = check;
        });
        if (components)
            new EnfiladeBuilder(Services).AddComponentVersion("Orders", "2.0").AddComponentVersion("Billing", "1.0-beta");

        var provider = Render<MudDialogProvider>();
        var label = Render<VersionLabel>();
        Assert.Contains("3.0", label.Find(".version").TextContent);
        if (!components && !check)
        {
            Assert.Empty(label.FindAll("button"));
            return;
        }

        label.Find("button").Click();
        provider.WaitForAssertion(() => Assert.NotEmpty(provider.FindAll(".confirm-foot")));
        if (components)
        {
            Assert.Equal([EnfiladeText.Panel, "Orders", "Billing"], provider.FindAll("dt").Select(element => element.TextContent));
            Assert.Equal(["3.0", "2.0", "1.0-beta"], provider.FindAll("dd").Select(element => element.TextContent));
        }
        else
            Assert.Empty(provider.FindAll("dl"));

        Assert.Equal(check, provider.FindAll("[role=status]").Count > 0);
        Assert.Equal(check ? "3.0" : null, updates.CheckedVersion);
        provider.Find(".confirm-foot button").Click();
    }

    private sealed class Updates : IVersionUpdates
    {
        public string? CheckedVersion { get; private set; }

        public Task<VersionUpdate?> CheckAsync(string currentVersion, CancellationToken cancellationToken)
        {
            CheckedVersion = currentVersion;
            return Task.FromResult<VersionUpdate?>(null);
        }
    }
}
