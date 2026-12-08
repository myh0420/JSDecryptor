using JSDecryptor.Crypto;

namespace JSDecryptor.Tests;

public class EncryptionDetectorTests
{
    [Fact]
    public void PlainTextMentioningAes_IsNotClassifiedAsAes()
    {
        const string text = "AES is a block cipher, but this sentence is just documentation.";

        var result = EncryptionDetector.Detect(text);

        Assert.NotEqual("AES", result.EncryptionType);
    }

    [Fact]
    public void SourceWithExplicitEncryptCall_IsClassifiedAsAes()
    {
        const string code = "const encrypted = CryptoJS.AES.encrypt(data, key, { mode: CBC });";

        var result = EncryptionDetector.Detect(code);

        Assert.Equal("AES", result.EncryptionType);
    }

    [Fact]
    public void EvalAcrossLines_IsDetectedAsObfuscated()
    {
        const string code = "eval(\nfunction(p){ return p; }\n)";

        var result = EncryptionDetector.Detect(code);

        Assert.Equal("JSObfuscated", result.EncryptionType);
    }

    [Fact]
    public void SingleFunctionDefinition_IsNotObfuscated()
    {
        const string code = "function add(a, b) { return a + b; }";

        var result = EncryptionDetector.Detect(code);

        Assert.NotEqual("JSObfuscated", result.EncryptionType);
    }

    [Fact]
    public void ObfuscatedIdentifier_IsDetected()
    {
        const string code = "var _0xabc123 = 1;";

        var result = EncryptionDetector.Detect(code);

        Assert.Equal("JSObfuscated", result.EncryptionType);
    }
}
