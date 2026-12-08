using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

public class AstConstantPropagatorTests
{
    private static DeobfuscationConfig OnlyConstantPropagation() => new()
    {
        EnableArrayDecryption = false,
        EnableFunctionUnwrapping = false,
        EnableExpressionSimplification = false,
        EnableConstantPropagation = true,
        EnableDeadCodeRemoval = false,
        EnableNameRestoration = false,
        EnableBasicDeobfuscation = false,
        EnableCodeFormatting = false
    };

    [Fact]
    public void FunctionLocalLiteral_IsPropagated()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){var x='hello';return x;}", OnlyConstantPropagation());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("return 'hello'", result.Code);
    }

    [Fact]
    public void ReassignedVariable_IsNotPropagated()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){var x=1;x=2;return x;}", OnlyConstantPropagation());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("return x", result.Code);
    }

    [Fact]
    public void ReferenceBeforeDeclaration_IsNotPropagated()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){console.log(x);var x=1;}", OnlyConstantPropagation());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("console.log(x)", result.Code);
    }

    [Fact]
    public void TopLevelVariable_IsNotPropagated()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "var x=1;console.log(x);", OnlyConstantPropagation());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("console.log(x)", result.Code);
    }

    [Fact]
    public void ObjectKey_IsNotReplacedButValueIs()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){var x=1;var o={x:x};return o.x;}", OnlyConstantPropagation());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("{x:1}", result.Code);
    }

    [Fact]
    public void IncrementMarksVariableAsWritten()
    {
        var deobfuscator = new AdvancedDeobfuscator();

        var result = deobfuscator.Deobfuscate(
            "function f(){var x=1;x++;return x;}", OnlyConstantPropagation());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("return x", result.Code);
    }
}
