using JSDecryptor.Decompression;
using JSDecryptor.Deobfuscation;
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
    /// <param name="content">待解密内容</param>
    /// <param name="sourceUrl">来源 URL，用于查表密钥</param>
    /// <param name="passphrase">显式口令，优先级高于 URL 查表；用于 CryptoJS OpenSSL 格式</param>
    public DecryptionResult AutoDecrypt(string content, string sourceUrl = "", string? passphrase = null)
    {
        // 空输入没有可解密的内容，明确失败，避免调用方把空串当成功结果。
        if (string.IsNullOrWhiteSpace(content))
            return DecryptionResult.FailureResult("内容为空，无法解密。");

        // 以字节读取的 UTF-8 文件会保留 BOM；它会让 Base64/Salted__ 检测全部失配。
        if (content[0] == '\uFEFF')
            content = content[1..];

        if (string.IsNullOrWhiteSpace(content))
            return DecryptionResult.FailureResult("内容为空，无法解密。");

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            // 检测加密类型
            var detectionResult = EncryptionDetector.Detect(content);

            // 如果检测到可读的 Base64 内层，后续处理应针对解码后的内容，
            // 直接对 Base64 字符串做反混淆/解压没有意义。
            var workingContent = detectionResult.DecodedContent ?? content;
            string decryptedContent = content;
            string method = "AutoDetection";

            // 根据检测结果选择解密方法
            switch (detectionResult.EncryptionType)
            {
                case "Base64":
                    decryptedContent = workingContent;
                    method = "Base64Decode";
                    break;

                case "AES":
                    var aesKey = !string.IsNullOrEmpty(passphrase)
                        ? passphrase
                        : GetKeyForUrl(sourceUrl);

                    var isCryptoJs = detectionResult.Details.TryGetValue("Format", out var format)
                        && string.Equals(format?.ToString(), "CryptoJS-OpenSSL", StringComparison.Ordinal);

                    if (isCryptoJs)
                    {
                        if (string.IsNullOrEmpty(aesKey))
                        {
                            // 没有口令时不能把密文当“解密成功”返回，否则调用方会误以为已还原。
                            var missingKey = DecryptionResult.FailureResult(
                                "检测到 CryptoJS OpenSSL 加密，请通过 -k/--key 或密钥库提供口令。");
                            missingKey.EncryptionType = "AES";
                            missingKey.DecryptionMethod = "CryptoJS-OpenSSL(需要口令)";
                            missingKey.OriginalContent = content;
                            missingKey.DecryptedContent = content;
                            return missingKey;
                        }
                        else
                        {
                            decryptedContent = DecryptCryptoJsOpenSsl(content, aesKey);
                            method = "CryptoJS-OpenSSL";
                        }
                    }
                    else if (!string.IsNullOrEmpty(aesKey))
                    {
                        decryptedContent = DecryptAes(workingContent, aesKey);
                        method = "AESDecrypt";
                    }
                    else
                    {
                        // 关键词命中但用户没给密钥：保留原文，同时在 method 中标明未解密，
                        // 避免调用方把原文当成 AES 解密结果。
                        method = "AES(未提供密钥)";
                    }
                    break;

                case "GZip":
                    decryptedContent = DecompressGZip(workingContent);
                    method = "GZipDecompress";
                    break;

                case "Deflate":
                    decryptedContent = DecompressDeflate(workingContent);
                    method = "DeflateDecompress";
                    break;

                case "RSA":
                    // RSA 需要公私钥对，当前未实现；保留原文并标明，避免误报为已解密。
                    method = "RSA(不支持自动解密)";
                    break;

                case "JSObfuscated":
                    var deobfuscated = HandleJSObfuscation(workingContent);
                    // 轻量结构校验 + AST 校验：变换破坏括号/引号或产生非法语法时保留变换前内容。
                    decryptedContent = JsCodeScanner.HasBalancedDelimiters(deobfuscated) &&
                                       JsAstValidator.IsValid(deobfuscated, out _)
                        ? deobfuscated
                        : workingContent;
                    method = "JSObfuscationHandler";
                    break;
            }

            // 明确判定为二进制时没有可解密的文本，直接失败；
            // 否则调用方会把图片/随机字节当成“已解密成功”的原文。
            if (detectionResult.EncryptionType == "Binary")
            {
                stopwatch.Stop();
                var binaryOnly = DecryptionResult.FailureResult("检测到二进制数据，不是可解密的文本或压缩格式。");
                binaryOnly.ElapsedTime = stopwatch.ElapsedMilliseconds;
                return binaryOnly;
            }

            // 未识别出加密/压缩，但内容本身不是可读文本：这是二进制而不是“已解密成功”。
            // 直接返回原文会让调用方把乱码当成解密结果（例如未识别的 raw deflate 文件）。
            if (detectionResult.EncryptionType is "PlainText" or "Unknown"
                && !EncryptionDetector.IsPrintableText(workingContent))
            {
                stopwatch.Stop();
                var binaryResult = DecryptionResult.FailureResult("内容不是可识别的文本或加密格式（可能是未支持的二进制）。");
                binaryResult.ElapsedTime = stopwatch.ElapsedMilliseconds;
                return binaryResult;
            }

            if (detectionResult.DecodedContent != null)
                method = $"Base64+{method}";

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

            // 原始密钥必须是合法长度；静默补零/截断会让调用方误以为解密成功。
            var keyBytes = Encoding.UTF8.GetBytes(key);
            if (keyBytes.Length is not (16 or 24 or 32))
            {
                throw new ArgumentException(
                    $"AES 密钥必须是 16/24/32 字节（当前 {keyBytes.Length} 字节）。如需从口令派生，请使用 CryptoJS OpenSSL 格式。",
                    nameof(key));
            }

            aes.Key = keyBytes;

            // IV 显式提供时必须是 16 字节；未提供时保留旧行为，但调用方应尽量显式传入。
            if (!string.IsNullOrEmpty(iv))
            {
                var ivBytes = Encoding.UTF8.GetBytes(iv);
                if (ivBytes.Length != 16)
                {
                    throw new ArgumentException(
                        $"AES IV 必须是 16 字节（当前 {ivBytes.Length} 字节）。", nameof(iv));
                }

                aes.IV = ivBytes;
            }
            else
            {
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
        catch (ArgumentException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new Exception($"AES解密失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 解密 CryptoJS OpenSSL 兼容格式（Base64("Salted__" + salt + AES-256-CBC 密文)）。
    /// 密钥与 IV 通过 EVP_BytesToKey(MD5, 1 次迭代) 从口令派生。
    /// </summary>
    public static string DecryptCryptoJsOpenSsl(string encryptedContent, string passphrase)
    {
        if (string.IsNullOrEmpty(passphrase))
            throw new ArgumentException("CryptoJS OpenSSL 解密需要口令。", nameof(passphrase));

        try
        {
            var payload = Convert.FromBase64String(encryptedContent.Trim());
            if (payload.Length < 32 || !payload.AsSpan(0, 8).SequenceEqual("Salted__"u8))
                throw new InvalidDataException("不是 CryptoJS OpenSSL 格式（缺少 Salted__ 头）。");

            var salt = payload.AsSpan(8, 8).ToArray();
            var cipherBytes = payload.AsSpan(16).ToArray();
            if (cipherBytes.Length == 0 || cipherBytes.Length % 16 != 0)
                throw new InvalidDataException("密文长度不是 AES 块大小的整数倍。");

            var (key, iv) = DeriveOpenSslKeyAndIv(passphrase, salt);

            using var aes = Aes.Create();
            aes.Key = key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var decryptor = aes.CreateDecryptor();
            var plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);

            // CryptoJS 默认输出 UTF-8 字符串；严格解码，避免把二进制误解为文本。
            return new UTF8Encoding(false, true).GetString(plainBytes);
        }
        catch (Exception ex) when (ex is not ArgumentException)
        {
            throw new Exception($"CryptoJS OpenSSL 解密失败: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// OpenSSL EVP_BytesToKey（MD5，1 次迭代），生成 32 字节 key + 16 字节 IV。
    /// </summary>
    private static (byte[] Key, byte[] Iv) DeriveOpenSslKeyAndIv(string passphrase, byte[] salt)
    {
        var password = Encoding.UTF8.GetBytes(passphrase);
        var material = new List<byte>(48);
        var previous = Array.Empty<byte>();

        while (material.Count < 48)
        {
            var input = new byte[previous.Length + password.Length + salt.Length];
            Buffer.BlockCopy(previous, 0, input, 0, previous.Length);
            Buffer.BlockCopy(password, 0, input, previous.Length, password.Length);
            Buffer.BlockCopy(salt, 0, input, previous.Length + password.Length, salt.Length);

            previous = MD5.HashData(input);
            material.AddRange(previous);
        }

        return (material.GetRange(0, 32).ToArray(), material.GetRange(32, 16).ToArray());
    }

    /// <summary>
    /// GZip解压缩
    /// </summary>
    /// <param name="compressedContent">压缩内容（Base64 或 Latin1 原始字节）</param>
    /// <param name="maxDecompressedBytes">解压后字节上限，防止压缩炸弹</param>
    public static string DecompressGZip(
        string compressedContent,
        long maxDecompressedBytes = DecompressionGuard.DefaultMaxBytes)
    {
        try
        {
            var compressedBytes = DecodeBinaryPayload(compressedContent);
            using var compressedStream = new MemoryStream(compressedBytes);
            using var gzipStream = new System.IO.Compression.GZipStream(compressedStream, System.IO.Compression.CompressionMode.Decompress);

            var decompressedBytes = DecompressionGuard.ReadAllWithLimit(
                gzipStream, maxDecompressedBytes, "GZip");
            return DecodeUtf8OrLatin1(decompressedBytes);
        }
        catch (DecompressionLimitExceededException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new Exception($"GZip解压缩失败: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Deflate解压缩。优先按 zlib 包装解析，失败后回退 raw deflate。
    /// </summary>
    /// <param name="compressedContent">压缩内容（Base64 或 Latin1 原始字节）</param>
    /// <param name="maxDecompressedBytes">解压后字节上限，防止压缩炸弹</param>
    public static string DecompressDeflate(
        string compressedContent,
        long maxDecompressedBytes = DecompressionGuard.DefaultMaxBytes)
    {
        try
        {
            var compressedBytes = DecodeBinaryPayload(compressedContent);

            try
            {
                using var zlibInput = new MemoryStream(compressedBytes);
                using var zlib = new System.IO.Compression.ZLibStream(zlibInput, System.IO.Compression.CompressionMode.Decompress);
                var zlibBytes = DecompressionGuard.ReadAllWithLimit(
                    zlib, maxDecompressedBytes, "Deflate(zlib)");
                return DecodeUtf8OrLatin1(zlibBytes);
            }
            catch (DecompressionLimitExceededException)
            {
                // 超限不是“格式不匹配”，不能回退重试，否则会把炸弹再解一遍。
                throw;
            }
            catch (InvalidDataException)
            {
                // 不是 zlib 包装，继续尝试 raw deflate。
            }

            using var compressedStream = new MemoryStream(compressedBytes);
            using var deflateStream = new System.IO.Compression.DeflateStream(compressedStream, System.IO.Compression.CompressionMode.Decompress);
            var decompressedBytes = DecompressionGuard.ReadAllWithLimit(
                deflateStream, maxDecompressedBytes, "Deflate");
            return DecodeUtf8OrLatin1(decompressedBytes);
        }
        catch (DecompressionLimitExceededException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new Exception($"Deflate解压缩失败: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 把字符串还原为压缩字节。
    /// 二进制压缩数据经文本读取后，0x1F/0x8B 会保留为 U+001F/U+008B（Latin1 映射），
    /// 此时必须用 Latin1 还原，UTF-8 编码会破坏高位字节。
    /// </summary>
    private static byte[] DecodeBinaryPayload(string content)
    {
        if (content.Length >= 2 && content[0] == '\u001F' && content[1] == '\u008B')
            return Encoding.Latin1.GetBytes(content);

        try
        {
            return Convert.FromBase64String(content.Trim());
        }
        catch (FormatException)
        {
            // 压缩字节经文本读取后，高位字节通常落在 Latin1 的 U+0080-U+00FF。
            // 若按 UTF-8 重新编码会变成双字节，解压必然失败；此时必须用 Latin1。
            return content.Any(c => c > '\u007F')
                ? Encoding.Latin1.GetBytes(content)
                : Encoding.UTF8.GetBytes(content);
        }
    }

    private static string DecodeUtf8OrLatin1(byte[] bytes)
    {
        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    /// <summary>
    /// 处理JavaScript混淆
    /// </summary>
    public static string HandleJSObfuscation(string obfuscatedContent)
    {
        // Dean Edwards packer 是外壳型混淆，直接解包比逐条正则替换可靠。
        if (PackerDecoder.TryUnpack(obfuscatedContent, out var unpacked))
            return unpacked;

        var result = obfuscatedContent;

        // 简单的字符串替换反混淆
        result = SimpleStringDeobfuscation(result);

        // 简单的eval处理
        result = SimpleEvalHandling(result);

        // 交给高级反混淆器处理数组/函数包裹/死代码；它内部会做 AST 校验并在失败时回滚。
        var advanced = new AdvancedDeobfuscator().Deobfuscate(result);
        return advanced.Success ? advanced.Code : result;
    }

    /// <summary>
    /// 简单字符串反混淆
    /// </summary>
    private static string SimpleStringDeobfuscation(string content)
    {
        // 处理十六进制转义序列（正则字面量里的 \x2F 不能还原）
        content = JsCodeScanner.ReplaceOutsideRegex(
            content,
            RegexConfig.HexadecimalEscapeRegex(),
            match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString());

        // 处理Unicode转义序列
        content = JsCodeScanner.ReplaceOutsideRegex(
            content,
            RegexConfig.UnicodeEscapeRegex(),
            match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString());

        return content;
    }

    /// <summary>
    /// 简单 eval 处理：只展开 eval('...') / eval("...") 这种纯字符串字面量。
    /// 旧实现用 eval\(([^)]+)\)，遇到 eval(function(){...}) 会在第一个 ) 处截断，
    /// 把可运行代码改成残缺片段；这里不再匹配函数/嵌套表达式。
    /// </summary>
    private static string SimpleEvalHandling(string content)
    {
        var evalPattern = new Regex(
            @"eval\(\s*(['""])((?:\\.|(?!\1)[\s\S])*?)\1\s*\)",
            RegexOptions.None,
            TimeSpan.FromSeconds(1));

        try
        {
            return evalPattern.Replace(content, match => match.Groups[2].Value);
        }
        catch (RegexMatchTimeoutException)
        {
            return content;
        }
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
