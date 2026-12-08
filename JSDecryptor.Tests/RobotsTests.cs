using System.Net;
using JSDecryptor.Network;
using Xunit;

namespace JSDecryptor.Tests;

public class RobotsTests
{
    [Fact]
    public void Parse_DisallowBlocksPrefixButAllowLongerWins()
    {
        var rules = RobotsRules.Parse("""
            User-agent: *
            Disallow: /private
            Allow: /private/ok
            """);

        Assert.False(rules.IsAllowed("/private/x"));
        Assert.True(rules.IsAllowed("/private/ok/x"));
        Assert.True(rules.IsAllowed("/public/x"));
    }

    [Fact]
    public void Parse_SupportsWildcardAndEndAnchor()
    {
        var rules = RobotsRules.Parse("""
            User-agent: *
            Disallow: /tmp*/x$
            """);

        Assert.False(rules.IsAllowed("/tmp123/x"));
        Assert.True(rules.IsAllowed("/tmp123/x/y"));
        Assert.True(rules.IsAllowed("/tmp123/x?y=1"));
        Assert.True(rules.IsAllowed("/tmp123/y"));
    }

    [Fact]
    public void Parse_SpecificUserAgentTakesPrecedenceOverStar()
    {
        var content = """
            User-agent: Googlebot
            Disallow: /

            User-agent: *
            Allow: /
            """;

        Assert.False(RobotsRules.Parse(content, "Googlebot").IsAllowed("/anything"));
        Assert.True(RobotsRules.Parse(content, "JSDecryptor").IsAllowed("/anything"));
    }

    [Fact]
    public void Parse_EmptyDisallowAllowsEverything()
    {
        var rules = RobotsRules.Parse("""
            User-agent: *
            Disallow:
            """);

        Assert.True(rules.IsAllowed("/anything"));
    }

    [Fact]
    public async Task IsAllowedAsync_UsesCachedRobotsAndBlocksDisallowedPath()
    {
        RobotsPolicy.ClearCache();
        var requests = 0;

        using var handler = new StubHandler(request =>
        {
            requests++;
            Assert.EndsWith("/robots.txt", request.RequestUri!.AbsolutePath);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("User-agent: *\nDisallow: /private\n")
            };
        });
        using var client = new HttpClient(handler);

        Assert.False(await RobotsPolicy.IsAllowedAsync(client, new Uri("https://example.com/private/a.js")));
        Assert.True(await RobotsPolicy.IsAllowedAsync(client, new Uri("https://example.com/public/a.js")));
        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task IsAllowedAsync_MissingRobotsAllowsEverything()
    {
        RobotsPolicy.ClearCache();

        using var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var client = new HttpClient(handler);

        Assert.True(await RobotsPolicy.IsAllowedAsync(client, new Uri("https://example.com/anything")));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(responder(request));
        }
    }
}
