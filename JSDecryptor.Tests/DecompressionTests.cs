using JSDecryptor.Crypto;
using System.IO.Compression;
using System.Text;

namespace JSDecryptor.Tests;

public class DecompressionTests
{
    private const string Expected = "var a=1;console.log(a);";

    [Fact]
    public void DecompressGZip_BinaryPayload_RestoresText()
    {
        var compressed = CompressGZip(Encoding.UTF8.GetBytes(Expected));
        var latin1 = Encoding.Latin1.GetString(compressed);

        Assert.Equal(Expected, DecryptionService.DecompressGZip(latin1));
    }

    [Fact]
    public void DecompressDeflate_ZlibPayload_RestoresText()
    {
        var compressed = CompressZlib(Encoding.UTF8.GetBytes(Expected));
        var latin1 = Encoding.Latin1.GetString(compressed);

        Assert.Equal(Expected, DecryptionService.DecompressDeflate(latin1));
    }

    [Fact]
    public void DecompressDeflate_RawPayload_RestoresText()
    {
        var compressed = CompressRawDeflate(Encoding.UTF8.GetBytes(Expected));
        var latin1 = Encoding.Latin1.GetString(compressed);

        Assert.Equal(Expected, DecryptionService.DecompressDeflate(latin1));
    }

    [Fact]
    public void AutoDecrypt_GZipBinaryPayload_UsesLatin1Path()
    {
        var compressed = CompressGZip(Encoding.UTF8.GetBytes(Expected));
        var latin1 = Encoding.Latin1.GetString(compressed);

        var result = new DecryptionService().AutoDecrypt(latin1);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("GZip", result.EncryptionType);
        Assert.Equal(Expected, result.DecryptedContent);
    }

    private static byte[] CompressGZip(byte[] data)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(data, 0, data.Length);
        return output.ToArray();
    }

    private static byte[] CompressZlib(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(data, 0, data.Length);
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
