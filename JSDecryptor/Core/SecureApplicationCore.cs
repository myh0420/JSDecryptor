using JSDecryptor.Security;
using JSDecryptor.Utils;
using System.Diagnostics;

namespace JSDecryptor.Core
{
    /// <summary>
    /// 安全应用程序核心
    /// 集成所有安全改进措施的核心处理类
    /// </summary>
    public class SecureApplicationCore : IDisposable
    {
        private readonly EnhancedApplicationCore _core;
        private readonly SecurityConfig _securityConfig;
        private readonly FileSystemSecurityManager _fileSecurity;
        private readonly ILogger _logger;
        private bool _disposed = false;

        public SecureApplicationCore(ILogger? logger = null)
        {
            _securityConfig = new SecurityConfig();
            _fileSecurity = new FileSystemSecurityManager();
            _core = new EnhancedApplicationCore();
            _logger = logger ?? new Logger();
        }

        /// <summary>
        /// 安全地处理URL
        /// </summary>
        public async Task<SecureProcessResult> ProcessUrlSecurelyAsync(
            string url, string? outputDirectory = null, CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new SecureProcessResult { SourceUrl = url };

            try
            {
                // 1. 输入验证（含域名解析到内网的检查）
                var urlValidation = await InputValidator.ValidateUrlAsync(url);
                if (!urlValidation.IsValid)
                {
                    result.Success = false;
                    result.ErrorMessage = $"URL验证失败: {string.Join("; ", urlValidation.Errors)}";
                    return result;
                }

                // 2. 输出目录验证和准备（未指定时创建非系统盘安全工作空间）
                if (!ProcessingDirectoryGuard.TryPrepare(
                        outputDirectory, _fileSecurity, "url_processing",
                        out var safeOutputDirectory, out var directoryError))
                {
                    result.Success = false;
                    result.ErrorMessage = directoryError;
                    return result;
                }

                // 3. 获取URL对应的密钥
                var decryptionKey = _securityConfig.GetKeyForUrl(url);

                // 4. 执行处理（把密钥透传下去，否则第 3 步查到的密钥等于白查）
                var processResult = await _core.ProcessUrlOptimizedAsync(
                    url, safeOutputDirectory, decryptionKey, cancellationToken);
                
                result.InnerResult = processResult;
                result.Success = processResult.Success;
                result.OutputDirectory = safeOutputDirectory;

                if (!processResult.Success)
                {
                    result.ErrorMessage = SecureExceptionHandler.GetSafeUserMessage(
                        new Exception(processResult.ErrorMessage), "URL处理");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // 安全异常处理
                var secureException = SecureExceptionHandler.HandleException(ex, "安全URL处理");
                SecureExceptionHandler.LogSecureException(secureException, _logger);
                
                result.Success = false;
                result.ErrorMessage = secureException.UserMessage;
                result.ErrorId = secureException.ErrorId;
            }
            finally
            {
                stopwatch.Stop();
                result.ProcessingTime = stopwatch.Elapsed;
            }

            return result;
        }

        /// <summary>
        /// 安全地处理文件
        /// </summary>
        public async Task<SecureProcessResult> ProcessFileSecurelyAsync(
            string filePath, string? outputDirectory = null, CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new SecureProcessResult { SourceFile = filePath };

            try
            {
                // 1. 文件路径验证
                var fileValidation = FileSystemSecurityManager.ValidateAndNormalizePath(filePath, PathType.File);
                if (!fileValidation.IsValid)
                {
                    result.Success = false;
                    result.ErrorMessage = $"文件路径验证失败: {string.Join("; ", fileValidation.Errors)}";
                    return result;
                }

                // 2. 读取文件内容
                var fileContent = await _fileSecurity.ReadFileSecurelyAsync(fileValidation.NormalizedValue);

                // 3. 内容验证
                var contentValidation = InputValidator.ValidateContent(fileContent);
                if (!contentValidation.IsValid)
                {
                    result.Success = false;
                    result.ErrorMessage = $"文件内容验证失败: {string.Join("; ", contentValidation.Errors)}";
                    return result;
                }

                // 4. 输出目录处理（显式传入时先校验，未传时用安全工作空间）
                if (!ProcessingDirectoryGuard.TryPrepare(
                        outputDirectory, _fileSecurity, "file_processing",
                        out var safeOutputDirectory, out var directoryError))
                {
                    result.Success = false;
                    result.ErrorMessage = directoryError;
                    return result;
                }

                // 5. 使用核心处理：只处理这一个文件，不能把同目录的其它文件一起改写
                var processResult = await _core.ProcessFileOptimizedAsync(
                    fileValidation.NormalizedValue,
                    safeOutputDirectory,
                    cancellationToken: cancellationToken
                );

                result.InnerResult = processResult;
                result.Success = processResult.Success;
                result.OutputDirectory = safeOutputDirectory;

                if (!processResult.Success)
                {
                    result.ErrorMessage = SecureExceptionHandler.GetSafeUserMessage(
                        new Exception(processResult.ErrorMessage), "文件处理");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                var secureException = SecureExceptionHandler.HandleException(ex, "安全文件处理");
                SecureExceptionHandler.LogSecureException(secureException, _logger);
                
                result.Success = false;
                result.ErrorMessage = secureException.UserMessage;
                result.ErrorId = secureException.ErrorId;
            }
            finally
            {
                stopwatch.Stop();
                result.ProcessingTime = stopwatch.Elapsed;
            }

            return result;
        }

        /// <summary>
        /// 安全地处理内容
        /// </summary>
        public async Task<SecureProcessResult> ProcessContentSecurelyAsync(
            string content, CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new SecureProcessResult();

            try
            {
                // 1. 内容验证
                var contentValidation = InputValidator.ValidateContent(content);
                if (!contentValidation.IsValid)
                {
                    result.Success = false;
                    result.ErrorMessage = $"内容验证失败: {string.Join("; ", contentValidation.Errors)}";
                    return result;
                }

                // 2. 创建安全的工作空间
                if (!ProcessingDirectoryGuard.TryPrepare(
                        null, _fileSecurity, "content_processing",
                        out var workspace, out var directoryError))
                {
                    result.Success = false;
                    result.ErrorMessage = directoryError;
                    return result;
                }

                // 4. 直接处理内存内容。原先复用 ProcessFileSecurelyAsync 时，输入目录和输出目录
                //    都是 workspace，输出目录会被当成“上次的产物”排除，一个文件都处理不到。
                var processed = await _core.ProcessContentAsync(
                    contentValidation.NormalizedValue, "内存内容", cancellationToken: cancellationToken);

                result.InnerResult = processed;
                result.Success = processed.Success;
                result.OutputDirectory = workspace;
                result.ErrorMessage = processed.ErrorMessage;

                if (processed.Success)
                {
                    await _fileSecurity.WriteFileSecurelyAsync(
                        Path.Combine(workspace, "output.js"),
                        processed.FinalContent);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                var secureException = SecureExceptionHandler.HandleException(ex, "安全内容处理");
                SecureExceptionHandler.LogSecureException(secureException, _logger);
                
                result.Success = false;
                result.ErrorMessage = secureException.UserMessage;
                result.ErrorId = secureException.ErrorId;
            }
            finally
            {
                stopwatch.Stop();
                result.ProcessingTime = stopwatch.Elapsed;
            }

            return result;
        }

        /// <summary>
        /// 添加URL密钥
        /// </summary>
        public void AddKeyForUrl(string url, string key)
        {
            try
            {
                var urlValidation = InputValidator.ValidateUrl(url);
                if (!urlValidation.IsValid)
                {
                    throw new SecurityException($"URL验证失败: {string.Join("; ", urlValidation.Errors)}");
                }

                _securityConfig.AddKeyForUrl(urlValidation.NormalizedValue, key);
            }
            catch (Exception ex)
            {
                var secureException = SecureExceptionHandler.HandleException(ex, "添加URL密钥");
                throw new SecurityException(secureException.UserMessage);
            }
        }

        /// <summary>
        /// 生成随机密钥
        /// </summary>
        public static string GenerateRandomKey(int length = 32)
        {
            return SecurityConfig.GenerateRandomKey(length);
        }

        /// <summary>
        /// 获取安全审计信息
        /// </summary>
        public SecurityAuditInfo GetSecurityAuditInfo()
        {
            //return new SecurityAuditInfo
            //{
            //    FileSystemInfo = _fileSecurity.GetAuditInfo(),
            //    KeyStoreInfo = _securityConfig.GetKeyInfo(),
            //    AuditTime = DateTime.UtcNow
            //};
            var keyInfo = _securityConfig.GetKeyInfo();
            var keyStats = _securityConfig.GetKeyStatistics();
            return new SecurityAuditInfo
            {
                FileSystemInfo = _fileSecurity.GetAuditInfo(),
                KeyStoreInfo = new Dictionary<string, object>
                {
                    ["KeyCount"] = keyInfo.Count,
                    ["KeyStatistics"] = keyStats,
                    ["Keys"] = keyInfo
                },
                AuditTime = DateTime.UtcNow
            };
        }

        /// <summary>
        /// 清理资源
        /// </summary>
        public void Cleanup()
        {
            try
            {
                _fileSecurity.CleanupWorkspace();
            }
            catch (Exception ex)
            {
                _logger?.Warning($"清理资源时发生错误: {InputValidator.GetSafeErrorMessage(ex)}");
            }
        }

        //public void Dispose()
        //{
        //    if (!_disposed)
        //    {
        //        Cleanup();
        //        _fileSecurity?.Dispose();
        //        _disposed = true;
        //    }
        //}
        ~SecureApplicationCore()
        {
            Dispose(false);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);  // 阻止终结器调用
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;

            if (disposing)
            {

                Cleanup();
                _fileSecurity?.Dispose();
                _core?.Dispose();
                _disposed = true;
                // 释放托管资源
            }

            // 释放非托管资源
            _disposed = true;
        }
    }

    /// <summary>
    /// 安全处理结果
    /// </summary>
    public class SecureProcessResult
    {
        public string SourceUrl { get; set; } = string.Empty;
        public string SourceFile { get; set; } = string.Empty;
        public string OutputDirectory { get; set; } = string.Empty;
        public object InnerResult { get; set; } = new();
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public string ErrorId { get; set; } = string.Empty;
        public TimeSpan ProcessingTime { get; set; }

        public override string ToString()
        {
            return Success ? 
                $"处理成功 - 耗时: {ProcessingTime.TotalSeconds:F2}秒" :
                $"处理失败 ({ErrorId}): {ErrorMessage}";
        }
    }

    /// <summary>
    /// 安全审计信息
    /// </summary>
    public class SecurityAuditInfo
    {
        public FileSystemAuditInfo FileSystemInfo { get; set; } = new();
        public Dictionary<string, object> KeyStoreInfo { get; set; } = [];
        public DateTime AuditTime { get; set; }

        public override string ToString()
        {
            return $"安全审计 - 时间: {AuditTime:yyyy-MM-dd HH:mm:ss}, 密钥数量: {KeyStoreInfo.Count}";
        }
    }
}