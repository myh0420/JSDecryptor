using System.Text;
using System.IO;

namespace JSDecryptor.Utils
{
    /// <summary>
    /// 文件操作工具类
    /// 提供安全的文件读写操作和目录管理
    /// </summary>
    public static class FileHelper
    {
        /// <summary>
        /// 单个脚本文件的默认读取上限：64MB。与目录批量的跳过阈值保持一致。
        /// </summary>
        public const long DefaultMaxScriptBytes = 64L * 1024 * 1024;

        /// <summary>
        /// 清除只读属性，供覆盖写入前调用。
        /// </summary>
        private static void ClearReadOnly(string path)
        {
            try
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            }
            catch (IOException)
            {
                // 文件不存在或正被占用时交给后续写入报错。
            }
            catch (UnauthorizedAccessException)
            {
                // 无权限修改属性时同样交给后续写入报错。
            }
        }

        /// <summary>
        /// 写入成功后删除备份文件；删除失败不影响已经落盘的结果。
        /// </summary>
        private static void TryDeleteBackup(string? backupPath)
        {
            TryDeleteFile(backupPath);
        }

        /// <summary>
        /// 尽力删除文件，供临时文件/备份清理使用。
        /// </summary>
        private static void TryDeleteFile(string? path)
        {
            if (string.IsNullOrEmpty(path))
                return;

            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException)
            {
                // 文件正被占用时留给用户手动处理。
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        /// <summary>
        /// 安全地写入文本到文件
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <param name="content">文件内容</param>
        /// <param name="encoding">编码格式（默认UTF-8）</param>
        public static async Task WriteAllTextSafeAsync(string filePath, string content, Encoding? encoding = null)
        {
            encoding ??= Encoding.UTF8;
            string? tempFilePath = null;

            try
            {
                // 确保目录存在
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // 使用带随机后缀的临时文件：同一路径被并发写入时不会互相覆盖临时文件。
                tempFilePath = $"{filePath}.{Guid.NewGuid():N}.tmp";

                if (File.Exists(tempFilePath))
                    ClearReadOnly(tempFilePath);
                
                await File.WriteAllTextAsync(tempFilePath, content, encoding);
                
                // 如果目标文件存在，先备份
                string? backupPath = null;
                if (File.Exists(filePath))
                {
                    // 目标可能被上一层安全写入设为只读，Move 覆盖前必须清除。
                    ClearReadOnly(filePath);

                    backupPath = $"{filePath}.{Guid.NewGuid():N}.bak";
                    File.Copy(filePath, backupPath, true);
                }

                // 移动临时文件到目标位置
                File.Move(tempFilePath, filePath, true);

                // 写入成功后清理备份，避免输出目录堆积 .bak。
                TryDeleteBackup(backupPath);
            }
            catch (Exception ex)
            {
                // 写入失败时清理本次留下的临时文件，避免目录堆积 .tmp。
                TryDeleteFile(tempFilePath);
                throw new Exception($"写入文件失败: {filePath}. 错误: {ex.Message}");
            }
        }

        /// <summary>
        /// 读取脚本文件：文本按 UTF-8，GZip 或含 NUL 的二进制负载按 Latin1 保留原始字节，
        /// 交给 AutoDecrypt 判断 Deflate/GZip。库层批量处理与 CLI 必须走同一套规则。
        /// </summary>
        public static async Task<string> ReadScriptAsync(
            string filePath, long maxBytes = DefaultMaxScriptBytes)
        {
            var (content, _, _) = await ReadScriptWithFlagsAsync(filePath, maxBytes);
            return content;
        }

        /// <summary>
        /// 读取脚本并返回解码方式标记：GZip 与含 NUL 的二进制按 Latin1 保留原始字节；
        /// 文本优先严格 UTF-8，失败后回退 GB18030（大量国内老脚本是 GBK 编码）。
        /// </summary>
        public static async Task<(string Content, bool IsGzip, bool HasNul)> ReadScriptWithFlagsAsync(
            string filePath, long maxBytes = DefaultMaxScriptBytes)
        {
            var bytes = await ReadAllBytesSafeAsync(filePath, maxBytes);
            var isGzip = bytes.Length >= 2 && bytes[0] == 0x1F && bytes[1] == 0x8B;
            var hasNul = bytes.AsSpan().IndexOf((byte)0) >= 0;

            if (isGzip || hasNul)
            {
                return (Encoding.Latin1.GetString(bytes), isGzip, hasNul);
            }

            try
            {
                // 严格的 UTF-8 解码：遇到非法字节直接抛异常，而不是悄悄替换成 U+FFFD。
                return (new UTF8Encoding(false, true).GetString(bytes), false, false);
            }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return (Encoding.GetEncoding("GB18030").GetString(bytes), false, false);
            }
        }

        /// <summary>
        /// 安全地读取文件内容
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <param name="encoding">编码格式（默认UTF-8）</param>
        /// <returns>文件内容</returns>
        public static async Task<string> ReadAllTextSafeAsync(string filePath, Encoding? encoding = null)
        {
            encoding ??= Encoding.UTF8;

            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"文件不存在: {filePath}");
            }

            try
            {
                return await File.ReadAllTextAsync(filePath, encoding);
            }
            catch (Exception ex)
            {
                throw new Exception($"读取文件失败: {filePath}. 错误: {ex.Message}");
            }
        }

        /// <summary>
        /// 安全地写入字节数组到文件
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <param name="data">字节数组</param>
        public static async Task WriteAllBytesSafeAsync(string filePath, byte[] data)
        {
            string? tempFilePath = null;

            try
            {
                // 确保目录存在
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // 使用带随机后缀的临时文件，避免并发写同一路径时互相覆盖。
                tempFilePath = $"{filePath}.{Guid.NewGuid():N}.tmp";

                if (File.Exists(tempFilePath))
                    ClearReadOnly(tempFilePath);
                
                await File.WriteAllBytesAsync(tempFilePath, data);
                
                // 如果目标文件存在，先备份
                string? backupPath = null;
                if (File.Exists(filePath))
                {
                    // 目标可能被上一层安全写入设为只读，Move 覆盖前必须清除。
                    ClearReadOnly(filePath);

                    backupPath = $"{filePath}.{Guid.NewGuid():N}.bak";
                    File.Copy(filePath, backupPath, true);
                }

                // 移动临时文件到目标位置
                File.Move(tempFilePath, filePath, true);

                // 写入成功后清理备份，避免输出目录堆积 .bak。
                TryDeleteBackup(backupPath);
            }
            catch (Exception ex)
            {
                // 写入失败时清理本次留下的临时文件。
                TryDeleteFile(tempFilePath);
                throw new Exception($"写入文件失败: {filePath}. 错误: {ex.Message}");
            }
        }

        /// <summary>
        /// 安全地读取文件字节数组
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <param name="filePath">文件路径</param>
        /// <param name="maxBytes">允许读取的最大字节数；传 0 表示不限制</param>
        /// <returns>文件字节数组</returns>
        public static async Task<byte[]> ReadAllBytesSafeAsync(string filePath, long maxBytes = 0)
        {
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"文件不存在: {filePath}");
            }

            try
            {
                // 先看文件长度，避免把超大文件整个读进内存后才发现超限。
                if (maxBytes > 0)
                {
                    var length = new FileInfo(filePath).Length;
                    if (length > maxBytes)
                    {
                        throw new InvalidOperationException(
                            $"文件 {filePath} 大小为 {length} 字节，超过上限 {maxBytes} 字节。");
                    }
                }

                return await File.ReadAllBytesAsync(filePath);
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new Exception($"读取文件失败: {filePath}. 错误: {ex.Message}");
            }
        }

        /// <summary>
        /// 确保目录存在，如果不存在则创建
        /// </summary>
        /// <param name="directoryPath">目录路径</param>
        public static void EnsureDirectoryExists(string directoryPath)
        {
            if (!Directory.Exists(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }
        }

        /// <summary>
        /// 清理目录中的临时文件
        /// </summary>
        /// <param name="directoryPath">目录路径</param>
        /// <param name="searchPattern">搜索模式</param>
        public static void CleanupTempFiles(string directoryPath, string searchPattern = "*.tmp")
        {
            if (!Directory.Exists(directoryPath))
                return;

            try
            {
                var tempFiles = Directory.GetFiles(directoryPath, searchPattern);
                foreach (var tempFile in tempFiles)
                {
                    try
                    {
                        File.Delete(tempFile);
                    }
                    catch
                    {
                        // 忽略删除失败的文件
                    }
                }
            }
            catch
            {
                // 忽略清理过程中的错误
            }
        }

        /// <summary>
        /// 默认输出根目录：当前目录在系统盘时退回到程序目录，避免把产物写进 C 盘。
        /// </summary>
        public static string GetDefaultOutputRoot()
        {
            var currentRoot = Path.GetPathRoot(Environment.CurrentDirectory);
            var systemRoot = Path.GetPathRoot(Environment.SystemDirectory);

            return string.Equals(currentRoot, systemRoot, StringComparison.OrdinalIgnoreCase)
                ? AppContext.BaseDirectory
                : Environment.CurrentDirectory;
        }

        /// <summary>
        /// 获取安全的文件名（移除非法字符）
        /// </summary>
        /// <param name="fileName">原始文件名</param>
        /// <param name="replacement">替换字符</param>
        /// <returns>安全的文件名</returns>
        public static string GetSafeFileName(string fileName, char replacement = '_')
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return "unknown";

            // 只取最后一段，并去掉 URL 的 query / fragment
            var safeName = Path.GetFileName(fileName.Replace('\\', '/'));
            var queryIndex = safeName.IndexOfAny(['?', '#']);
            if (queryIndex >= 0)
                safeName = safeName[..queryIndex];

            if (string.IsNullOrWhiteSpace(safeName))
                return "unknown";

            var invalidChars = Path.GetInvalidFileNameChars();
            safeName = new string([.. safeName.Select(c => invalidChars.Contains(c) ? replacement : c)]);

            // Windows 不允许文件名以点或空格结尾
            safeName = safeName.TrimEnd('.', ' ');

            // Windows 保留设备名不能直接作为文件名
            var reservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "CON", "PRN", "AUX", "NUL",
                "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
                "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
            };

            var nameWithoutExtension = Path.GetFileNameWithoutExtension(safeName);
            if (reservedNames.Contains(nameWithoutExtension))
                safeName = $"{replacement}{safeName}";

            // 留出目录和 .bak/.tmp 后缀的空间
            const int maxLength = 120;
            if (safeName.Length > maxLength)
            {
                var extension = Path.GetExtension(safeName);
                var baseName = Path.GetFileNameWithoutExtension(safeName);
                var keep = Math.Max(1, maxLength - extension.Length);
                safeName = baseName[..Math.Min(baseName.Length, keep)] + extension;
            }

            return string.IsNullOrWhiteSpace(safeName) ? "unknown" : safeName;
        }

        /// <summary>
        /// 获取文件大小的人类可读格式
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <returns>人类可读的文件大小</returns>
        public static string GetHumanReadableFileSize(string filePath)
        {
            if (!File.Exists(filePath))
                return "0 B";

            var fileInfo = new FileInfo(filePath);
            return GetHumanReadableSize(fileInfo.Length);
        }

        /// <summary>
        /// 获取字节数的人类可读格式
        /// </summary>
        /// <param name="bytes">字节数</param>
        /// <returns>人类可读的大小</returns>
        public static string GetHumanReadableSize(long bytes)
        {
            string[] sizes = [ "B", "KB", "MB", "GB", "TB" ];
            int order = 0;
            double size = bytes;

            while (size >= 1024 && order < sizes.Length - 1)
            {
                order++;
                size /= 1024;
            }

            return $"{size:0.##} {sizes[order]}";
        }

        /// <summary>
        /// 复制目录及其内容
        /// </summary>
        /// <param name="sourceDir">源目录</param>
        /// <param name="destinationDir">目标目录</param>
        /// <param name="overwrite">是否覆盖已存在的文件</param>
        public static void CopyDirectory(string sourceDir, string destinationDir, bool overwrite = true)
        {
            if (!Directory.Exists(sourceDir))
                throw new DirectoryNotFoundException($"源目录不存在: {sourceDir}");

            EnsureDirectoryExists(destinationDir);

            // 复制所有文件
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                var fileName = Path.GetFileName(file);
                var destFile = Path.Combine(destinationDir, fileName);
                File.Copy(file, destFile, overwrite);
            }

            // 递归复制所有子目录
            foreach (var subDir in Directory.GetDirectories(sourceDir))
            {
                var dirName = Path.GetFileName(subDir);
                var destSubDir = Path.Combine(destinationDir, dirName);
                CopyDirectory(subDir, destSubDir, overwrite);
            }
        }

        /// <summary>
        /// 获取目录中所有指定扩展名的文件
        /// </summary>
        /// <param name="directory">目录路径</param>
        /// <param name="extensions">扩展名数组</param>
        /// <param name="searchOption">搜索选项</param>
        /// <returns>文件路径列表</returns>
        public static List<string> GetFilesByExtensions(string directory, string[] extensions, SearchOption searchOption = SearchOption.TopDirectoryOnly)
        {
            if (!Directory.Exists(directory))
                return [];
            //return Directory.GetFiles(directory, "*.*", searchOption)
            //    .Where(file => extensions.Any(ext => file.EndsWith(ext, StringComparison.OrdinalIgnoreCase)))
            //    .ToList();
            return [.. Directory.GetFiles(directory, "*.*", searchOption).Where(file => extensions.Any(ext => file.EndsWith(ext, StringComparison.OrdinalIgnoreCase)))];
        }
    }
}