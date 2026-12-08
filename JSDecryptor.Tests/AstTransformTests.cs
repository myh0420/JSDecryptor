using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

/// <summary>
/// AST 级死代码消除与变量重命名。所有用例都以“语义不被破坏”为前提：
/// 碰到声明提升、属性键、标签、遮蔽、eval/with 时必须原样返回。
/// </summary>
public class AstTransformTests
{
    [Theory]
    [InlineData("if(false){a();}else{b();}", "{b();}")]
    [InlineData("if(true){a();}else{b();}", "{a();}")]
    [InlineData("if(!0){a();}", "{a();}")]
    [InlineData("if(!1){a();}", ";")]
    public void DeadCode_FoldsConstantIf(string input, string expected)
    {
        var output = AstDeadCodeRemover.Remove(input);
        Assert.Equal(expected, output.Trim());
    }

    [Fact]
    public void DeadCode_RemovesUnreachableTailAfterReturn()
    {
        var output = AstDeadCodeRemover.Remove("function f(){return 1; a(); b();}");
        Assert.Contains("return 1;", output);
        Assert.DoesNotContain("a();", output);
        Assert.DoesNotContain("b();", output);
        Assert.True(JsAstValidator.IsValid(output, out _));
    }

    [Fact]
    public void DeadCode_FalseIfWithoutBracesKeepsStatementSlot()
    {
        var output = AstDeadCodeRemover.Remove("if(x) if(false) a();");

        Assert.Contains("if(x) ;", output);
        Assert.True(JsAstValidator.IsValid(output, out _));
    }

    [Theory]
    [InlineData("if(false){var x=1;}else{use();}")]
    [InlineData("if(false){function g(){}}else{use();}")]
    [InlineData("function f(){return; var x=1;}")]
    public void DeadCode_KeepsCodeWhenDeclarationHoistingCouldChange(string input)
    {
        Assert.Equal(input, AstDeadCodeRemover.Remove(input));
    }

    [Theory]
    [InlineData("eval('x'); if(false){a();}")]
    [InlineData("with(o){ if(false){a();} }")]
    [InlineData("function f( {")]
    public void DeadCode_BailsOutOnDynamicScopeOrSyntaxError(string input)
    {
        Assert.Equal(input, AstDeadCodeRemover.Remove(input));
    }

    [Fact]
    public void Rename_UsesInferredNameForFunctionLocalVar()
    {
        var output = AstVariableRenamer.Rename(
            "function f(){var a=document.getElementById('x');a.textContent='1';}");

        Assert.Contains("var element=document.getElementById('x')", output);
        Assert.Contains("element.textContent='1'", output);
        Assert.DoesNotContain("var a=", output);
    }

    [Fact]
    public void Rename_StringInitializerBecomesText()
    {
        var output = AstVariableRenamer.Rename("function f(){var s='hi';return s;}");
        Assert.Equal("function f(){var text='hi';return text;}", output);
    }

    [Theory]
    [InlineData("function f(){var a=1;obj.a=2;return a;}")]
    [InlineData("function f(){var a=1;function g(a){return a;}return a+g(2);}")]
    [InlineData("var a=1;console.log(a);")]
    [InlineData("function f(){var a=1;eval('a');return a;}")]
    public void Rename_SkipsAmbiguousOrUnsafeCases(string input)
    {
        Assert.Equal(input, AstVariableRenamer.Rename(input));
    }

    [Fact]
    public void Rename_DoesNotTouchPropertyKeyEvenIfOtherVarsRename()
    {
        // a 被当成对象字面量的键使用，必须整体跳过；同一函数里无关的 o 仍可安全改名。
        var output = AstVariableRenamer.Rename(
            "function f(){var a=1;var o={a:2};return a+o.a;}");

        Assert.Contains("var a=1;", output);
        Assert.Contains("{a:2}", output);
        Assert.Contains("return a+options.a;", output);
    }

    [Fact]
    public void AdvancedDeobfuscator_AppliesAstDeadCodeRemoval()
    {
        var config = new DeobfuscationConfig
        {
            EnableBasicDeobfuscation = false,
            EnableArrayDecryption = false,
            EnableFunctionUnwrapping = false,
            EnableExpressionSimplification = false,
            EnableStringExtraction = false,
            EnableStringDecryption = false,
            EnableEvalReplacement = false,
            EnableControlFlowFlattening = false,
            EnableRegexDecryption = false,
            EnableConstantPropagation = false,
            EnableNameRestoration = false,
            EnableDeadCodeRemoval = true
        };

        var result = new AdvancedDeobfuscator().Deobfuscate(
            "function f(){if(false){dead();}else{live();}return 1;}", config);

        Assert.True(result.Success);
        Assert.Contains("live();", result.Code);
        Assert.DoesNotContain("dead();", result.Code);
        Assert.True(JsAstValidator.IsValid(result.Code, out _));
    }

    [Fact]
    public void AdvancedDeobfuscator_AppliesAstVariableRename()
    {
        var config = new DeobfuscationConfig
        {
            EnableBasicDeobfuscation = false,
            EnableArrayDecryption = false,
            EnableFunctionUnwrapping = false,
            EnableExpressionSimplification = false,
            EnableStringExtraction = false,
            EnableStringDecryption = false,
            EnableEvalReplacement = false,
            EnableControlFlowFlattening = false,
            EnableRegexDecryption = false,
            EnableConstantPropagation = false,
            EnableDeadCodeRemoval = false,
            EnableNameRestoration = true
        };

        var result = new AdvancedDeobfuscator().Deobfuscate(
            "function calc(){var a=document.getElementById('out');return a;}", config);

        Assert.True(result.Success);
        Assert.Contains("var element=document.getElementById('out')", result.Code);
        Assert.Contains("return element;", result.Code);
    }

    [Fact]
    public void AdvancedDeobfuscator_DoesNotRenameShorthandProperty()
    {
        // 旧正则兜底会把参数 a 和对象简写 {a} 的键一起改成 var0，改变对象形状。
        var config = new DeobfuscationConfig
        {
            EnableBasicDeobfuscation = false,
            EnableArrayDecryption = false,
            EnableFunctionUnwrapping = false,
            EnableExpressionSimplification = false,
            EnableStringExtraction = false,
            EnableStringDecryption = false,
            EnableEvalReplacement = false,
            EnableControlFlowFlattening = false,
            EnableRegexDecryption = false,
            EnableConstantPropagation = false,
            EnableDeadCodeRemoval = false,
            EnableNameRestoration = true
        };

        const string code = "function f(a){return {a};}f(1);";
        var result = new AdvancedDeobfuscator().Deobfuscate(code, config);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(code, result.Code);
    }

    [Fact]
    public void Rename_AvoidsNameCollision()
    {
        var output = AstVariableRenamer.Rename(
            "function f(){var a='x';var text='y';return a+text;}");

        Assert.Contains("var text_2='x'", output);
        Assert.Contains("return text_2+text;", output);
    }
}
