using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

/// <summary>
/// eval 字面量内联的边界：只展开语句位置、纯字面量、内容可独立解析且无声明/动态作用域的 eval。
/// </summary>
public class AstEvalLiteralInlinerTests
{
    [Fact]
    public void InlinesStatementPositionLiteralEval()
    {
        var output = AstEvalLiteralInliner.Inline("eval(\"a();b();\");");

        Assert.DoesNotContain("eval", output);
        Assert.Contains("a();", output);
        Assert.Contains("b();", output);
    }

    [Fact]
    public void AdvancedDeobfuscator_RunsEvalStageBeforeBasicPass()
    {
        var options = new DeobfuscationConfig
        {
            EnableEvalReplacement = true,
            EnableArrayDecryption = false,
            EnableFunctionUnwrapping = false,
            EnableExpressionSimplification = false,
            EnableConstantPropagation = false,
            EnableDeadCodeRemoval = false,
            EnableNameRestoration = false,
            EnableBasicDeobfuscation = false,
            EnableCodeFormatting = false
        };

        var result = new AdvancedDeobfuscator().Deobfuscate("eval('a();');", options);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("eval 内联", result.AppliedTechniques);
        Assert.DoesNotContain("eval", result.Code);
    }

    [Fact]
    public void InlinesEvalInsideFunctionBody()
    {
        var output = AstEvalLiteralInliner.Inline("function f(){eval('g();');}");

        Assert.DoesNotContain("eval", output);
        Assert.Contains("g();", output);
    }

    [Fact]
    public void KeepsEvalUsedAsIfConsequent()
    {
        // 展开成两条语句会让 b() 脱离 if，语义被改变。
        const string code = "if(x)eval('a();b();');";

        Assert.Equal(code, AstEvalLiteralInliner.Inline(code));
    }

    [Fact]
    public void KeepsEvalInsideExpression()
    {
        const string code = "var x=eval('1+2');";

        Assert.Equal(code, AstEvalLiteralInliner.Inline(code));
    }

    [Fact]
    public void KeepsEvalWithDeclaration()
    {
        const string code = "eval('var x=1;');";

        Assert.Equal(code, AstEvalLiteralInliner.Inline(code));
    }

    [Fact]
    public void KeepsIndirectEval()
    {
        // 间接 eval 在全局作用域执行，搬进当前位置会改变作用域。
        const string code = "function f(){window.eval('g();');}";

        Assert.Equal(code, AstEvalLiteralInliner.Inline(code));
    }

    [Fact]
    public void KeepsEvalWithNonLiteralArgument()
    {
        const string code = "eval(payload);";

        Assert.Equal(code, AstEvalLiteralInliner.Inline(code));
    }

    [Fact]
    public void KeepsEvalWhenInnerCodeDoesNotParse()
    {
        const string code = "eval('if(');";

        Assert.Equal(code, AstEvalLiteralInliner.Inline(code));
    }

    [Fact]
    public void KeepsEvalWhenInnerCodeUsesDynamicScope()
    {
        const string code = "eval('eval(x);');";

        Assert.Equal(code, AstEvalLiteralInliner.Inline(code));
    }

    [Fact]
    public void EmptyEvalBecomesEmptyStatement()
    {
        var output = AstEvalLiteralInliner.Inline("eval('');");

        Assert.Equal(";", output.Trim());
    }
}
