using JSDecryptor.Models;
using JSDecryptor.RegexSet;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Crypto;

/// <summary>
/// 解密服务主类
/// 提供多种解密算法的实现
/// </summary>
public partial class DecryptionService
{
    private readonly EncryptionDetector _detector;
    private readonly Dictionary<string, string> _keyStore;

    public DecryptionService()
    {
        _detector = new EncryptionDetector();
        _keyStore = [];
    }

    /// <summary>
    /// 为特定URL添加密钥
    /// </summary>
    public void AddKeyForUrl(string url, string key)
    {
        _keyStore[url] = key;
    }

    /// <summary>
    /// 自动解密内容
    /// </summary>
    public DecryptionResult AutoDecrypt(string content, string sourceUrl = "")
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            // 检测加密类型
            var detectionResult = EncryptionDetector.Detect(content);

            string decryptedContent = content;
            string method = "AutoDetection";

            // 根据检测结果选择解密方法
            switch (detectionResult.EncryptionType)
            {
                case "Base64":
                    decryptedContent = DecodeBase64(content);
                    method = "Base64Decode";
                    break;

                case "AES":
                    var aesKey = GetKeyForUrl(sourceUrl);
                    if (!string.IsNullOrEmpty(aesKey))
                    {
                        decryptedContent = DecryptAes(content, aesKey);
                        method = "AESDecrypt";
                    }
                    break;

                case "GZip":
                    decryptedContent = DecompressGZip(content);
                    method = "GZipDecompress";
                    break;

                case "Deflate":
                    decryptedContent = DecompressDeflate(content);
                    method = "DeflateDecompress";
                    break;

                case "JSObfuscated":
                    decryptedContent = HandleJSObfuscation(content);
                    method = "JSObfuscationHandler";
                    break;
            }

            stopwatch.Stop();

            var result = DecryptionResult.SuccessResult(decryptedContent, detectionResult.EncryptionType, method);
            result.ElapsedTime = stopwatch.ElapsedMilliseconds;
            result.AddMetadata("Confidence", detectionResult.Confidence);
            result.AddMetadata("EncodingType", detectionResult.EncodingType);

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            var result = DecryptionResult.FailureResult($"解密失败: {ex.Message}");
            result.ElapsedTime = stopwatch.ElapsedMilliseconds;
            return result;
        }
    }

    /// <summary>
    /// Base64解码
    /// </summary>
    public static string DecodeBase64(string base64Content)
    {
        try
        {
            var bytes = Convert.FromBase64String(base64Content);
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            // 如果UTF-8解码失败，尝试其他编码
            try
            {
                var bytes = Convert.FromBase64String(base64Content);
                return Encoding.ASCII.GetString(bytes);
            }
            catch (Exception ex)
            {
                throw new Exception($"Base64解码失败: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// AES解密
    /// </summary>
    public static string DecryptAes(string encryptedContent, string key, string? iv = null)
    {
        try
        {
            var encryptedBytes = Convert.FromBase64String(encryptedContent);
            using var aes = Aes.Create();

            // 处理密钥
            var keyBytes = Encoding.UTF8.GetBytes(key);
            if (keyBytes.Length != 16 && keyBytes.Length != 24 && keyBytes.Length != 32)
            {
                // 密钥长度不符合要求，进行填充或截断
                var tempKey = new byte[32];
                Array.Copy(keyBytes, tempKey, Math.Min(keyBytes.Length, 32));
                keyBytes = tempKey;
            }

            aes.Key = keyBytes;

            // 处理IV
            if (!string.IsNullOrEmpty(iv))
            {
                var ivBytes = Encoding.UTF8.GetBytes(iv);
                aes.IV = ivBytes;
            }
            else
            {
                // 如果没有提供IV，使用密钥的前16字节
                aes.IV = [.. keyBytes.Take(16)];
            }

            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var decryptor = aes.CreateDecryptor();
            using var ms = new MemoryStream(encryptedBytes);
            using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
            using var reader = new StreamReader(cs);

            return reader.ReadToEnd();
        }
        catch (Exception ex)
        {
            throw new Exception($"AES解密失败: {ex.Message}");
        }
    }

    /// <summary>
    /// GZip解压缩
    /// </summary>
    public static string DecompressGZip(string compressedContent)
    {
        try
        {
            var compressedBytes = Encoding.UTF8.GetBytes(compressedContent);
            using var compressedStream = new MemoryStream(compressedBytes);
            using var gzipStream = new System.IO.Compression.GZipStream(compressedStream, System.IO.Compression.CompressionMode.Decompress);
            using var resultStream = new MemoryStream();
            gzipStream.CopyTo(resultStream);
            return Encoding.UTF8.GetString(resultStream.ToArray());
        }
        catch (Exception ex)
        {
            throw new Exception($"GZip解压缩失败: {ex.Message}");
        }
    }

    /// <summary>
    /// Deflate解压缩
    /// </summary>
    public static string DecompressDeflate(string compressedContent)
    {
        try
        {
            var compressedBytes = Encoding.UTF8.GetBytes(compressedContent);
            using var compressedStream = new MemoryStream(compressedBytes);
            using var deflateStream = new System.IO.Compression.DeflateStream(compressedStream, System.IO.Compression.CompressionMode.Decompress);
            using var resultStream = new MemoryStream();
            deflateStream.CopyTo(resultStream);
            return Encoding.UTF8.GetString(resultStream.ToArray());
        }
        catch (Exception ex)
        {
            throw new Exception($"Deflate解压缩失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 处理JavaScript混淆
    /// </summary>
    public static string HandleJSObfuscation(string obfuscatedContent)
    {
        // 这里实现基础的反混淆逻辑
        // 实际项目中可以集成专业的反混淆库

        var result = obfuscatedContent;

        // 简单的字符串替换反混淆
        result = SimpleStringDeobfuscation(result);

        // 简单的eval处理
        result = SimpleEvalHandling(result);

        return result;
    }

    /// <summary>
    /// 简单字符串反混淆
    /// </summary>
    private static string SimpleStringDeobfuscation(string content)
    {
        // 处理十六进制转义序列
        content = RegexConfig.HexadecimalEscapeRegex().Replace(content, match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString());

        // 处理Unicode转义序列
        content = RegexConfig.UnicodeEscapeRegex().Replace(content, match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString());

        return content;
    }

    /// <summary>
    /// 简单eval处理
    /// </summary>
    private static string SimpleEvalHandling(string content)
    {
        // 检测简单的eval模式并尝试处理
        var evalPattern = @"eval\(([^)]+)\)";
        return Regex.Replace(content, evalPattern, match =>
        {
            try
            {
                var innerContent = match.Groups[1].Value.Trim('\'', '"');
                return innerContent;
            }
            catch
            {
                return match.Value;
            }
        });
    }

    /// <summary>
    /// 获取URL对应的密钥
    /// </summary>
    private string GetKeyForUrl(string url)
    {
        //return _keyStore.ContainsKey(url) ? _keyStore[url] : null;
        return _keyStore.TryGetValue(url, out string? value) ? value : string.Empty;
    }

    //[GeneratedRegex(@"\\u([0-9A-Fa-f]{4})")]
    //private static partial Regex UnicodeEscapeRegex();
    //[GeneratedRegex(@"\\x([0-9A-Fa-f]{2})")]
    //private static partial Regex HexadecimalEscapeRegex();
}
