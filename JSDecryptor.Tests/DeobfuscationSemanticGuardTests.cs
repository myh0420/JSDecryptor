using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

public class DeobfuscationSemanticGuardTests
{
    [Fact]
    public void ExtractStringLiterals_DecodesCommonEscapes()
    {
        var literals = DeobfuscationSemanticGuard.ExtractStringLiterals(
            """
            "\x61\u0062\n" + 'c\''
            """);

        Assert.Contains("ab\n", literals);
        Assert.Contains("c'", literals);
    }

    [Fact]
    public void ConcatenatedStrings_AreConsideredPreserved()
    {
        var preserved = DeobfuscationSemanticGuard.PreservesStringLiterals(
            @"""a"" + ""b""", @"""ab""", out _);

        Assert.True(preserved);
    }

    [Fact]
    public void MassStringLoss_IsRejected()
    {
        var preserved = DeobfuscationSemanticGuard.PreservesStringLiterals(
            @"var a=""secret"",b=""token"",c=""value"";",
            @"var a=1;",
            out var missing);

        Assert.False(preserved);
        Assert.Contains("secret", missing);
    }

    [Fact]
    public void UnusedArrayElement_IsAllowed()
    {
        var preserved = DeobfuscationSemanticGuard.PreservesStringLiterals(
            @"['hello','world']", @"['hello']", out _);

        Assert.True(preserved);
    }

    [Fact]
    public void LongStringLoss_IsRejectedEvenWhenCountIsSmall()
    {
        var preserved = DeobfuscationSemanticGuard.PreservesStringLiterals(
            @"['ok','this-is-a-long-secret']",
            @"['ok']",
            out var missing);

        Assert.False(preserved);
        Assert.Contains("this-is-a-long-secret", missing);
    }
}
