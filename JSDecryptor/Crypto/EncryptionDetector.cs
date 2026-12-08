using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using JSDecryptor.Models;

namespace JSDecryptor.Crypto
{
    /// <summary>
    /// 加密类型检测器
    /// 自动检测内容的加密类型和编码格式
    /// </summary>
    public class EncryptionDetector
    {
        /// <summary>
        /// 检测结果类
        /// </summary>
        public class DetectionResult
        {
            public string EncryptionType { get; set; } = "Unknown";
            public string EncodingType { get; set; } = "Unknown";
            public Dictionary<string, object> Details { get; set; } = [];
            public double Confidence { get; set; }

            /// <summary>
            /// Base64 解码后可读的文本。只有通过可打印率校验才会赋值，
            /// 调用方应优先处理这段内容，而不是原始 Base64 字符串。
            /// </summary>
            public string? DecodedContent { get; set; }
        }

        /// <summary>
        /// 检测加密类型
        /// </summary>
        /// <param name="content">待检测内容</param>
        /// <returns>检测结果</returns>
        public static DetectionResult Detect(string content, int depth = 0)
        {
            var result = new DetectionResult();
            
            if (string.IsNullOrEmpty(content))
            {
                result.EncryptionType = "PlainText";
                result.Confidence = 1.0;
                return result;
            }

            // CryptoJS 的 OpenSSL 兼容格式：Base64("Salted__" + 8字节salt + 密文)。
            // 必须在通用 Base64 检测之前识别，否则会被当成普通 Base64 文本。
            if (IsCryptoJsOpenSsl(content))
            {
                result.EncryptionType = "AES";
                result.EncodingType = "CryptoJS-OpenSSL";
                result.Confidence = 0.95;
                result.Details["Format"] = "CryptoJS-OpenSSL";
                return result;
            }

            // 检测Base64编码
            if (IsBase64Encoded(content))
            {
                result.EncodingType = "Base64";
                result.Confidence += 0.3;
                
                // 尝试解码Base64内容进行进一步检测
                try
                {
                    var decodedBytes = Convert.FromBase64String(content);
                    var decodedContent = Encoding.UTF8.GetString(decodedBytes);

                    // 只有解码结果是可读文本时才认为这是一层有意义的 Base64。
                    // 否则 "test" 这类恰好符合 Base64 字符集的普通单词会被误判。
                    if (depth < 3 && IsPrintableText(decodedContent))
                    {
                        result.DecodedContent = decodedContent;
                        var innerResult = Detect(decodedContent, depth + 1);
                        result.Details["InnerDetection"] = innerResult;

                        // 内层是真正的加密/混淆时保留内层类型；否则这一层本身就是 Base64 编码。
                        result.EncryptionType = innerResult.EncryptionType is "PlainText" or "Unknown"
                            ? "Base64"
                            : innerResult.EncryptionType;

                        result.Confidence += innerResult.Confidence * 0.7;
                    }
                }
                catch
                {
                    // Base64解码失败，可能是其他类型的Base64数据
                }
            }

            // 检测AES加密特征
            if (HasAesCharacteristics(content))
            {
                result.EncryptionType = "AES";
                result.Confidence += 0.4;
            }

            // 检测RSA加密特征
            if (HasRsaCharacteristics(content))
            {
                result.EncryptionType = "RSA";
                result.Confidence += 0.4;
            }

            // 检测GZip压缩特征
            if (HasGzipCharacteristics(content))
            {
                result.EncryptionType = "GZip";
                result.Confidence += 0.5;
            }

            // 检测Deflate压缩特征
            if (HasDeflateCharacteristics(content))
            {
                result.EncryptionType = "Deflate";
                result.Confidence += 0.5;
            }

            // 检测JavaScript混淆特征
            if (HasJSObfuscationCharacteristics(content))
            {
                result.EncryptionType = "JSObfuscated";
                result.Confidence += 0.6;
            }

            // 如果未检测到特定加密类型，但内容看起来是二进制的
            if (result.EncryptionType == "Unknown" && IsLikelyBinary(content))
            {
                result.EncryptionType = "Binary";
                result.Confidence = 0.7;
            }

            // raw deflate 没有固定魔数，只能实际解压验证：解出可读文本才算 Deflate，
            // 否则会把普通二进制或随机密文误判。zlib 包装由 HasDeflateCharacteristics 处理。
            if (result.EncryptionType is "Unknown" or "PlainText" or "Binary"
                && LooksLikeRawDeflate(content))
            {
                result.EncryptionType = "Deflate";
                result.Confidence = Math.Max(result.Confidence, 0.6);
            }

            // 如果所有检测都失败，认为是纯文本
            if (result.EncryptionType == "Unknown")
            {
                result.EncryptionType = "PlainText";
                result.Confidence = 0.9;
            }

            return result;
        }

        /// <summary>
        /// 检测是否为 CryptoJS OpenSSL 兼容格式。
        /// 只看 Base64 解码后的魔数，避免把普通 Base64 文本误判为密文。
        /// </summary>
        private static bool IsCryptoJsOpenSsl(string content)
        {
            var trimmed = content.Trim();
            if (trimmed.Length < 24 || !trimmed.StartsWith("U2FsdGVkX1", StringComparison.Ordinal))
                return false;

            try
            {
                var bytes = Convert.FromBase64String(trimmed);
                return bytes.Length >= 16 &&
                       bytes.AsSpan(0, 8).SequenceEqual("Salted__"u8);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        /// <summary>
        /// 检测是否为Base64编码
        /// </summary>
        private static bool IsBase64Encoded(string content)
        {
            if (string.IsNullOrEmpty(content) || content.Length % 4 != 0)
                return false;

            // Base64特征正则表达式
            var base64Regex = new Regex(@"^[a-zA-Z0-9\+/]*={0,2}$");
            return base64Regex.IsMatch(content);
        }

        /// <summary>
        /// 检测AES加密特征。
        /// 只看“长度是 16/32 的倍数”会把普通文本误判；改为要求关键词与可解码的
        /// Base64 密文同时出现，或源码里同时出现明确的加解密调用。
        /// </summary>
        private static bool HasAesCharacteristics(string content)
        {
            var trimmed = content.Trim();
            if (trimmed.Length < 24)
                return false;

            var aesKeywords = new[] { "AES", "CBC", "ECB", "encrypt", "decrypt", "cipher" };
            var hasKeyword = aesKeywords.Any(keyword =>
                trimmed.Contains(keyword, StringComparison.OrdinalIgnoreCase));
            if (!hasKeyword)
                return false;

            // 形如密文的 Base64：解码后长度必须是 16 的倍数。
            if (trimmed.Length % 4 == 0 && IsBase64Encoded(trimmed))
            {
                try
                {
                    var bytes = Convert.FromBase64String(trimmed);
                    return bytes.Length >= 16 && bytes.Length % 16 == 0;
                }
                catch (FormatException)
                {
                    return false;
                }
            }

            // 非 Base64 的源码片段：必须同时出现算法标记和明确的加解密调用，
            // 避免“文档里提到 AES”或“变量名叫 encrypt”就判成密文。
            var hasAlgorithmMarker = Regex.IsMatch(
                trimmed, @"\b(?:AES|CBC|ECB)\b", RegexOptions.IgnoreCase);
            var hasCryptoCall = Regex.IsMatch(
                trimmed, @"\b(?:encrypt|decrypt|createCipheriv|createDecipheriv)\s*\(",
                RegexOptions.IgnoreCase);

            return hasAlgorithmMarker && hasCryptoCall;
        }

        /// <summary>
        /// 检测RSA加密特征
        /// </summary>
        private static bool HasRsaCharacteristics(string content)
        {
            // RSA加密数据通常是长字符串
            // 检查RSA相关关键词
            var rsaKeywords = new[] { "RSA", "PUBLIC", "PRIVATE", "MODULUS", "EXPONENT" };
            return rsaKeywords.Any(keyword => 
                content.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 检测GZip压缩特征
        /// </summary>
        private static bool HasGzipCharacteristics(string content)
        {
            // GZip文件头特征：1F 8B。
            // 必须用 Ordinal 比较：文化敏感比较会忽略控制字符，导致任意文本都被判定为 GZip。
            return content.Length >= 2 &&
                   content.StartsWith("\u001F\u008B", StringComparison.Ordinal);
        }

        /// <summary>
        /// 检测Deflate压缩特征
        /// </summary>
        private static bool HasDeflateCharacteristics(string content)
        {
            // Deflate压缩数据特征
            if (content.Length < 2) return false;
            
            byte firstByte = (byte)content[0];
            byte secondByte = (byte)content[1];
            
            // Deflate压缩数据通常以78 01, 78 9C, 78 DA开头
            return firstByte == 0x78 && (secondByte == 0x01 || secondByte == 0x9C || secondByte == 0xDA);
        }

        /// <summary>
        /// 检测JavaScript混淆特征。
        /// 单个弱特征（例如任意 function 定义）不足以判定混淆；
        /// 强特征命中任意一个即可，弱特征需要至少两个。
        /// </summary>
        private static bool HasJSObfuscationCharacteristics(string content)
        {
            if (string.IsNullOrEmpty(content)) return false;

            // 强特征：几乎只在混淆器输出里成规模出现。
            var strongPatterns = new[]
            {
                @"_0x[0-9a-fA-F]{3,}",
                @"\\x[0-9A-Fa-f]{2}",
                @"\\u[0-9A-Fa-f]{4}",
                @"fromCharCode\s*\(",
                @"unescape\s*\(",
                @"eval\s*\(\s*function\s*\(\s*p\s*,\s*a\s*,\s*c\s*,\s*k\s*,\s*e"
            };

            // 弱特征：普通代码也可能出现，必须凑够两个。
            var weakPatterns = new[]
            {
                @"eval\s*\(",
                @"escape\s*\(",
                @"function\s*\([^)]*\)\s*\{",
                @"\[\s*[^\]]*\]\s*\.join\s*\("
            };

            var strongHits = CountPatternHits(content, strongPatterns);
            if (strongHits > 0)
                return true;

            return CountPatternHits(content, weakPatterns) >= 2;
        }

        private static int CountPatternHits(string content, IEnumerable<string> patterns)
        {
            var hits = 0;
            foreach (var pattern in patterns)
            {
                try
                {
                    // Singleline 让 eval(...) / function(...) 能跨行匹配；Multiline 保留 ^/$ 行语义。
                    if (Regex.IsMatch(content, pattern,
                        RegexOptions.Multiline | RegexOptions.Singleline,
                        TimeSpan.FromSeconds(2)))
                    {
                        hits++;
                    }
                }
                catch (RegexMatchTimeoutException)
                {
                    // 单个模式超时不应拖死整条检测链路，继续尝试其余特征。
                }
            }

            return hits;
        }

        /// <summary>
        /// 判断解码结果是否为可读文本（用于过滤误判为 Base64 的普通单词）。
        /// </summary>
        internal static bool IsPrintableText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            foreach (var c in text)
            {
                if (c == '\uFFFD')
                    return false;
            }

            var printable = text.Count(c => !char.IsControl(c) || c is '\r' or '\n' or '\t');
            return (double)printable / text.Length >= 0.95;
        }

        /// <summary>
        /// raw deflate 没有魔数，只能实际解压一小段验证；解出可读文本才认定为压缩数据。
        /// 上限 4MB，避免压缩炸弹在检测阶段把内存打满。
        /// </summary>
        private static bool LooksLikeRawDeflate(string content)
        {
            if (content.Length < 8)
                return false;

            try
            {
                var bytes = Encoding.Latin1.GetBytes(content);
                using var input = new MemoryStream(bytes);
                using var deflate = new DeflateStream(input, CompressionMode.Decompress);
                using var output = new MemoryStream();

                var buffer = new byte[81920];
                int read;
                while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, read);
                    if (output.Length > 4 * 1024 * 1024)
                        return false;
                }

                // 解出太少（1-3 字节）通常是误读短二进制，不足以证明是压缩数据。
                if (output.Length < 4)
                    return false;

                var text = Encoding.UTF8.GetString(output.ToArray());
                return IsPrintableText(text);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException)
            {
                return false;
            }
        }

        /// <summary>
        /// 检测是否为二进制数据
        /// </summary>
        private static bool IsLikelyBinary(string content)
        {
            if (string.IsNullOrEmpty(content)) return false;

            // 计算非打印字符的比例
            int nonPrintableCount = 0;
            foreach (char c in content)
            {
                if (char.IsControl(c) && c != '\r' && c != '\n' && c != '\t')
                {
                    nonPrintableCount++;
                }
            }

            double ratio = (double)nonPrintableCount / content.Length;
            return ratio > 0.3; // 如果超过30%是非打印字符，认为是二进制数据
        }
    }
}