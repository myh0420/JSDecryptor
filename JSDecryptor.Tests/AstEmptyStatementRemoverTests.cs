using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

/// <summary>
/// 空块/空语句删除只作用于语句列表，不能碰对象字面量、循环体和条件分支体。
/// </summary>
public class AstEmptyStatementRemoverTests
{
    [Fact]
    public void RemovesEmptyBlockInStatementList()
    {
        var output = AstEmptyStatementRemover.Remove("{}var a=1;");

        Assert.Equal("var a=1;", output);
    }

    [Fact]
    public void RemovesEmptyStatementInFunctionBody()
    {
        var output = AstEmptyStatementRemover.Remove("function f(){;return 1;}");

        Assert.DoesNotContain(";return", output.Replace(" ", ""));
        Assert.Contains("return 1", output);
    }

    [Fact]
    public void KeepsEmptyObjectLiteral()
    {
        const string code = "var o={};";

        Assert.Equal(code, AstEmptyStatementRemover.Remove(code));
    }

    [Fact]
    public void KeepsEmptyFunctionBody()
    {
        const string code = "function f(){}";

        Assert.Equal(code, AstEmptyStatementRemover.Remove(code));
    }

    [Fact]
    public void KeepsEmptyLoopBody()
    {
        // 删掉会让后面的 a() 变成循环体。
        const string code = "while(x);a();";

        Assert.Equal(code, AstEmptyStatementRemover.Remove(code));
    }

    [Fact]
    public void KeepsEmptyIfBodies()
    {
        const string code = "if(x){}else{}a();";

        Assert.Equal(code, AstEmptyStatementRemover.Remove(code));
    }

    [Fact]
    public void KeepsLabeledEmptyStatement()
    {
        const string code = "l:;";

        Assert.Equal(code, AstEmptyStatementRemover.Remove(code));
    }

    [Fact]
    public void RemovesEmptyCaseStatement()
    {
        var output = AstEmptyStatementRemover.Remove("switch(x){case 1:;break;}");

        Assert.DoesNotContain(":;", output);
    }
}
