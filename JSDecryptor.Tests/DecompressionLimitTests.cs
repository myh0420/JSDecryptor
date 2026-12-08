using JSDecryptor.Crypto;
using JSDecryptor.Decompression;
using JSDecryptor.Utils;
using System.IO.Compression;
using System.Text;

namespace JSDecryptor.Tests;

public class DecompressionLimitTests
{
    // 1MB 的重复内容压缩后只有几 KB，正好用来验证“解压后超限”而不是“输入过大”。
    private static readonly byte[] LargePayload = Enumerable.Repeat((byte)'A', 2 * 1024 * 1024).ToArray();
    private const long Limit = 1024 * 1024;

    [Fact]
    public void GZipDecompressor_ExceedingLimit_Throws()
    {
        var compressed = CompressGZip(LargePayload);
        var decompressor = new GZipDecompressor();

        var ex = Assert.Throws<DecompressionLimitExceededException>(
            () => decompressor.Decompress(compressed, Limit));

        Assert.Contains("上限", ex.Message);
    }

    [Fact]
    public void DeflateDecompressor_ExceedingLimit_Throws()
    {
        var compressed = CompressRawDeflate(LargePayload);
        var decompressor = new DeflateDecompressor();

        Assert.Throws<DecompressionLimitExceededException>(
            () => decompressor.Decompress(compressed, Limit));
    }

    [Fact]
    public void DecryptionService_GZipExceedingLimit_ThrowsLimitException()
    {
        var compressed = CompressGZip(LargePayload);
        var latin1 = Encoding.Latin1.GetString(compressed);

        Assert.Throws<DecompressionLimitExceededException>(
            () => DecryptionService.DecompressGZip(latin1, Limit));
    }

    [Fact]
    public void DecryptionService_WithinLimit_StillDecompresses()
    {
        var compressed = CompressGZip(Encoding.UTF8.GetBytes("var a=1;"));
        var latin1 = Encoding.Latin1.GetString(compressed);

        Assert.Equal("var a=1;", DecryptionService.DecompressGZip(latin1, Limit));
    }

    [Fact]
    public async Task ReadScriptAsync_FileLargerThanLimit_ThrowsBeforeReading()
    {
        var path = Path.Combine(AppContext.BaseDirectory, $"limit_{Guid.NewGuid():N}.js");

        try
        {
            await File.WriteAllBytesAsync(path, new byte[4096]);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => FileHelper.ReadScriptAsync(path, maxBytes: 1024));

            Assert.Contains("超过上限", ex.Message);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    private static byte[] CompressGZip(byte[] data)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(data, 0, data.Length);
        return output.ToArray();
    }

    private static byte[] CompressRawDeflate(byte[] data)
    {
        using var output = new MemoryStream();
        using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
            deflate.Write(data, 0, data.Length);
        return output.ToArray();
    }
}
