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
        }

        /// <summary>
        /// 检测加密类型
        /// </summary>
        /// <param name="content">待检测内容</param>
        /// <returns>检测结果</returns>
        public static DetectionResult Detect(string content)
        {
            var result = new DetectionResult();
            
            if (string.IsNullOrEmpty(content))
            {
                result.EncryptionType = "PlainText";
                result.Confidence = 1.0;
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
                    var innerResult = Detect(decodedContent);
                    
                    if (innerResult.EncryptionType != "Unknown")
                    {
                        result.EncryptionType = innerResult.EncryptionType;
                        result.Confidence += innerResult.Confidence * 0.7;
                        result.Details["InnerDetection"] = innerResult;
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

            // 如果所有检测都失败，认为是纯文本
            if (result.EncryptionType == "Unknown")
            {
                result.EncryptionType = "PlainText";
                result.Confidence = 0.9;
            }

            return result;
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
        /// 检测AES加密特征
        /// </summary>
        private static bool HasAesCharacteristics(string content)
        {
            // AES加密数据通常是特定长度的二进制数据
            // 这里检查一些常见的AES特征
            if (content.Length % 16 != 0 && content.Length % 32 != 0)
                return false;

            // 检查是否包含常见的AES相关关键词
            var aesKeywords = new[] { "AES", "CBC", "ECB", "encrypt", "decrypt", "cipher" };
            return aesKeywords.Any(keyword => 
                content.Contains(keyword, StringComparison.OrdinalIgnoreCase));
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
            // GZip文件头特征：1F 8B
            return content.StartsWith("\x1F\x8B");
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
        /// 检测JavaScript混淆特征
        /// </summary>
        private static bool HasJSObfuscationCharacteristics(string content)
        {
            if (string.IsNullOrEmpty(content)) return false;

            // 常见的JS混淆特征
            var obfuscationPatterns = new[]
            {
                @"eval\(.*\)",
                @"escape\(.*\)",
                @"unescape\(.*\)",
                @"fromCharCode\(.*\)",
                @"\x[0-9A-Fa-f]{2}",
                @"\\u[0-9A-Fa-f]{4}",
                @"_0x[0-9a-fA-F]+",
                @"function\(.*\).*\{.*\}",
                @"\[.*\].*\.join\(.*\)"
            };

            return obfuscationPatterns.Any(pattern => 
                Regex.IsMatch(content, pattern, RegexOptions.Multiline));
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