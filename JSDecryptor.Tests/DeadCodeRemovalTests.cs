using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

public class DeadCodeRemovalTests
{
    private static DeobfuscationConfig OnlyDeadCodeRemoval() => new()
    {
        EnableArrayDecryption = false,
        EnableFunctionUnwrapping = false,
        EnableExpressionSimplification = false,
        EnableConstantPropagation = false,
        EnableNameRestoration = false,
        EnableBasicDeobfuscation = false,
        EnableCodeFormatting = false,
        EnableDeadCodeRemoval = true
    };

    [Fact]
    public void UnusedSimpleVariableInsideFunction_IsRemoved()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){var unused=1;console.log('kept');}f();", OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.DoesNotContain("var unused", result.Code);
        Assert.Contains("console.log", result.Code);
    }

    [Fact]
    public void TopLevelVariable_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var globalValue=1;console.log('kept');", OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var globalValue", result.Code);
    }

    [Fact]
    public void ReferencedVariable_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){var used=1;return used;}", OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var used", result.Code);
    }

    [Fact]
    public void UnusedVariableWithSideEffectInitializer_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){var unused=foo();console.log('kept');}f();", OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var unused=foo()", result.Code);
    }

    [Fact]
    public void VariableReferencedByNestedFunction_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){var captured=1;return function(){return captured;};}",
            OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var captured", result.Code);
    }

    [Fact]
    public void EmptyObjectLiteral_DoesNotBreakDeadCodeStage()
    {
        // 旧正则 \{\s*\} 会把 {} 删成 "var o=;"，导致整个死代码阶段被语法护栏跳过。
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){var o={};{};return o;}f();", OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var o={}", result.Code);
        Assert.DoesNotContain("死代码移除 产生无法解析", string.Join('\n', result.Warnings));
    }

    [Fact]
    public void DynamicScope_IsNotTouched()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){eval('x');var x=1;}", OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var x", result.Code);
    }
}
