using JSDecryptor.Core;
using JSDecryptor.Decompression;

namespace JSDecryptor.Tests;

public class CompressionRestorePluginTests
{
    private static string Process(string code)
    {
        var plugin = new CompressionRestorePlugin();
        var result = plugin.Process(code, new PluginContext());
        Assert.True(result.Success, result.ErrorMessage);
        return result.ProcessedContent;
    }

    [Fact]
    public void Process_DoesNotSplitOperatorsOrComments()
    {
        var output = Process("var a=1;var b=2;if(a==b){/*c*/x--;y=a/b;}console.log(\"a==b\");");

        Assert.DoesNotContain("= =", output);
        Assert.DoesNotContain("/ *", output);
        Assert.DoesNotContain("- -", output);
        Assert.Contains("/*c*/", output);
        Assert.Contains("\"a==b\"", output);
    }

    [Fact]
    public void Process_AddsSpacesAroundMultiCharacterOperators()
    {
        var output = Process("var a=1;var b=2;if(a===b&&a!=b){x=1;}");

        Assert.Contains(" === ", output);
        Assert.Contains("&&", output);
        Assert.Contains(" != ", output);
    }

    [Fact]
    public void Process_DoesNotRewritePropertyAccessOrObjectKeys()
    {
        var output = Process("var a=1;var o={a:2};console.log(o.a);");

        Assert.Contains(".a", output);
        Assert.Contains("{a:2}", output);
    }

    [Fact]
    public void Process_KeepsStringLiteralsUntouched()
    {
        var output = Process("var s=\"a = =b / * c* /\";if(s!=null){x=1;}");

        Assert.Contains("\"a = =b / * c* /\"", output);
        Assert.Contains(" != null", output);
    }

    [Fact]
    public void Process_SpacesCompoundAssignmentAndNullishOperator()
    {
        var output = Process("a+=1;b??=2;c=d**2;e=f??g;");

        Assert.Contains(" += ", output);
        Assert.Contains(" ??= ", output);
        Assert.Contains(" ** ", output);
        Assert.Contains(" ?? ", output);
        Assert.DoesNotContain("+ =", output);
    }

    [Fact]
    public void Process_KeepsRegexLiteralsUntouched()
    {
        // /a==b/ 里插空格会从“匹配 a==b”变成“匹配 a == b”，语义被改坏。
        var output = Process("if(/a==b/.test(s)){x=1;}");

        Assert.Contains("/a==b/", output);
        Assert.DoesNotContain("/a == b/", output);
    }
}
