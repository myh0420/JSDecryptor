using JSDecryptor.Utils;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

namespace JSDecryptor.Security
{
    /// <summary>
    /// 跨平台文件系统安全管理器
    /// </summary>
    public partial class FileSystemSecurityManager(ILogger? logger = null)
    {
        private readonly ILogger? _logger = logger ?? new Logger();
        private readonly List<string> _createdWorkspaces = [];
        private bool _disposed = false;

        /// <summary>
        /// 保护目录（跨平台实现）
        /// </summary>
        public void SecureDirectory(string directoryPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(directoryPath))
                    throw new ArgumentException("目录路径不能为空");

                var directory = new DirectoryInfo(directoryPath);
                
                if (!directory.Exists)
                    directory.Create();

                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    SecureDirectoryWindows(directory);
                }
                else
                {
                    SecureDirectoryUnix(directory);
                }

                _logger?.Info($"目录保护完成: {directoryPath}");
            }
            catch (Exception ex)
            {
                _logger?.Error($"保护目录失败: {ex.Message}", ex);
                throw new SecurityException($"保护目录失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Windows 平台目录保护
        /// </summary>
        private void SecureDirectoryWindows(DirectoryInfo directory)
        {
#if NETFRAMEWORK || NETCOREAPP
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                try
                {
                    // Windows 特定的 ACL 设置
                    var directorySecurity = directory.GetAccessControl();

                    // 移除所有继承的权限
                    directorySecurity.SetAccessRuleProtection(true, false);

                    // 获取当前用户
                    var currentUser = WindowsIdentity.GetCurrent().User ?? new SecurityIdentifier("");

                    // 添加当前用户的完全控制权限
                    var accessRule = new FileSystemAccessRule(
                        currentUser,
                        FileSystemRights.FullControl,
                        InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                        PropagationFlags.None,
                        AccessControlType.Allow);

                    directorySecurity.AddAccessRule(accessRule);

                    // 应用设置
                    directory.SetAccessControl(directorySecurity);
                }
                catch (PlatformNotSupportedException)
                {
                    // 回退到基本权限设置
                    SetBasicPermissions(directory);
                }
            }
#endif
        }

        /// <summary>
        /// Unix 平台目录保护（Linux/macOS）
        /// </summary>
        private void SecureDirectoryUnix(DirectoryInfo directory)
        {
            try
            {
                // 在 Unix 系统上使用 chmod 设置权限
                SetUnixPermissions(directory.FullName, "700"); // 只有所有者有读写执行权限
            }
            catch (Exception ex)
            {
                _logger?.Warning($"Unix 权限设置失败: {ex.Message}，使用基本权限");
                SetBasicPermissions(directory);
            }
        }

        /// <summary>
        /// 设置 Unix 系统权限
        /// </summary>
        private void SetUnixPermissions(string path, string permissions)
        {
            try
            {
                // 使用 Process 调用 chmod 命令
                var processStartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "chmod",
                    Arguments = $"{permissions} \"{path}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = System.Diagnostics.Process.Start(processStartInfo);
                if (process != null)
                {
                    process.WaitForExit(5000); // 5秒超时
                    
                    if (process.ExitCode != 0)
                    {
                        var error = process.StandardError.ReadToEnd();
                        throw new InvalidOperationException($"chmod 失败: {error}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.Warning($"调用 chmod 失败: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 基本权限设置（跨平台回退方案）
        /// </summary>
        private void SetBasicPermissions(DirectoryInfo directory)
        {
            // 设置目录为隐藏（仅 Windows）
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                try
                {
                    directory.Attributes |= FileAttributes.Hidden;
                }
                catch (Exception ex)
                {
                    _logger?.Warning($"设置隐藏属性失败: {ex.Message}");
                }
            }

            // 设置只读属性
            try
            {
                directory.Attributes |= FileAttributes.ReadOnly;
            }
            catch (Exception ex)
            {
                _logger?.Warning($"设置只读属性失败: {ex.Message}");
            }

            _logger?.Info($"应用基本权限保护: {directory.FullName}");
        }

        /// <summary>
        /// 锁定目录（跨平台实现）
        /// </summary>
        public void LockdownDirectory(string directoryPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(directoryPath))
                    throw new ArgumentException("目录路径不能为空");

                var directory = new DirectoryInfo(directoryPath);
                
                if (!directory.Exists)
                    return;

                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    LockdownDirectoryWindows(directory);
                }
                else
                {
                    LockdownDirectoryUnix(directory);
                }

                _logger?.Info($"目录锁定完成: {directoryPath}");
            }
            catch (Exception ex)
            {
                _logger?.Error($"锁定目录失败: {ex.Message}", ex);
                throw new SecurityException($"锁定目录失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Windows 平台目录锁定
        /// </summary>
        private void LockdownDirectoryWindows(DirectoryInfo directory)
        {
#if NETFRAMEWORK || NETCOREAPP
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                try
                {
                    var directorySecurity = directory.GetAccessControl();

                    // 移除所有访问规则
                    var rules = directorySecurity.GetAccessRules(true, true, typeof(SecurityIdentifier));
                    foreach (FileSystemAccessRule rule in rules)
                    {
                        directorySecurity.RemoveAccessRule(rule);
                    }

                    // 只允许当前用户读取和执行
                    var currentUser = WindowsIdentity.GetCurrent().User ?? new SecurityIdentifier("");
                    var readExecuteRule = new FileSystemAccessRule(
                        currentUser,
                        FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize,
                        InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                        PropagationFlags.None,
                        AccessControlType.Allow);

                    directorySecurity.AddAccessRule(readExecuteRule);
                    directory.SetAccessControl(directorySecurity);
                }
                catch (PlatformNotSupportedException)
                {
                    // 回退到基本锁定
                    SetBasicLockdown(directory);
                }
            }
#endif
        }

        /// <summary>
        /// Unix 平台目录锁定
        /// </summary>
        private void LockdownDirectoryUnix(DirectoryInfo directory)
        {
            try
            {
                // 设置更严格的权限
                SetUnixPermissions(directory.FullName, "500"); // 所有者只读和执行
            }
            catch (Exception ex)
            {
                _logger?.Warning($"Unix 锁定失败: {ex.Message}，使用基本锁定");
                SetBasicLockdown(directory);
            }
        }

        /// <summary>
        /// 基本锁定（跨平台回退方案）
        /// </summary>
        private void SetBasicLockdown(DirectoryInfo directory)
        {
            // 设置严格的只读属性
            try
            {
                directory.Attributes |= FileAttributes.ReadOnly;
                
                // 递归设置子文件和目录
                foreach (var file in directory.GetFiles("*", SearchOption.AllDirectories))
                {
                    file.Attributes |= FileAttributes.ReadOnly;
                }
                
                foreach (var subDir in directory.GetDirectories("*", SearchOption.AllDirectories))
                {
                    subDir.Attributes |= FileAttributes.ReadOnly;
                }
            }
            catch (Exception ex)
            {
                _logger?.Warning($"基本锁定失败: {ex.Message}");
            }

            _logger?.Info($"应用基本锁定: {directory.FullName}");
        }

        /// <summary>
        /// 验证目录安全性（跨平台）
        /// </summary>
        public static SecurityValidationResult ValidateDirectorySecurity(string directoryPath)
        {
            var result = new SecurityValidationResult { DirectoryPath = directoryPath };

            try
            {
                var directory = new DirectoryInfo(directoryPath);
                
                if (!directory.Exists)
                {
                    result.IsValid = false;
                    result.Errors.Add("目录不存在");
                    return result;
                }

                // 检查基本属性
                result.IsReadOnly = (directory.Attributes & FileAttributes.ReadOnly) != 0;
                
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    result.IsHidden = (directory.Attributes & FileAttributes.Hidden) != 0;
                }

                // 尝试创建测试文件来验证写入权限
                var testFile = Path.Combine(directoryPath, $"security_test_{Guid.NewGuid()}.tmp");
                try
                {
                    File.WriteAllText(testFile, "test");
                    result.CanWrite = true;
                    File.Delete(testFile);
                }
                catch (UnauthorizedAccessException)
                {
                    result.CanWrite = false;
                }

                // 验证结果
                result.IsValid = !result.CanWrite; // 如果不能写入，则认为安全
                
                if (result.CanWrite)
                {
                    result.Errors.Add("目录具有写入权限，可能存在安全风险");
                }

                result.CheckedAt = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                result.IsValid = false;
                result.Errors.Add($"安全检查失败: {ex.Message}");
            }

            return result;
        }

        /// <summary>
        /// 创建安全临时目录（跨平台）
        /// </summary>
        public string CreateSecureTempDirectory()
        {
            var tempPath = Path.Combine(FileHelper.GetDefaultOutputRoot(), $"jsdecryptor_{Guid.NewGuid()}");
            
            try
            {
                Directory.CreateDirectory(tempPath);
                SecureDirectory(tempPath);
                
                _logger?.Info($"创建安全临时目录: {tempPath}");
                return tempPath;
            }
            catch (Exception ex)
            {
                _logger?.Error($"创建安全临时目录失败: {ex.Message}", ex);
                throw new SecurityException($"创建安全临时目录失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 安全删除目录（跨平台）
        /// </summary>
        public void SecureDeleteDirectory(string directoryPath)
        {
            try
            {
                if (!Directory.Exists(directoryPath))
                    return;

                // 首先移除保护
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    try
                    {
                        var directory = new DirectoryInfo(directoryPath);
                        directory.Attributes &= ~FileAttributes.ReadOnly;
                        
                        // 递归移除只读属性
                        foreach (var file in directory.GetFiles("*", SearchOption.AllDirectories))
                        {
                            file.Attributes &= ~FileAttributes.ReadOnly;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.Warning($"移除只读属性失败: {ex.Message}");
                    }
                }

                // 安全删除
                Directory.Delete(directoryPath, true);
                
                _logger?.Info($"安全删除目录: {directoryPath}");
            }
            catch (Exception ex)
            {
                _logger?.Error($"安全删除目录失败: {ex.Message}", ex);
                throw new SecurityException($"安全删除目录失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 创建安全工作空间
        /// </summary>
        public string CreateSecureWorkspace(string? workspaceName = null)
        {
            try
            {
                workspaceName ??= $"secure_workspace_{Guid.NewGuid()}";
                // 不要用系统临时目录：它默认落在 C 盘，解密产物会被写进系统盘。
                var workspacePath = Path.Combine(FileHelper.GetDefaultOutputRoot(), "JSDecryptor", workspaceName);

                // 确保目录存在
                Directory.CreateDirectory(workspacePath);

                // 保护目录
                SecureDirectory(workspacePath);

                // 记录工作空间
                _createdWorkspaces.Add(workspacePath);

                _logger?.Info($"创建安全工作空间: {workspacePath}");
                return workspacePath;
            }
            catch (Exception ex)
            {
                _logger?.Error($"创建安全工作空间失败: {ex.Message}", ex);
                throw new SecurityException($"创建安全工作空间失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 验证和规范化路径
        /// </summary>
        public static PathValidationResult ValidateAndNormalizePath(string path, PathType pathType)
        {
            var result = new PathValidationResult { OriginalPath = path, PathType = pathType };

            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    result.Errors.Add("路径不能为空");
                    return result;
                }

                // 规范化路径
                var normalizedPath = Path.GetFullPath(path);
                result.NormalizedValue = normalizedPath;

                // 检查路径遍历攻击
                if (path.Contains("..") || path.Contains('~') ||
                    path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                {
                    result.Warnings.Add("路径包含可能的安全风险字符");
                }

                // 根据路径类型进行验证
                switch (pathType)
                {
                    case PathType.File:
                        if (!File.Exists(normalizedPath))
                        {
                            result.Errors.Add("文件不存在");
                        }
                        else
                        {
                            // 检查文件大小
                            var fileInfo = new FileInfo(normalizedPath);
                            if (fileInfo.Length > 100 * 1024 * 1024) // 100MB
                            {
                                result.Warnings.Add("文件大小超过100MB，可能会影响性能");
                            }
                        }
                        break;

                    case PathType.Directory:
                        if (!Directory.Exists(normalizedPath))
                        {
                            result.Errors.Add("目录不存在");
                        }
                        break;

                    case PathType.FileOrDirectory:
                        if (!File.Exists(normalizedPath) && !Directory.Exists(normalizedPath))
                        {
                            result.Errors.Add("路径不存在");
                        }
                        break;
                }

                result.IsValid = result.Errors.Count == 0;
            }
            catch (Exception ex)
            {
                result.Errors.Add($"路径验证失败: {ex.Message}");
            }

            return result;
        }

        /// <summary>
        /// 安全读取文件
        /// </summary>
        public async Task<string> ReadFileSecurelyAsync(string filePath)
        {
            try
            {
                // 验证文件路径
                var validation = ValidateAndNormalizePath(filePath, PathType.File);
                if (!validation.IsValid)
                {
                    throw new SecurityException($"文件路径无效: {string.Join("; ", validation.Errors)}");
                }

                // 检查文件权限
                if (!CanReadFile(validation.NormalizedValue))
                {
                    throw new UnauthorizedAccessException("没有读取文件的权限");
                }

                // 使用安全的方式读取文件
                return await File.ReadAllTextAsync(validation.NormalizedValue);
            }
            catch (Exception ex)
            {
                _logger?.Error($"安全读取文件失败: {ex.Message}", ex);
                throw new SecurityException($"安全读取文件失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 安全写入文件
        /// </summary>
        public async Task WriteFileSecurelyAsync(string filePath, string content)
        {
            try
            {
                // 验证目录路径
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    var dirValidation = ValidateAndNormalizePath(directory, PathType.Directory);
                    if (!dirValidation.IsValid)
                    {
                        throw new SecurityException($"目录路径无效: {string.Join("; ", dirValidation.Errors)}");
                    }
                }

                // 检查写入权限
                if (File.Exists(filePath) && !CanWriteFile(filePath))
                {
                    throw new UnauthorizedAccessException("没有写入文件的权限");
                }

                // 使用安全的方式写入文件
                var tempFile = filePath + ".tmp";
                await File.WriteAllTextAsync(tempFile, content);

                // 原子性替换文件
                if (File.Exists(filePath))
                {
                    // SecureFile 会把文件设为只读；不清除只读属性，File.Replace 会直接抛
                    // UnauthorizedAccessException，导致同一个输出文件第二次写入永远失败。
                    var attributes = File.GetAttributes(filePath);
                    if ((attributes & FileAttributes.ReadOnly) != 0)
                        File.SetAttributes(filePath, attributes & ~FileAttributes.ReadOnly);

                    File.Replace(tempFile, filePath, null);
                }
                else
                {
                    File.Move(tempFile, filePath, overwrite: true);
                }

                // 保护文件
                SecureFile(filePath);
            }
            catch (Exception ex)
            {
                _logger?.Error($"安全写入文件失败: {ex.Message}", ex);
                throw new SecurityException($"安全写入文件失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 保护文件
        /// </summary>
        private void SecureFile(string filePath)
        {
            try
            {
                var fileInfo = new FileInfo(filePath);

                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    // Windows: 设置只读属性
                    fileInfo.Attributes |= FileAttributes.ReadOnly;
                }
                else
                {
                    // Unix: 设置权限为 600 (只有所有者可读写)
                    SetUnixPermissions(filePath, "600");
                }
            }
            catch (Exception ex)
            {
                _logger?.Warning($"保护文件失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 检查文件读取权限
        /// </summary>
        private static bool CanReadFile(string filePath)
        {
            try
            {
                using var stream = File.Open(filePath, FileMode.Open, FileAccess.Read);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// 检查文件写入权限
        /// </summary>
        private static bool CanWriteFile(string filePath)
        {
            try
            {
                using var stream = File.Open(filePath, FileMode.Open, FileAccess.Write);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// 获取审计信息
        /// </summary>
        public FileSystemAuditInfo GetAuditInfo()
        {
            return new FileSystemAuditInfo
            {
                WorkspaceCount = _createdWorkspaces.Count,
                ActiveWorkspaces = [.. _createdWorkspaces],
                SecurityLevel = "High",
                LastAuditTime = DateTime.UtcNow
            };
        }

        /// <summary>
        /// 清理工作空间
        /// </summary>
        public void CleanupWorkspace()
        {
            try
            {
                foreach (var workspace in _createdWorkspaces.ToList())
                {
                    try
                    {
                        if (Directory.Exists(workspace))
                        {
                            SecureDeleteDirectory(workspace);
                            _createdWorkspaces.Remove(workspace);
                            _logger?.Info($"清理工作空间: {workspace}");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.Warning($"清理工作空间失败 {workspace}: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.Error($"清理工作空间失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            if (!_disposed)
            {
                CleanupWorkspace();
                _disposed = true;
            }
        }
    }

    /// <summary>
    /// 路径类型
    /// </summary>
    public enum PathType
    {
        File,
        Directory,
        FileOrDirectory
    }

    /// <summary>
    /// 路径验证结果
    /// </summary>
    public class PathValidationResult
    {
        public string OriginalPath { get; set; } = string.Empty;
        public string NormalizedValue { get; set; } = string.Empty;
        public PathType PathType { get; set; }
        public bool IsValid { get; set; }
        public List<string> Errors { get; set; } = [];
        public List<string> Warnings { get; set; } = [];

        public override string ToString()
        {
            return IsValid ?
                $"路径验证通过: {NormalizedValue}" :
                $"路径验证失败: {string.Join("; ", Errors)}";
        }
    }

    /// <summary>
    /// 文件系统审计信息
    /// </summary>
    public partial class FileSystemAuditInfo
    {
        public string BaseWorkingDirectory { get; set; } = string.Empty;
        public List<string> AllowedDirectories { get; set; } = [];
        public string CurrentUser { get; set; } = string.Empty;
        public string MachineName { get; set; } = string.Empty;
        public DateTime AuditTime { get; set; } = DateTime.UtcNow;
        public int WorkspaceCount { get; set; }
        public List<string> ActiveWorkspaces { get; set; } = [];
        public string SecurityLevel { get; set; } = string.Empty;
        public DateTime LastAuditTime { get; set; }
        public override string ToString()
        {
            return $"文件系统审计 - 用户: {CurrentUser}, 机器: {MachineName}, 基础目录: {BaseWorkingDirectory}";
        }
        //public override string ToString()
        //{
        //    return $"文件系统审计 - 工作空间: {WorkspaceCount}, 安全级别: {SecurityLevel}, 时间: {LastAuditTime:yyyy-MM-dd HH:mm:ss}";
        //}
    }
    /// <summary>
    /// 安全异常
    /// </summary>
    //public class SecurityException : Exception
    //{
    //    public SecurityException() { }
    //    public SecurityException(string message) : base(message) { }
    //    public SecurityException(string message, Exception inner) : base(message, inner) { }
    //}

    /// <summary>
    /// 安全验证结果
    /// </summary>
    public class SecurityValidationResult
    {
        public string DirectoryPath { get; set; } = string.Empty;
        public bool IsValid { get; set; }
        public bool IsReadOnly { get; set; }
        public bool IsHidden { get; set; }
        public bool CanWrite { get; set; }
        public DateTime CheckedAt { get; set; }
        public List<string> Errors { get; set; } = [];
        public List<string> Warnings { get; set; } = [];

        public override string ToString()
        {
            return $"目录: {DirectoryPath}\n" +
                   $"有效性: {(IsValid ? "✅ 安全" : "❌ 不安全")}\n" +
                   $"只读: {(IsReadOnly ? "是" : "否")}\n" +
                   $"隐藏: {(IsHidden ? "是" : "否")}\n" +
                   $"可写入: {(CanWrite ? "是 ⚠️" : "否 ✅")}\n" +
                   $"检查时间: {CheckedAt:yyyy-MM-dd HH:mm:ss}\n" +
                   $"错误: {(Errors.Count != 0 ? string.Join("; ", Errors) : "无")}";
        }
    }

    /// <summary>
    /// 控制台日志实现
    /// </summary>
    public class ConsoleLogger : ILogger
    {
        public void Error(string message, Exception? ex = null)
        {
            Console.WriteLine($"[ERROR] {message}");
            if (ex != null) Console.WriteLine($"[ERROR] {ex}");
        }

        public void Debug(string message, Exception? exception = null) => Console.WriteLine($"[Debug] {message}");

        public void Info(string message, Exception? exception = null) => Console.WriteLine($"[INFO] {message}");

        public void Warning(string message, Exception? exception = null) => Console.WriteLine($"[WARN] {message}");

        public void Critical(string message, Exception? exception = null) => Console.WriteLine($"[Critical] {message}");
    }
}