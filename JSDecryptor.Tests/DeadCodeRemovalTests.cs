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
    public void UnusedSimpleVariable_IsRemoved()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var unused=1;console.log('kept');", OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.DoesNotContain("var unused", result.Code);
        Assert.Contains("console.log", result.Code);
    }

    [Fact]
    public void UnusedVariableWithSideEffectInitializer_IsKept()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var unused=foo();console.log('kept');", OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("var unused=foo()", result.Code);
    }

    [Fact]
    public void UnusedVariableWithLongString_IsKeptBySemanticGuard()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var unused='this-is-a-long-secret';console.log('kept');",
            OnlyDeadCodeRemoval());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("this-is-a-long-secret", result.Code);
        Assert.Contains(result.Warnings, warning => warning.Contains("死代码移除"));
    }
}
