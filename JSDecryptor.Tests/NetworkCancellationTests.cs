using JSDecryptor.Models;
using JSDecryptor.Network;

namespace JSDecryptor.Tests;

public class NetworkCancellationTests
{
    [Fact]
    public async Task CollectFromUrlAsync_PreCancelled_Throws()
    {
        using var collector = new ResourceCollector(new RequestConfig { RespectRobotsTxt = false });
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => collector.CollectFromUrlAsync("https://example.com", cts.Token));
    }

    [Fact]
    public async Task DeepCollectAsync_PreCancelled_Throws()
    {
        using var collector = new AdvancedResourceCollector();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => collector.DeepCollectAsync("https://example.com", 2, cts.Token));
    }
}
