using System.Net;
using System.Net.Sockets;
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
        /// 验证 URL，并在需要真正发起请求前解析域名，拦截“域名解析到内网”的 SSRF 变体。
        /// </summary>
        /// <param name="resolver">可注入的解析器，便于测试；默认使用系统 DNS。</param>
        public static async Task<ValidationResult> ValidateUrlAsync(
            string url,
            Func<string, CancellationToken, Task<IPAddress[]>>? resolver = null,
            CancellationToken cancellationToken = default)
        {
            // 先做字面量校验：协议、可疑模式、IP 地址段都不需要 DNS。
            var result = ValidateUrl(url);
            if (!result.IsValid)
            {
                return result;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return result;
            }

            var host = uri.Host.Trim('[', ']');
            if (IPAddress.TryParse(host, out _))
            {
                // 字面量地址已经在 ValidateUrl 里逐段判断过。
                return result;
            }

            var resolve = resolver ?? ((name, token) => Dns.GetHostAddressesAsync(name, token));
            try
            {
                var addresses = await resolve(host, cancellationToken);
                if (addresses.Any(IsPrivateOrReservedAddress))
                {
                    result.IsValid = false;
                    result.Errors.Add($"域名 {host} 解析到本地或内部地址");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is SocketException or ArgumentException)
            {
                // 解析失败时请求本身也发不出去；这里放行但留下警告，
                // 避免离线环境/临时 DNS 故障把正常 URL 全部判死。
                result.Warnings.Add($"域名 {host} 解析失败，未做内网地址校验");
            }

            return result;
        }

        /// <summary>
        /// 是否包含真正的父目录段（".."），用于路径遍历检查。
        /// 不能用 Contains("..")：文件名里的 a..b 与 UNC 路径都会被误判。
        /// </summary>
        private static bool HasParentDirectorySegment(string path)
        {
            var segments = path.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);

            return segments.Any(segment => segment == "..");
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
            
            // 路径遍历攻击检查：只看目录段是否等于 ".."，文件名里的 "a..b" 不该被误杀。
            if (filePath.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ||
                HasParentDirectorySegment(filePath) ||
                filePath.Contains('~'))
            {
                result.IsValid = false;
                result.Errors.Add("文件路径包含非法字符");
                return result;
            }
            if (!File.Exists(filePath)) {
                result.IsValid = false;
                result.Errors.Add("文件不存在");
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

            // 压缩数据本质上是二进制；解密器需要放行 GZip/Deflate 输入。
            if (IsLikelyBinaryContent(content) && !LooksLikeCompressedPayload(content))
            {
                result.IsValid = false;
                result.Errors.Add("内容可能是二进制数据，不支持处理");
                return result;
            }

            // eval/document.write/innerHTML 等是待分析 JavaScript 的常见语法，
            // 不能作为拒绝理由；这里只记录警告，由调用方决定是否继续。
            result.Warnings.AddRange(FindSuspiciousPatterns(content));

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
                
                // 路径遍历检查：Path.GetFullPath 已把 . 和多余的斜杠规范化，
                // 这里只拒绝真正的 ".." 目录段，避免误伤 my..folder 这类合法名字。
                if (HasParentDirectorySegment(fullPath))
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
            if (host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
                return true;

            // IPv4/IPv6 字面量：逐字节判断环回、私网、链路本地、CGNAT、组播与保留段。
            // 只比较 "127.0.0.1" 会放过 127.0.0.2、0.0.0.0、169.254.169.254 和 [::1] 这些等价入口。
            var literal = host.Trim('[', ']');
            if (IPAddress.TryParse(literal, out var address) && IsPrivateOrReservedAddress(address))
                return true;

            return false;
        }

        /// <summary>
        /// 判断 IP 是否属于不可访问的公网地址（私网/环回/链路本地/保留段）。
        /// 供 URL 校验与 HttpClient 的 ConnectCallback 共用，避免两套判断漂移。
        /// </summary>
        public static bool IsPrivateOrReservedAddress(IPAddress address)
        {
            if (IPAddress.IsLoopback(address))
                return true;

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                var b = address.GetAddressBytes();
                return b[0] == 0                                  // 0.0.0.0/8
                    || b[0] == 10                                 // 10.0.0.0/8
                    || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)  // 172.16.0.0/12
                    || (b[0] == 192 && b[1] == 168)               // 192.168.0.0/16
                    || (b[0] == 169 && b[1] == 254)               // 169.254.0.0/16
                    || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) // 100.64.0.0/10 CGNAT
                    || b[0] >= 224;                               // 组播/保留
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast)
                    return true;

                if (address.IsIPv4MappedToIPv6)
                    return IsPrivateOrReservedAddress(address.MapToIPv4());

                var b = address.GetAddressBytes();
                return (b[0] & 0xFE) == 0xFC                        // fc00::/7 唯一本地地址
                    || (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8); // 2001:db8::/32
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
        /// 找出需要提示的可疑模式。只记录警告，不阻断：
        /// 这些结构本身就是待分析 JavaScript 的常见语法。
        /// </summary>
        private static List<string> FindSuspiciousPatterns(string content)
        {
            var patterns = new (string Pattern, string Name)[]
            {
                (@"<script[^>]*>", "HTML <script> 标签"),
                (@"javascript:", "javascript: 协议"),
                (@"on\w+\s*=\s*['""]", "内联事件处理器"),
                (@"eval\s*\(", "eval 动态执行"),
                (@"document\.write", "document.write"),
                (@"innerHTML\s*=", "innerHTML 赋值"),
                (@"setTimeout\s*\([^,]*,\s*0\)", "setTimeout 0 延时")
            };

            return patterns
                .Where(p => Regex.IsMatch(content, p.Pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline))
                .Select(p => $"检测到 {p.Name}，已放行，请人工确认来源")
                .ToList();
        }

        /// <summary>
        /// 压缩数据以二进制形式出现时，不应被当作“二进制垃圾”拒绝。
        /// </summary>
        private static bool LooksLikeCompressedPayload(string content)
        {
            if (content.Length < 2)
                return false;

            if (content[0] == '\u001F' && content[1] == '\u008B')
                return true;

            return content[0] == '\u0078' && content[1] is '\u0001' or '\u009C' or '\u00DA';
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
        public List<string> Warnings { get; set; } = [];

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