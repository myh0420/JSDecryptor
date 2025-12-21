using System.Security.Cryptography;
using System.Text;

namespace JSDecryptor.Utils;

/// <summary>
/// 安全工具类
/// 提供加密、解密、哈希等安全相关功能
/// </summary>
public static class SecurityHelper
{
    /// <summary>
    /// 使用AES加密数据
    /// </summary>
    /// <param name="data">要加密的数据</param>
    /// <param name="key">加密密钥（32字节）</param>
    /// <param name="iv">初始化向量（16字节）</param>
    /// <returns>加密后的数据（Base64编码）</returns>
    public static string EncryptAes(string data, byte[] key, byte[] iv)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
        using var ms = new MemoryStream();
        using var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write);
        using var sw = new StreamWriter(cs);
        sw.Write(data);
        sw.Close();

        return Convert.ToBase64String(ms.ToArray());
    }

    /// <summary>
    /// 使用AES解密数据
    /// </summary>
    /// <param name="encryptedData">加密后的数据（Base64编码）</param>
    /// <param name="key">解密密钥（32字节）</param>
    /// <param name="iv">初始化向量（16字节）</param>
    /// <returns>解密后的数据</returns>
    public static string DecryptAes(string encryptedData, byte[] key, byte[] iv)
    {
        var cipherText = Convert.FromBase64String(encryptedData);
        using var aes = Aes.Create();
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
        using var ms = new MemoryStream(cipherText);
        using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
        using var sr = new StreamReader(cs);

        return sr.ReadToEnd();
    }

    /// <summary>
    /// 生成随机密钥
    /// </summary>
    /// <param name="size">密钥大小（字节）</param>
    /// <returns>随机密钥</returns>
    public static byte[] GenerateRandomKey(int size = 32)
    {
        var key = new byte[size];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(key);
        return key;
    }

    /// <summary>
    /// 计算数据的SHA256哈希
    /// </summary>
    /// <param name="data">要计算哈希的数据</param>
    /// <returns>SHA256哈希值（Base64编码）</returns>
    public static string ComputeSha256(string data)
    {
        using var sha256 = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(data);
        var hashBytes = sha256.ComputeHash(bytes);
        return Convert.ToBase64String(hashBytes);
    }

    /// <summary>
    /// 生成缓存密钥
    /// </summary>
    /// <param name="prefix">前缀</param>
    /// <param name="data">数据</param>
    /// <returns>缓存密钥</returns>
    public static string GenerateCacheKey(string prefix, string data)
    {
        var hash = ComputeSha256(data);
        return $"{prefix}:{hash}";
    }
}
