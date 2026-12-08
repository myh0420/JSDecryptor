using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

/// <summary>
/// RegExp 构造串转字面量：按正则字面量规则处理 /、空模式和 flags，动态参数保留。
/// </summary>
public class AstRegExpConstructorInlinerTests
{
    [Fact]
    public void EscapesSlashInPattern()
    {
        var output = AstRegExpConstructorInliner.Inline("var r=new RegExp(\"a/b\");");

        Assert.Contains(@"/a\/b/", output);
        Assert.DoesNotContain("new RegExp", output);
    }

    [Fact]
    public void PreservesAlreadyEscapedSlash()
    {
        var output = AstRegExpConstructorInliner.Inline("var r=new RegExp(\"a\\\\/b\");");

        Assert.Contains(@"/a\/b/", output);
    }

    [Fact]
    public void KeepsBackslashEscapesAndFlags()
    {
        var output = AstRegExpConstructorInliner.Inline("var r=new RegExp(\"\\\\d+\",\"g\");");

        Assert.Contains(@"/\d+/g", output);
    }

    [Fact]
    public void EmptyPatternBecomesNonCapturingGroup()
    {
        var output = AstRegExpConstructorInliner.Inline("var r=new RegExp(\"\");");

        Assert.Contains("/(?:)/", output);
        Assert.DoesNotContain("//", output);
    }

    [Fact]
    public void EscapesLineTerminator()
    {
        var output = AstRegExpConstructorInliner.Inline("var r=new RegExp(\"a\\nb\");");

        Assert.Contains(@"/a\nb/", output);
    }

    [Fact]
    public void KeepsDynamicPattern()
    {
        const string code = "var r=new RegExp(pattern);";

        Assert.Equal(code, AstRegExpConstructorInliner.Inline(code));
    }

    [Fact]
    public void KeepsDynamicFlags()
    {
        const string code = "var r=new RegExp(\"a\",flags);";

        Assert.Equal(code, AstRegExpConstructorInliner.Inline(code));
    }

    [Fact]
    public void KeepsInvalidOrDuplicateFlags()
    {
        Assert.Equal(
            "var r=new RegExp(\"a\",\"gg\");",
            AstRegExpConstructorInliner.Inline("var r=new RegExp(\"a\",\"gg\");"));

        Assert.Equal(
            "var r=new RegExp(\"a\",\"q\");",
            AstRegExpConstructorInliner.Inline("var r=new RegExp(\"a\",\"q\");"));
    }

    [Fact]
    public void KeepsShadowedRegExp()
    {
        const string code = "function f(RegExp){return new RegExp('a/b');}";

        Assert.Equal(code, AstRegExpConstructorInliner.Inline(code));
    }

    [Fact]
    public void BasicDeobfuscator_DoesNotRollBackOnSlashPattern()
    {
        // 旧实现生成 /a/b/，末尾语法校验失败后把整段基础反混淆退回原文。
        var config = new DeobfuscationConfig
        {
            EnableStringDecryption = true,
            EnableEvalReplacement = false,
            EnableControlFlowFlattening = false,
            EnableDeadCodeRemoval = false,
            EnableRegexDecryption = true,
            EnableBasicDeobfuscation = false
        };

        var output = new JsDeobfuscator(config)
            .Deobfuscate("var r=new RegExp(\"a/b\");var s=\"\\x41\";");

        Assert.Contains(@"/a\/b/", output);
        Assert.Contains("\"A\"", output);
    }
}
