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
        /// 安全地写入文本到文件
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <param name="content">文件内容</param>
        /// <param name="encoding">编码格式（默认UTF-8）</param>
        public static async Task WriteAllTextSafeAsync(string filePath, string content, Encoding? encoding = null)
        {
            encoding ??= Encoding.UTF8;

            try
            {
                // 确保目录存在
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // 使用临时文件避免写入过程中出错导致文件损坏
                var tempFilePath = filePath + ".tmp";
                
                await File.WriteAllTextAsync(tempFilePath, content, encoding);
                
                // 如果目标文件存在，先备份
                if (File.Exists(filePath))
                {
                    var backupPath = filePath + ".bak";
                    File.Copy(filePath, backupPath, true);
                }

                // 移动临时文件到目标位置
                File.Move(tempFilePath, filePath, true);
            }
            catch (Exception ex)
            {
                throw new Exception($"写入文件失败: {filePath}. 错误: {ex.Message}");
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
            try
            {
                // 确保目录存在
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // 使用临时文件
                var tempFilePath = filePath + ".tmp";
                
                await File.WriteAllBytesAsync(tempFilePath, data);
                
                // 如果目标文件存在，先备份
                if (File.Exists(filePath))
                {
                    var backupPath = filePath + ".bak";
                    File.Copy(filePath, backupPath, true);
                }

                // 移动临时文件到目标位置
                File.Move(tempFilePath, filePath, true);
            }
            catch (Exception ex)
            {
                throw new Exception($"写入文件失败: {filePath}. 错误: {ex.Message}");
            }
        }

        /// <summary>
        /// 安全地读取文件字节数组
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <returns>文件字节数组</returns>
        public static async Task<byte[]> ReadAllBytesSafeAsync(string filePath)
        {
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"文件不存在: {filePath}");
            }

            try
            {
                return await File.ReadAllBytesAsync(filePath);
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
        /// 获取安全的文件名（移除非法字符）
        /// </summary>
        /// <param name="fileName">原始文件名</param>
        /// <param name="replacement">替换字符</param>
        /// <returns>安全的文件名</returns>
        public static string GetSafeFileName(string fileName, char replacement = '_')
        {
            if (string.IsNullOrEmpty(fileName))
                return "unknown";

            var invalidChars = Path.GetInvalidFileNameChars();
            //var safeName = new string(fileName.Select(c => invalidChars.Contains(c) ? replacement : c).ToArray());
            var safeName = new string([.. fileName.Select(c => invalidChars.Contains(c) ? replacement : c)]);
            
            // 确保文件名不会太长
            if (safeName.Length > 255)
            {
                var extension = Path.GetExtension(safeName);
                var nameWithoutExtension = Path.GetFileNameWithoutExtension(safeName);
                //nameWithoutExtension = nameWithoutExtension.Substring(0, 255 - extension.Length);
                nameWithoutExtension = nameWithoutExtension[..(255 - extension.Length)];
                safeName = nameWithoutExtension + extension;
            }

            return safeName;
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