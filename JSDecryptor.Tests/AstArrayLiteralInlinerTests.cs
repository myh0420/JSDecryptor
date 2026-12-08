using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

public class AstArrayLiteralInlinerTests
{
    private static DeobfuscationConfig OnlyArrayInlining() => new()
    {
        EnableArrayDecryption = true,
        EnableFunctionUnwrapping = false,
        EnableExpressionSimplification = false,
        EnableConstantPropagation = false,
        EnableDeadCodeRemoval = false,
        EnableNameRestoration = false,
        EnableBasicDeobfuscation = false,
        EnableCodeFormatting = false
    };

    [Fact]
    public void LiteralArray_IsInlinedAndRemoved()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var a=['x','y'];console.log(a[1]);", OnlyArrayInlining());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.DoesNotContain("var a", result.Code);
        Assert.Contains("console.log('y')", result.Code);
    }

    [Fact]
    public void ElementsWithCommasAndBrackets_ArePreserved()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var a=['a,b','c]'];console.log(a[1]);", OnlyArrayInlining());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("console.log('c]')", result.Code);
    }

    [Fact]
    public void DynamicIndex_PreventsInlining()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var a=['x','y'];console.log(a[0],a[i]);", OnlyArrayInlining());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var a", result.Code);
    }

    [Fact]
    public void OutOfRangeIndex_PreventsInlining()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var a=['x'];console.log(a[2]);", OnlyArrayInlining());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var a", result.Code);
    }

    [Fact]
    public void ElementAssignment_PreventsInlining()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var a=['x'];a[0]='z';console.log(a[0]);", OnlyArrayInlining());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var a", result.Code);
    }
}
