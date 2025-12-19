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
        public async Task<SecureProcessResult> ProcessUrlSecurelyAsync(string url, string? outputDirectory = null)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new SecureProcessResult { SourceUrl = url };

            try
            {
                // 1. 输入验证
                var urlValidation = InputValidator.ValidateUrl(url);
                if (!urlValidation.IsValid)
                {
                    result.Success = false;
                    result.ErrorMessage = $"URL验证失败: {string.Join("; ", urlValidation.Errors)}";
                    return result;
                }

                // 2. 输出目录验证和准备
                string? safeOutputDirectory = null;
                if (!string.IsNullOrEmpty(outputDirectory))
                {
                    var dirValidation = InputValidator.ValidateDirectoryPath(outputDirectory, true);
                    if (!dirValidation.IsValid)
                    {
                        result.Success = false;
                        result.ErrorMessage = $"输出目录验证失败: {string.Join("; ", dirValidation.Errors)}";
                        return result;
                    }
                    safeOutputDirectory = dirValidation.NormalizedValue;
                }
                else
                {
                    // 创建安全的工作空间
                    safeOutputDirectory = _fileSecurity.CreateSecureWorkspace($"url_processing_{DateTime.Now:yyyyMMdd_HHmmss}");
                }

                // 3. 获取URL对应的密钥
                var decryptionKey = _securityConfig.GetKeyForUrl(url);

                // 4. 执行处理
                var processResult = await _core.ProcessUrlOptimizedAsync(url, safeOutputDirectory);
                
                result.InnerResult = processResult;
                result.Success = processResult.Success;
                result.OutputDirectory = safeOutputDirectory;

                if (!processResult.Success)
                {
                    result.ErrorMessage = SecureExceptionHandler.GetSafeUserMessage(
                        new Exception(processResult.ErrorMessage), "URL处理");
                }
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
        public async Task<SecureProcessResult> ProcessFileSecurelyAsync(string filePath, string? outputDirectory = null)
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

                // 4. 输出目录处理
                string? safeOutputDirectory = outputDirectory;
                if (string.IsNullOrEmpty(safeOutputDirectory))
                {
                    safeOutputDirectory = _fileSecurity.CreateSecureWorkspace($"file_processing_{DateTime.Now:yyyyMMdd_HHmmss}");
                }

                // 5. 使用核心处理
                var core = new EnhancedApplicationCore();
                var processResult = await core.ProcessDirectoryOptimizedAsync(
                    Path.GetDirectoryName(fileValidation.NormalizedValue)??string.Empty, 
                    safeOutputDirectory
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
        public async Task<SecureProcessResult> ProcessContentSecurelyAsync(string content, string description = "内容")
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
                var workspace = _fileSecurity.CreateSecureWorkspace($"content_processing_{DateTime.Now:yyyyMMdd_HHmmss}");
                var tempFile = Path.Combine(workspace, "input_content.js");

                // 3. 安全地写入临时文件
                await _fileSecurity.WriteFileSecurelyAsync(tempFile, contentValidation.NormalizedValue);

                // 4. 处理文件
                var fileResult = await ProcessFileSecurelyAsync(tempFile, workspace);
                
                result.InnerResult = fileResult.InnerResult;
                result.Success = fileResult.Success;
                result.OutputDirectory = workspace;
                result.ErrorMessage = fileResult.ErrorMessage;
                result.ErrorId = fileResult.ErrorId;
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