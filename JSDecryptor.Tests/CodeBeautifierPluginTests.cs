using JSDecryptor.Core;
using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

public class CodeBeautifierPluginTests
{
    [Fact]
    public void Process_KeepsMultilineTemplateLiteralWhitespace()
    {
        const string input = "function f(){\nreturn `line1\n    line2`;\n}";

        var result = new CodeBeautifierPlugin().Process(input, new PluginContext());

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("`line1" + Environment.NewLine + "    line2`", result.ProcessedContent);
    }
}
