using System.Net;

namespace Enfilade.Tests;

public class GitHubVersionUpdatesTests
{
    [Theory]
    [InlineData("0.3.9", "v0.3.10", "0.3.10")]
    [InlineData("0.3.10-rc.1+sha", "v0.3.10", "0.3.10")]
    [InlineData("0.3.10+sha", "v0.3.10", null)]
    [InlineData("0.4.0", "v0.3.10", null)]
    public async Task Compares_the_current_version_with_the_latest_stable_release(string current, string tag, string? expected)
    {
        using var http = new HttpClient(new GitHubResponse(HttpStatusCode.OK, $$"""{"tag_name":"{{tag}}"}"""));
        var updates = new GitHubVersionUpdates(http, "Echways/Enfilade");

        var update = await updates.CheckAsync(current, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(expected, update?.Version);
        if (expected is not null)
            Assert.Equal($"https://github.com/Echways/Enfilade/releases/tag/{tag}", update?.ReleaseNotes.AbsoluteUri);
    }

    [Fact]
    public async Task A_rate_limit_is_reported_as_a_failed_check()
    {
        using var http = new HttpClient(new GitHubResponse(HttpStatusCode.Forbidden, "{}"));
        var updates = new GitHubVersionUpdates(http, "Echways/Enfilade");

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            updates.CheckAsync("0.3.5", Xunit.TestContext.Current.CancellationToken));
    }

    private sealed class GitHubResponse(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("https://api.github.com/repos/Echways/Enfilade/releases/latest", request.RequestUri?.AbsoluteUri);
            Assert.NotEmpty(request.Headers.UserAgent);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
