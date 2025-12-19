using System.Text.Json.Serialization;

namespace JSDecryptor.Models
{
    /// <summary>
    /// 解密结果类
    /// 包含解密过程的所有相关信息
    /// </summary>
    public class DecryptionResult
    {
        /// <summary>
        /// 解密是否成功
        /// </summary>
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        /// <summary>
        /// 解密后的内容
        /// </summary>
        [JsonPropertyName("decryptedContent")]
        public string DecryptedContent { get; set; } = string.Empty;

        /// <summary>
        /// 原始加密内容
        /// </summary>
        [JsonPropertyName("originalContent")]
        public string OriginalContent { get; set; } = string.Empty;

        /// <summary>
        /// 检测到的加密类型
        /// </summary>
        [JsonPropertyName("encryptionType")]
        public string EncryptionType { get; set; } = "Unknown";

        /// <summary>
        /// 使用的解密方法
        /// </summary>
        [JsonPropertyName("decryptionMethod")]
        public string DecryptionMethod { get; set; } = string.Empty;

        /// <summary>
        /// 错误信息（如果解密失败）
        /// </summary>
        [JsonPropertyName("errorMessage")]
        public string ErrorMessage { get; set; } = string.Empty;

        /// <summary>
        /// 解密耗时（毫秒）
        /// </summary>
        [JsonPropertyName("elapsedTime")]
        public long ElapsedTime { get; set; }

        /// <summary>
        /// 元数据信息
        /// </summary>
        [JsonPropertyName("metadata")]
        public Dictionary<string, object> Metadata { get; set; } = new Dictionary<string, object>();

        /// <summary>
        /// 创建成功的结果
        /// </summary>
        public static DecryptionResult SuccessResult(string content, string encryptionType, string method)
        {
            return new DecryptionResult
            {
                Success = true,
                DecryptedContent = content,
                EncryptionType = encryptionType,
                DecryptionMethod = method
            };
        }

        /// <summary>
        /// 创建失败的结果
        /// </summary>
        public static DecryptionResult FailureResult(string error, string encryptionType = "Unknown")
        {
            return new DecryptionResult
            {
                Success = false,
                ErrorMessage = error,
                EncryptionType = encryptionType
            };
        }

        /// <summary>
        /// 添加元数据
        /// </summary>
        public void AddMetadata(string key, object value)
        {
            Metadata[key] = value;
        }
    }
}