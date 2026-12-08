using JSDecryptor.Security;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace JSDecryptor.Tests;

public class InputValidatorTests
{
    [Fact]
    public void ValidateContent_AllowsJavaScriptWithEvalAndDocumentWrite()
    {
        var result = InputValidator.ValidateContent(
            "var a=1;eval('a');document.write('x');el.innerHTML='y';");

        Assert.True(result.IsValid);
        Assert.NotEmpty(result.Warnings);
    }

    [Fact]
    public void ValidateContent_AllowsGzipPayload()
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            var data = Encoding.UTF8.GetBytes("var a=1;console.log(a);");
            gzip.Write(data, 0, data.Length);
        }

        var latin1 = Encoding.Latin1.GetString(output.ToArray());
        var result = InputValidator.ValidateContent(latin1);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateContent_RejectsRealBinaryGarbage()
    {
        var garbage = new string('\0', 100) + "not a script";

        var result = InputValidator.ValidateContent(garbage);

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("http://127.0.0.1/a.js")]
    [InlineData("http://127.0.0.2/a.js")]
    [InlineData("http://localhost/a.js")]
    [InlineData("http://0.0.0.0/a.js")]
    [InlineData("http://10.0.0.5/a.js")]
    [InlineData("http://192.168.1.10/a.js")]
    [InlineData("http://169.254.169.254/latest/meta-data/")]
    [InlineData("http://100.64.0.1/a.js")]
    [InlineData("http://[::1]/a.js")]
    [InlineData("http://[fe80::1]/a.js")]
    [InlineData("http://[fc00::1]/a.js")]
    [InlineData("http://[::ffff:192.168.0.1]/a.js")]
    public void ValidateUrl_RejectsLocalAndPrivateTargets(string url)
    {
        var result = InputValidator.ValidateUrl(url);

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("https://1.1.1.1/a.js")]
    [InlineData("https://8.8.8.8/a.js")]
    [InlineData("https://example.com/a.js")]
    public void ValidateUrl_AllowsPublicTargets(string url)
    {
        var result = InputValidator.ValidateUrl(url);

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    [Fact]
    public async Task ValidateUrlAsync_RejectsDomainResolvingToPrivateAddress()
    {
        var result = await InputValidator.ValidateUrlAsync(
            "https://internal.example/a.js",
            (_, _) => Task.FromResult(new[] { IPAddress.Parse("10.1.2.3") }));

        Assert.False(result.IsValid);
        Assert.Contains("内部", string.Join("; ", result.Errors));
    }

    [Fact]
    public async Task ValidateUrlAsync_RejectsDomainResolvingToIpv6Loopback()
    {
        var result = await InputValidator.ValidateUrlAsync(
            "https://internal.example/a.js",
            (_, _) => Task.FromResult(new[] { IPAddress.IPv6Loopback }));

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task ValidateUrlAsync_AllowsDomainResolvingToPublicAddress()
    {
        var result = await InputValidator.ValidateUrlAsync(
            "https://public.example/a.js",
            (_, _) => Task.FromResult(new[] { IPAddress.Parse("8.8.8.8") }));

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    [Fact]
    public async Task ValidateUrlAsync_DnsFailureWarnsButAllows()
    {
        var result = await InputValidator.ValidateUrlAsync(
            "https://offline.example/a.js",
            (_, _) => throw new SocketException((int)SocketError.HostNotFound));

        // 解析失败时请求本身也发不出去，放行并留下警告，避免离线环境全部误杀。
        Assert.True(result.IsValid);
        Assert.NotEmpty(result.Warnings);
    }

    [Fact]
    public void ValidateFilePath_AllowsDoubleDotInsideFileName()
    {
        var path = Path.Combine(AppContext.BaseDirectory, $"a..b_{Guid.NewGuid():N}.js");
        File.WriteAllText(path, "var a=1;");

        try
        {
            var result = InputValidator.ValidateFilePath(path);

            Assert.True(result.IsValid, string.Join("; ", result.Errors));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ValidateFilePath_RejectsParentDirectorySegment()
    {
        var result = InputValidator.ValidateFilePath(Path.Combine("..", "escape.js"));

        Assert.False(result.IsValid);
    }
}
