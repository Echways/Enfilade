using Enfilade.Account;

namespace Enfilade.Tests;

public class BillingDestinationTests
{
    private static readonly Uri Application = new("http://localhost:5000/panel/");
    private static readonly Uri[] Origins = [new("https://billing.example/"), new("https://billing.example:444/")];

    [Theory]
    [InlineData("billing/session?return=%2Fpanel%2F", "http://localhost:5000/panel/billing/session?return=%2Fpanel%2F")]
    [InlineData("https://BILLING.example:443/session", "https://billing.example/session")]
    [InlineData("https://billing.example:444/session", "https://billing.example:444/session")]
    public void Allows_base_relative_and_trusted_provider_destinations(string destination, string expected)
    {
        Assert.True(BillingDestination.TryResolve(new Uri(destination, UriKind.RelativeOrAbsolute), Application, Origins, out var resolved));
        Assert.Equal(expected, resolved.AbsoluteUri);
    }

    [Theory]
    [InlineData("http://billing.example/session")]
    [InlineData("https://billing.example:445/session")]
    [InlineData("https://billing.example.other/session")]
    [InlineData("https://user@billing.example/session")]
    [InlineData("//billing.example/session")]
    [InlineData("/panel/billing")]
    [InlineData("../billing")]
    [InlineData("billing/%2e%2e/session")]
    [InlineData("billing%2fsession")]
    [InlineData("billing%255csession")]
    [InlineData("billing\\session")]
    public void Rejects_untrusted_or_ambiguous_destinations(string destination)
    {
        Assert.False(BillingDestination.TryResolve(new Uri(destination, UriKind.RelativeOrAbsolute), Application, Origins, out var resolved));
        Assert.Null(resolved);
    }

    [Theory]
    [InlineData("session", "http://localhost:5000/panel/session")]
    [InlineData("a/b?next=%2F", "http://localhost:5000/panel/a/b?next=%2F")]
    [InlineData("?return=%2F", "http://localhost:5000/panel/?return=%2F")]
    public void Resolves_relative_references_without_provider_origins(string value, string expected)
    {
        var destination = new Uri(value, UriKind.Relative);
        Assert.True(BillingDestination.TryResolve(destination, Application, [], out var resolved));
        Assert.Equal(expected, resolved.AbsoluteUri);
    }

    [Theory]
    [InlineData("")]
    [InlineData("./session")]
    [InlineData("a/../session")]
    [InlineData("a/%2e/session")]
    [InlineData("a/%5C/session")]
    [InlineData("a/%2541/session")]
    [InlineData("a/%252e%252e/session")]
    [InlineData("bad path")]
    public void Rejects_unsupported_relative_references(string value)
    {
        Assert.False(BillingDestination.TryResolve(new Uri(value, UriKind.Relative), Application, [], out var resolved));
        Assert.Null(resolved);
    }

    [Theory]
    [InlineData("panel/")]
    [InlineData("ftp://app.example/panel/")]
    [InlineData("https://app.example/panel")]
    [InlineData("https://app.example/panel/?q=1")]
    [InlineData("https://app.example/panel/#section")]
    [InlineData("https://user@app.example/panel/")]
    public void Invalid_base_rejects_both_kinds_of_destination(string value)
    {
        var root = new Uri(value, UriKind.RelativeOrAbsolute);
        Assert.False(BillingDestination.TryResolve(new Uri("session", UriKind.Relative), root, Origins, out var local));
        Assert.False(BillingDestination.TryResolve(new Uri("https://billing.example/session"), root, Origins, out var external));
        Assert.Null(local);
        Assert.Null(external);
    }

    [Theory]
    [InlineData("https://billing.example/", "https://BILLING.example:443/a", true)]
    [InlineData("https://billing.example:443/", "https://billing.example/a", true)]
    [InlineData("https://billing.example:444/", "https://billing.example/a", false)]
    [InlineData("https://billing.example/", "https://billing.example:444/a", false)]
    [InlineData("https://billing.example/path/", "https://billing.example/a", false)]
    [InlineData("https://billing.example/?q=1", "https://billing.example/a", false)]
    [InlineData("https://billing.example/#x", "https://billing.example/a", false)]
    [InlineData("https://user@billing.example/", "https://billing.example/a", false)]
    [InlineData("http://billing.example/", "https://billing.example/a", false)]
    [InlineData("billing/", "https://billing.example/a", false)]
    public void Matches_only_valid_origins_and_effective_ports(string origin, string value, bool allowed)
    {
        var destination = new Uri(value);
        var trusted = new Uri(origin, UriKind.RelativeOrAbsolute);
        Assert.Equal(allowed, BillingDestination.TryResolve(destination, Application, [trusted], out var resolved));
        if (allowed)
            Assert.Equal(destination, resolved);
        else
            Assert.Null(resolved);
    }
}
