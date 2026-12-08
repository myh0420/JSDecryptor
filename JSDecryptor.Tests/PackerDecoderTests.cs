using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

public class PackerDecoderTests
{
    private const string Packed =
        "eval(function(p,a,c,k,e,d){e=function(c){return c};return p}('0 1=2;',4,3,'var|alert|hello'.split('|'),0,{}))";

    [Fact]
    public void TryUnpack_RestoresTokensFromDictionary()
    {
        var ok = PackerDecoder.TryUnpack(Packed, out var unpacked);

        Assert.True(ok);
        Assert.Equal("var alert=hello;", unpacked);
    }

    [Fact]
    public void TryUnpack_LeavesNormalCodeAlone()
    {
        var ok = PackerDecoder.TryUnpack("var a=1;", out var unpacked);

        Assert.False(ok);
        Assert.Equal("var a=1;", unpacked);
    }

    [Fact]
    public void TryUnpack_SupportsBase62Radix()
    {
        // 真实 packer 常见 radix=62，索引仍落在 0-9；大写 A-Z 应映射为 36-61。
        const string packed =
            "eval(function(p,a,c,k,e,d){e=function(c){return c};return p}('0 1(\"2\");',62,3,'var|alert|hi'.split('|'),0,{}))";

        var ok = PackerDecoder.TryUnpack(packed, out var unpacked);

        Assert.True(ok);
        Assert.Equal("var alert(\"hi\");", unpacked);
    }
}
