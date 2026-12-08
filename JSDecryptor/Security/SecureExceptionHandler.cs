using JSDecryptor.Utils;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Security
{
    /// <summary>
    /// 安全异常处理器
    /// 确保错误信息不泄露敏感信息
    /// </summary>
    public static class SecureExceptionHandler
    {
        /// <summary>
        /// 处理异常并返回安全错误消息
        /// </summary>
        public static SecureExceptionResult HandleException(Exception ex, string operationName = "操作")
        {
            var result = new SecureExceptionResult
            {
                OperationName = operationName,
                OriginalExceptionType = ex.GetType().Name,
                Timestamp = DateTime.UtcNow,
                // 根据异常类型提供安全的用户消息
                UserMessage = GetSafeUserMessage(ex, operationName),

                // 记录详细错误信息（仅用于内部日志）
                InternalErrorMessage = GetInternalErrorMessage(ex),

                // 记录错误ID用于跟踪
                ErrorId = GenerateErrorId()
            };

            return result;
        }

        /// <summary>
        /// 获取安全的用户消息
        /// </summary>
        public static string GetSafeUserMessage(Exception ex, string operationName)
        {
            return ex switch
            {
                SecurityException => "安全验证失败，请检查输入参数",
                UnauthorizedAccessException => "访问被拒绝，请检查文件权限",
                FileNotFoundException => "文件未找到，请检查文件路径",
                DirectoryNotFoundException => "目录未找到，请检查目录路径",
                IOException => "文件操作失败，请重试或检查文件状态",
                ArgumentException argEx when argEx is ArgumentNullException
            => "必需参数为空，请提供所有必需参数",
                ArgumentException => "输入参数无效，请检查参数格式",
                //ArgumentNullException => "必需参数为空，请提供所有必需参数",
                NotSupportedException => "不支持的操作类型",
                TimeoutException => "操作超时，请重试",
                System.Net.Http.HttpRequestException => "网络请求失败，请检查网络连接",
                System.Net.WebException => "网络操作失败，请检查URL和网络连接",
                _ => $"{operationName}失败，请重试或联系支持人员"
            };
        }

        /// <summary>
        /// 获取安全的用户消息（增强版）
        /// </summary>
        public static string GetSafeUserMessageSuggest(Exception ex, string operationName)
        {
            // 首先检查特定的异常类型
            if (ex is SecurityException)
                return "安全验证失败，请检查输入参数";

            if (ex is UnauthorizedAccessException)
                return "访问被拒绝，请检查文件权限";

            if (ex is FileNotFoundException)
                return "文件未找到，请检查文件路径";

            if (ex is DirectoryNotFoundException)
                return "目录未找到，请检查目录路径";

            if (ex is IOException)
                return "文件操作失败，请重试或检查文件状态";

            if (ex is ArgumentNullException)
                return "必需参数为空，请提供所有必需参数";

            if (ex is ArgumentException)
                return "输入参数无效，请检查参数格式";

            if (ex is NotSupportedException)
                return "不支持的操作类型";

            if (ex is TimeoutException)
                return "操作超时，请重试";

            if (ex is System.Net.Http.HttpRequestException)
                return "网络请求失败，请检查网络连接";

            if (ex is System.Net.WebException)
                return "网络操作失败，请检查URL和网络连接";

            // 对于未知异常，提供通用消息
            return $"{operationName}失败，请重试或联系支持人员";
        }

        /// <summary>
        /// 获取详细的错误信息（用于日志记录）
        /// </summary>
        public static string GetDetailedErrorMessage(Exception ex, string operationName)
        {
            var message = $"{operationName}失败: {ex.GetType().Name}";

            if (!string.IsNullOrEmpty(ex.Message))
            {
                message += $": {ex.Message}";
            }

            // 包含内部异常信息
            if (ex.InnerException != null)
            {
                message += $" -> {ex.InnerException.GetType().Name}";
                if (!string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    message += $": {ex.InnerException.Message}";
                }
            }

            return message;
        }

        /// <summary>
        /// 获取内部错误消息（仅用于日志记录）
        /// </summary>
        private static string GetInternalErrorMessage(Exception ex)
        {
            var sb = new StringBuilder();
            var currentEx = ex;
            var depth = 0;

            while (currentEx != null && depth < 5) // 限制递归深度
            {
                if (depth > 0)
                    sb.AppendLine($"Inner Exception [{depth}]:");
                
                sb.AppendLine($"Type: {currentEx.GetType().FullName}");
                sb.AppendLine($"Message: {SanitizeErrorMessage(currentEx.Message)}");
                sb.AppendLine($"Stack Trace: {SanitizeStackTrace(currentEx?.StackTrace??string.Empty)}");
                
                currentEx = currentEx?.InnerException;
                depth++;
            }

            return sb.ToString();
        }

        /// <summary>
        /// 清理错误消息中的敏感信息
        /// </summary>
        private static string SanitizeErrorMessage(string message)
        {
            if (string.IsNullOrEmpty(message))
                return string.Empty;

            // 移除可能包含敏感信息的路径
            message = Regex.Replace(message, @"[A-Za-z]:\\[^\s]+", "[PATH]");
            message = Regex.Replace(message, @"/[^\s]+", "[PATH]");
            
            // 移除可能的密钥信息
            message = Regex.Replace(message, @"key\s*=\s*[^\s]+", "key=[REDACTED]");
            message = Regex.Replace(message, @"password\s*=\s*[^\s]+", "password=[REDACTED]");
            message = Regex.Replace(message, @"connection string\s*=\s*[^\s]+", "connection string=[REDACTED]");

            return message;
        }

        /// <summary>
        /// 清理堆栈跟踪中的敏感信息
        /// </summary>
        private static string SanitizeStackTrace(string stackTrace)
        {
            if (string.IsNullOrEmpty(stackTrace))
                return string.Empty;

            // 移除文件路径信息
            stackTrace = Regex.Replace(stackTrace, @"in [A-Za-z]:\\[^\r\n]+", "in [FILE_PATH]");
            stackTrace = Regex.Replace(stackTrace, @"in /[^\r\n]+", "in [FILE_PATH]");
            
            // 移除行号信息
            stackTrace = Regex.Replace(stackTrace, @":line \d+", ":line [LINE_NUMBER]");

            return stackTrace;
        }

        /// <summary>
        /// 生成错误ID
        /// </summary>
        private static string GenerateErrorId()
        {
            return Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        }

        /// <summary>
        /// 记录安全异常到日志
        /// </summary>
        public static void LogSecureException(SecureExceptionResult result, ILogger? logger = null)
        {
            var logMessage = new StringBuilder();
            logMessage.AppendLine($"安全异常处理 - 错误ID: {result.ErrorId}");
            logMessage.AppendLine($"操作: {result.OperationName}");
            logMessage.AppendLine($"用户消息: {result.UserMessage}");
            logMessage.AppendLine($"异常类型: {result.OriginalExceptionType}");
            logMessage.AppendLine($"时间: {result.Timestamp:yyyy-MM-dd HH:mm:ss}");
            logMessage.AppendLine("内部错误详情:");
            logMessage.AppendLine(result.InternalErrorMessage);

            if (logger != null)
            {
                logger.Error(logMessage.ToString());
            }
            else
            {
                // 如果没有提供日志器，输出到控制台（生产环境中应该使用日志文件）
                Console.WriteLine($"[SECURE_ERROR] {logMessage}");
            }
        }
    }

    /// <summary>
    /// 安全异常结果
    /// </summary>
    public class SecureExceptionResult
    {
        public string ErrorId { get; set; } = string.Empty;
        public string OperationName { get; set; } = string.Empty;
        public string UserMessage { get; set; } = string.Empty;
        public string InternalErrorMessage { get; set; } = string.Empty;
        public string OriginalExceptionType { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }

        public override string ToString()
        {
            return $"错误ID: {ErrorId} - {UserMessage}";
        }
    }
}