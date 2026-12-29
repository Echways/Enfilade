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
}
