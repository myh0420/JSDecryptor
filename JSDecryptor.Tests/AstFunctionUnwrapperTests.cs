using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

public class AstFunctionUnwrapperTests
{
    private static DeobfuscationConfig OnlyFunctionUnwrapping() => new()
    {
        EnableArrayDecryption = false,
        EnableFunctionUnwrapping = true,
        EnableExpressionSimplification = false,
        EnableConstantPropagation = false,
        EnableDeadCodeRemoval = false,
        EnableNameRestoration = false,
        EnableBasicDeobfuscation = false,
        EnableCodeFormatting = false
    };

    [Fact]
    public void SingleExpressionBody_IsInlined()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){console.log('x');}f();", OnlyFunctionUnwrapping());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.DoesNotContain("function f", result.Code);
        Assert.Contains("console.log('x')", result.Code);
    }

    [Fact]
    public void MultiStatementBody_IsReplacedWithBlock()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){console.log('a');console.log('b');}f();", OnlyFunctionUnwrapping());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.DoesNotContain("function f", result.Code);
        Assert.Contains("console.log('a')", result.Code);
        Assert.Contains("console.log('b')", result.Code);
    }

    [Fact]
    public void MultiStatementBody_InExpressionPosition_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){a();b();}x=f();", OnlyFunctionUnwrapping());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("function f", result.Code);
    }

    [Fact]
    public void FunctionWithParameters_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(a){console.log(a);}f();", OnlyFunctionUnwrapping());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("function f", result.Code);
    }

    [Fact]
    public void FunctionWithReturn_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){return 1;}f();", OnlyFunctionUnwrapping());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("function f", result.Code);
    }

    [Fact]
    public void FunctionUsedAsValue_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){a();}foo(f);", OnlyFunctionUnwrapping());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("function f", result.Code);
    }

    [Fact]
    public void RecursiveFunction_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){f();}f();", OnlyFunctionUnwrapping());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("function f", result.Code);
    }

    [Fact]
    public void CallWithArguments_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){a();}f(1);", OnlyFunctionUnwrapping());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("function f", result.Code);
    }
}
