using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

public class AstConditionalSimplificationTests
{
    private static DeobfuscationConfig OnlyExpressionSimplification() => new()
    {
        EnableArrayDecryption = false,
        EnableFunctionUnwrapping = false,
        EnableExpressionSimplification = true,
        EnableConstantPropagation = false,
        EnableDeadCodeRemoval = false,
        EnableNameRestoration = false,
        EnableBasicDeobfuscation = false,
        EnableCodeFormatting = false
    };

    [Theory]
    [InlineData("var x=true?1:2;", "var x=1;")]
    [InlineData("var x=false?1:2;", "var x=2;")]
    [InlineData("var x=!0?'yes':'no';", "var x='yes';")]
    [InlineData("var x=!1?'yes':'no';", "var x='no';")]
    public void ConstantTest_IsFolded(string code, string expected)
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(code, OnlyExpressionSimplification());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains(expected, result.Code);
    }

    [Fact]
    public void NonConstantTest_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var x=flag?1:2;", OnlyExpressionSimplification());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("flag?1:2", result.Code);
    }

    [Fact]
    public void StringContent_IsNotRewritten()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var s='true?1:2';", OnlyExpressionSimplification());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("'true?1:2'", result.Code);
    }
}
