using JSDecryptor.Crypto;

namespace JSDecryptor.Tests;

public class CryptoJsOpenSslTests
{
    // 由 OpenSSL 3.0 生成：printf 'var a=1;console.log(a);' |
    // openssl enc -aes-256-cbc -md md5 -a -A -salt -pass pass:secret
    private const string CipherText =
        "U2FsdGVkX1+q4SLEg5AjED8ipckXWRm7lLIIP3Qh5D9jEVXboDO7MAM2j4rzgyPT";

    private const string PlainText = "var a=1;console.log(a);";

    [Fact]
    public void Detect_CryptoJsOpenSsl_IsAes()
    {
        var detection = EncryptionDetector.Detect(CipherText);

        Assert.Equal("AES", detection.EncryptionType);
        Assert.Equal("CryptoJS-OpenSSL", detection.Details["Format"]);
    }

    [Fact]
    public void DecryptCryptoJsOpenSsl_KnownVector()
    {
        var plain = DecryptionService.DecryptCryptoJsOpenSsl(CipherText, "secret");

        Assert.Equal(PlainText, plain);
    }

    [Fact]
    public void AutoDecrypt_CryptoJsOpenSsl_UsesPassphrase()
    {
        var result = new DecryptionService().AutoDecrypt(CipherText, passphrase: "secret");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(PlainText, result.DecryptedContent);
        Assert.Contains("CryptoJS-OpenSSL", result.DecryptionMethod);
    }

    [Fact]
    public void AutoDecrypt_CryptoJsOpenSsl_WithoutPassphrase_FailsWithHint()
    {
        var result = new DecryptionService().AutoDecrypt(CipherText);

        Assert.False(result.Success);
        Assert.Equal(CipherText, result.DecryptedContent);
        Assert.Contains("口令", result.ErrorMessage);
    }

    [Fact]
    public void DecryptCryptoJsOpenSsl_WrongPassphrase_Fails()
    {
        Assert.Throws<Exception>(() =>
            DecryptionService.DecryptCryptoJsOpenSsl(CipherText, "wrong"));
    }
}
