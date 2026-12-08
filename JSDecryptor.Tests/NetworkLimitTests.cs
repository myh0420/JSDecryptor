using JSDecryptor.Models;
using JSDecryptor.Network;
using System.Net;
using Xunit;

namespace JSDecryptor.Tests;

public class NetworkLimitTests
{
    [Fact]
    public async Task ReadLimitedBytes_UnderLimit_ReturnsWholeBody()
    {
        var payload = new byte[] { 1, 2, 3, 4, 5 };
        using var content = new ByteArrayContent(payload);

        var bytes = await ResourceCollector.ReadLimitedBytesAsync(content, 1024, "https://example.com/a.js");

        Assert.Equal(payload, bytes);
    }

    [Fact]
    public async Task ReadLimitedBytes_OverLimit_ThrowsInsteadOfBufferingEverything()
    {
        using var content = new ByteArrayContent(new byte[4096]);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ResourceCollector.ReadLimitedBytesAsync(content, 1024, "https://example.com/big.js"));
    }

    [Fact]
    public async Task SendWithRedirects_BlocksRedirectToLoopback()
    {
        using var handler = new StubHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Found);
            response.Headers.Location = new Uri("http://127.0.0.1/admin");
            return response;
        });
        using var client = new HttpClient(handler);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ResourceCollector.SendWithRedirectsAsync(client, new RequestConfig(), "https://example.com/start"));
    }

    [Fact]
    public async Task SendWithRedirects_FollowsPublicRedirect()
    {
        var calls = 0;
        using var handler = new StubHandler(_ =>
        {
            calls++;
            if (calls == 1)
            {
                var redirect = new HttpResponseMessage(HttpStatusCode.Found);
                redirect.Headers.Location = new Uri("https://example.com/final");
                return redirect;
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("ok")
            };
        });
        using var client = new HttpClient(handler);

        using var response = await ResourceCollector.SendWithRedirectsAsync(
            client, new RequestConfig(), "https://example.com/start");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task CollectFromUrl_RejectsLoopbackBeforeRequest()
    {
        var collector = new ResourceCollector();

        var result = await collector.CollectFromUrlAsync("http://127.0.0.2/a.js");

        Assert.False(result.Success);
        Assert.Contains("URL验证失败", result.ErrorMessage);
    }

    [Fact]
    public async Task SafeHandler_RejectsLoopbackAtConnectTime()
    {
        var handler = SafeHttpClientFactory.CreateHandler();
        using var client = new HttpClient(handler);

        // 不依赖任何监听端口：ConnectCallback 在建立 TCP 连接前就会拒绝环回地址。
        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetAsync("http://127.0.0.2:9/a.js"));

        Assert.Contains("内部地址", ex.Message);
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
