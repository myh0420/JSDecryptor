using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

/// <summary>
/// 字符串转义还原只改字符串字面量，按顺序处理反斜杠，危险字符保留原转义。
/// </summary>
public class AstStringEscapeDecoderTests
{
    [Theory]
    [InlineData("var s=\"\\x41\";", "\"A\"")]
    [InlineData("var s=\"\\u0041\";", "\"A\"")]
    [InlineData("var s=\"\\101\";", "\"A\"")]
    [InlineData("var s='\\x41\\u0042\\103';", "'ABC'")]
    public void DecodesSafeEscapes(string input, string expected)
    {
        Assert.Contains(expected, AstStringEscapeDecoder.Decode(input));
    }

    [Theory]
    [InlineData("var s=\"\\x22\";")]
    [InlineData("var s=\"\\u0027\";")]
    [InlineData("var s=\"\\x5C\";")]
    [InlineData("var s=\"\\x60\";")]
    [InlineData("var s=\"\\x0A\";")]
    [InlineData("var s=\"\\u2028\";")]
    public void KeepsQuoteBackslashAndControlEscapes(string input)
    {
        Assert.Equal(input, AstStringEscapeDecoder.Decode(input));
    }

    [Fact]
    public void HandlesOddNumberOfBackslashes()
    {
        // JS 源码里三个反斜杠：前两个表示字面反斜杠，第三个开始 \x41；结果应为 "\\A"。
        var output = AstStringEscapeDecoder.Decode("var s=\"\\\\\\x41\";");

        Assert.Contains("\"\\\\A\"", output);
    }

    [Fact]
    public void DoesNotTouchComments()
    {
        var output = AstStringEscapeDecoder.Decode("// \\x41\nvar s=\"\\x41\";");

        Assert.Contains("// \\x41", output);
        Assert.Contains("\"A\"", output);
    }

    [Fact]
    public void DoesNotTouchRegexLiteral()
    {
        const string code = "var r=/\\x41/;var s=\"\\x41\";";
        var output = AstStringEscapeDecoder.Decode(code);

        Assert.Contains(@"/\x41/", output);
        Assert.Contains("\"A\"", output);
    }

    [Fact]
    public void DoesNotTouchTemplateLiteral()
    {
        const string code = "var s=`\\x41`;";

        Assert.Equal(code, AstStringEscapeDecoder.Decode(code));
    }

    [Fact]
    public void DecodesStringPropertyKey()
    {
        var output = AstStringEscapeDecoder.Decode("var o={\"\\x61\":1};");

        Assert.Contains("{\"a\":1}", output);
    }
}
