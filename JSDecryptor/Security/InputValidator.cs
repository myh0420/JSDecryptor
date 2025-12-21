using System.Text.RegularExpressions;

namespace JSDecryptor.Security
{
    /// <summary>
    /// 输入验证器
    /// 对所有用户输入进行严格验证和清理
    /// </summary>
    public static class InputValidator
    {
        private static readonly HashSet<string> DangerousFileExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".dll", ".bat", ".cmd", ".ps1", ".sh", ".php", ".asp", ".aspx",
            ".jsp", ".jar", ".war", ".zip", ".rar", ".7z"
        };

        private static readonly HashSet<string> AllowedSchemes = new(StringComparer.OrdinalIgnoreCase)
        {
            "http", "https"
        };

        /// <summary>
        /// 验证URL
        /// </summary>
        public static ValidationResult ValidateUrl(string url)
        {
            var result = new ValidationResult();

            if (string.IsNullOrWhiteSpace(url))
            {
                result.IsValid = false;
                result.Errors.Add("URL不能为空");
                return result;
            }

            // 长度检查
            if (url.Length > 2048)
            {
                result.IsValid = false;
                result.Errors.Add("URL长度超过限制");
                return result;
            }

            // URL格式验证
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                result.IsValid = false;
                result.Errors.Add("URL格式不正确");
                return result;
            }

            // 协议验证
            if (!AllowedSchemes.Contains(uri.Scheme))
            {
                result.IsValid = false;
                result.Errors.Add($"不支持的协议: {uri.Scheme}");
                return result;
            }

            // 本地地址检查
            if (IsLocalOrInternalAddress(uri))
            {
                result.IsValid = false;
                result.Errors.Add("不允许访问本地或内部地址");
                return result;
            }

            // 可疑模式检查
            if (ContainsSuspiciousPatterns(url))
            {
                result.IsValid = false;
                result.Errors.Add("URL包含可疑模式");
                return result;
            }

            result.IsValid = true;
            result.NormalizedValue = uri.ToString();
            return result;
        }

        /// <summary>
        /// 验证文件路径
        /// </summary>
        public static ValidationResult ValidateFilePath(string filePath, string? baseDirectory = null)
        {
            var result = new ValidationResult();

            if (string.IsNullOrWhiteSpace(filePath))
            {
                result.IsValid = false;
                result.Errors.Add("文件路径不能为空");
                return result;
            }
            
            // 路径遍历攻击检查
            if (filePath.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || filePath.Contains("..") || filePath.Contains("~"))
            {
                result.IsValid = false;
                result.Errors.Add("文件路径包含非法字符");
                return result;
            }
            if (!File.Exists(filePath)) {
                result.IsValid = false;
                result.Errors.Add("文件路径包含非法字符");
                return result;
            }
            // 危险文件扩展名检查
            var extension = Path.GetExtension(filePath);
            if (DangerousFileExtensions.Contains(extension))
            {
                result.IsValid = false;
                result.Errors.Add($"不允许的文件类型: {extension}");
                return result;
            }

            // 完整路径验证
            try
            {
                var fullPath = Path.GetFullPath(filePath);
                
                // 如果指定了基础目录，确保路径在基础目录内
                if (!string.IsNullOrEmpty(baseDirectory))
                {
                    var baseFullPath = Path.GetFullPath(baseDirectory);
                    if (!fullPath.StartsWith(baseFullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        result.IsValid = false;
                        result.Errors.Add("文件路径超出允许范围");
                        return result;
                    }
                }

                result.NormalizedValue = fullPath;
                result.IsValid = true;
            }
            catch (Exception ex)
            {
                result.IsValid = false;
                result.Errors.Add($"文件路径验证失败: {GetSafeErrorMessage(ex)}");
            }

            return result;
        }

        /// <summary>
        /// 验证内容输入
        /// </summary>
        public static ValidationResult ValidateContent(string content, int maxLength = 10 * 1024 * 1024) // 默认10MB
        {
            var result = new ValidationResult();

            if (content == null)
            {
                result.IsValid = false;
                result.Errors.Add("内容不能为null");
                return result;
            }

            // 长度检查
            if (content.Length > maxLength)
            {
                result.IsValid = false;
                result.Errors.Add($"内容长度超过限制 ({maxLength} 字节)");
                return result;
            }

            // 二进制内容检查
            if (IsLikelyBinaryContent(content))
            {
                result.IsValid = false;
                result.Errors.Add("内容可能是二进制数据，不支持处理");
                return result;
            }

            // 可疑脚本检查
            if (ContainsDangerousScripts(content))
            {
                result.IsValid = false;
                result.Errors.Add("内容包含可疑脚本");
                return result;
            }

            result.IsValid = true;
            result.NormalizedValue = content;
            return result;
        }

        /// <summary>
        /// 验证目录路径
        /// </summary>
        public static ValidationResult ValidateDirectoryPath(string directoryPath, bool allowCreate = false)
        {
            var result = new ValidationResult();

            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                result.IsValid = false;
                result.Errors.Add("目录路径不能为空");
                return result;
            }

            try
            {
                var fullPath = Path.GetFullPath(directoryPath);
                
                // 路径遍历检查
                if (fullPath.Contains("..") || fullPath.Contains("//") || fullPath.Contains("\\\\"))
                {
                    result.IsValid = false;
                    result.Errors.Add("目录路径包含非法字符");
                    return result;
                }

                // 检查目录是否存在或是否可以创建
                if (!Directory.Exists(fullPath))
                {
                    if (!allowCreate)
                    {
                        result.IsValid = false;
                        result.Errors.Add("目录不存在");
                        return result;
                    }

                    // 尝试创建目录
                    try
                    {
                        Directory.CreateDirectory(fullPath);
                    }
                    catch (Exception ex)
                    {
                        result.IsValid = false;
                        result.Errors.Add($"无法创建目录: {GetSafeErrorMessage(ex)}");
                        return result;
                    }
                }

                result.NormalizedValue = fullPath;
                result.IsValid = true;
            }
            catch (Exception ex)
            {
                result.IsValid = false;
                result.Errors.Add($"目录路径验证失败: {GetSafeErrorMessage(ex)}");
            }

            return result;
        }

        /// <summary>
        /// 检查是否为本地或内部地址
        /// </summary>
        private static bool IsLocalOrInternalAddress(Uri uri)
        {
            var host = uri.Host.ToLowerInvariant();
            
            // 本地主机
            if (host == "localhost" || host == "127.0.0.1" || host == "::1")
                return true;

            // 私有网络地址
            if (host.EndsWith(".local") || host.EndsWith(".internal"))
                return true;

            // IPv4私有地址范围
            if (uri.HostNameType == UriHostNameType.IPv4)
            {
                var parts = host.Split('.');
                if (parts.Length == 4)
                {
                    var first = int.Parse(parts[0]);
                    var second = int.Parse(parts[1]);
                    
                    // 10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16
                    if (first == 10 ||
                        (first == 172 && second >= 16 && second <= 31) ||
                        (first == 192 && second == 168))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 检查是否包含可疑模式
        /// </summary>
        private static bool ContainsSuspiciousPatterns(string input)
        {
            var suspiciousPatterns = new[]
            {
                @"\.\./", // 路径遍历
                @"\.\.\\", // Windows路径遍历
                @"file://", // 文件协议
                @"javascript:", // JavaScript协议
                @"data:", // 数据协议
                @"vbscript:", // VBScript协议
                @"<\s*script", // 脚本标签
                @"on\w+\s*=", // 事件处理器
                @"\bexec\b", // 执行命令
                @"\bsystem\b", // 系统调用
                @"\bshell\b" // Shell命令
            };

            return suspiciousPatterns.Any(pattern => Regex.IsMatch(input, pattern, RegexOptions.IgnoreCase));
        }

        /// <summary>
        /// 检查是否为二进制内容
        /// </summary>
        private static bool IsLikelyBinaryContent(string content)
        {
            if (string.IsNullOrEmpty(content))
                return false;

            // 检查空字符比例
            var nullCount = content.Count(c => c == '\0');
            if (nullCount > content.Length * 0.05) // 超过5%为空字符
                return true;

            // 检查非打印字符比例
            var nonPrintableCount = content.Count(c => char.IsControl(c) && c != '\r' && c != '\n' && c != '\t');
            if (nonPrintableCount > content.Length * 0.3) // 超过30%为非打印字符
                return true;

            return false;
        }

        /// <summary>
        /// 检查是否包含危险脚本
        /// </summary>
        private static bool ContainsDangerousScripts(string content)
        {
            var dangerousPatterns = new[]
            {
                @"<script[^>]*>.*?</script>", // 脚本标签
                @"javascript:", // JavaScript协议
                @"on\w+\s*=\s*['""].*?['""]", // 内联事件处理器
                @"eval\s*\(", // eval函数
                @"document\.write", // 直接写入文档
                @"innerHTML\s*=", // 设置innerHTML
                @"outerHTML\s*=", // 设置outerHTML
                @"setTimeout\s*\([^,]*,\s*0\)", // 立即执行
                @"setInterval\s*\([^,]*,\s*\d+\)" // 定时执行
            };

            return dangerousPatterns.Any(pattern => Regex.IsMatch(content, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline));
        }

        /// <summary>
        /// 获取安全的错误消息（不泄露敏感信息）
        /// </summary>
        public static string GetSafeErrorMessage(Exception ex)
        {
            if (ex == null)
                return "发生未知错误";

            // 返回通用错误消息，不包含堆栈跟踪等敏感信息
            return ex switch
            {
                SecurityException => "安全验证失败",
                UnauthorizedAccessException => "访问被拒绝",
                FileNotFoundException => "文件未找到",
                DirectoryNotFoundException => "目录未找到",
                PathTooLongException => "路径过长",
                IOException => "IO操作失败",
                _ => "操作失败，请检查输入参数"
            };
        }
        /// <summary>
        /// 安全地执行操作
        /// </summary>
        public static async Task<SafeOperationResult<T>> ExecuteSafelyAsync<T>(Func<Task<T>> operation, string operationName)
        {
            try
            {
                var result = await operation();
                return SafeOperationResult<T>.Success(result);
            }
            catch (Exception ex)
            {
                var userMessage = SecureExceptionHandler.GetSafeUserMessage(ex, operationName);
                var detailedMessage = SecureExceptionHandler.GetDetailedErrorMessage(ex, operationName);
                return SafeOperationResult<T>.Fail(userMessage, detailedMessage);
            }
        }

        /// <summary>
        /// 安全地执行操作
        /// </summary>
        public static SafeOperationResult ExecuteSafely(Action operation, string operationName)
        {
            try
            {
                operation();
                return SafeOperationResult.Success();
            }
            catch (Exception ex)
            {
                var userMessage = SecureExceptionHandler.GetSafeUserMessage(ex, operationName);
                var detailedMessage = SecureExceptionHandler.GetDetailedErrorMessage(ex, operationName);
                return SafeOperationResult.Fail(userMessage, detailedMessage);
            }
        }
    }

    /// <summary>
    /// 验证结果
    /// </summary>
    public class ValidationResult
    {
        public bool IsValid { get; set; }
        public string NormalizedValue { get; set; } = string.Empty;
        public List<string> Errors { get; set; } = [];

        public override string ToString()
        {
            return IsValid ? "验证通过" : $"验证失败: {string.Join("; ", Errors)}";
        }
    }
    /// <summary>
    /// 安全操作结果
    /// </summary>
    public class SafeOperationResult
    {
        public bool IsSuccess { get; }
        public string? UserMessage { get; }
        public string? DetailedMessage { get; }

        protected SafeOperationResult(bool _success, string? userMessage, string? detailedMessage)
        {
            IsSuccess = _success;
            UserMessage = userMessage;
            DetailedMessage = detailedMessage;
        }

        public static SafeOperationResult Success() => new(true, null, null);
        public static SafeOperationResult Fail(string userMessage, string detailedMessage) =>
            new(false, userMessage, detailedMessage);
    }

    /// <summary>
    /// 带数据的安操作结果
    /// </summary>
    public class SafeOperationResult<T> : SafeOperationResult
    {
        public T? Data { get; }

        private SafeOperationResult(bool success, T? data, string? userMessage, string? detailedMessage)
            : base(success, userMessage, detailedMessage)
        {
            Data = data;
        }

        public static SafeOperationResult<T> Success(T data) =>
            new(true, data, null, null);

        public static new SafeOperationResult<T> Fail(string userMessage, string detailedMessage) =>
            new(false, default, userMessage, detailedMessage);
    }
}