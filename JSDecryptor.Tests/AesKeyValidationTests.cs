using JSDecryptor.Crypto;
using System.Security.Cryptography;
using System.Text;

namespace JSDecryptor.Tests;

public class AesKeyValidationTests
{
    [Fact]
    public void DecryptAes_InvalidKeyLength_ThrowsInsteadOfPadding()
    {
        var cipher = Convert.ToBase64String(new byte[16]);

        var ex = Assert.Throws<ArgumentException>(
            () => DecryptionService.DecryptAes(cipher, "short-key"));

        Assert.Contains("16/24/32", ex.Message);
    }

    [Fact]
    public void DecryptAes_InvalidIvLength_Throws()
    {
        var key = "0123456789abcdef";
        var cipher = Convert.ToBase64String(new byte[16]);

        var ex = Assert.Throws<ArgumentException>(
            () => DecryptionService.DecryptAes(cipher, key, "short-iv"));

        Assert.Contains("16 字节", ex.Message);
    }

    [Fact]
    public void DecryptAes_ValidKeyAndIv_RestoresPlainText()
    {
        const string plain = "var secret=1;";
        const string key = "0123456789abcdef";
        const string iv = "abcdef0123456789";

        using var aes = Aes.Create();
        aes.Key = Encoding.UTF8.GetBytes(key);
        aes.IV = Encoding.UTF8.GetBytes(iv);
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        var encrypted = aes.CreateEncryptor().TransformFinalBlock(
            Encoding.UTF8.GetBytes(plain), 0, Encoding.UTF8.GetByteCount(plain));

        Assert.Equal(plain, DecryptionService.DecryptAes(Convert.ToBase64String(encrypted), key, iv));
    }
}
