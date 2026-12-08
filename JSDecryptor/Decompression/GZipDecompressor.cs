using System.IO.Compression;
using System.Text;

namespace JSDecryptor.Decompression
{
    /// <summary>
    /// GZip解压缩器
    /// 提供GZip格式的压缩和解压缩功能
    /// </summary>
    public class GZipDecompressor
    {
        /// <summary>
        /// GZip解压缩
        /// </summary>
        /// <param name="compressedData">压缩的数据字节数组</param>
        /// <param name="maxDecompressedBytes">解压后字节上限，防止压缩炸弹</param>
        /// <returns>解压缩后的字符串</returns>
        public string Decompress(byte[] compressedData, long maxDecompressedBytes = DecompressionGuard.DefaultMaxBytes)
        {
            try
            {
                using var compressedStream = new MemoryStream(compressedData);
                using var gzipStream = new GZipStream(compressedStream, CompressionMode.Decompress);

                var decompressedBytes = DecompressionGuard.ReadAllWithLimit(
                    gzipStream, maxDecompressedBytes, "GZip");

                // 尝试自动检测编码
                return AutoDetectEncoding(decompressedBytes);
            }
            catch (DecompressionLimitExceededException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new Exception($"GZip解压缩失败: {ex.Message}");
            }
        }

        /// <summary>
        /// GZip解压缩（从Base64字符串）
        /// </summary>
        /// <param name="compressedBase64">Base64编码的压缩数据</param>
        /// <returns>解压缩后的字符串</returns>
        public string DecompressFromBase64(string compressedBase64)
        {
            try
            {
                var compressedData = Convert.FromBase64String(compressedBase64);
                return Decompress(compressedData);
            }
            catch (Exception ex)
            {
                throw new Exception($"GZip Base64解压缩失败: {ex.Message}");
            }
        }

        /// <summary>
        /// GZip压缩
        /// </summary>
        /// <param name="data">要压缩的字符串</param>
        /// <param name="compressionLevel">压缩级别</param>
        /// <returns>压缩后的字节数组</returns>
        public byte[] Compress(string data, CompressionLevel compressionLevel = CompressionLevel.Optimal)
        {
            try
            {
                var bytes = Encoding.UTF8.GetBytes(data);
                using var resultStream = new MemoryStream();
                
                using (var gzipStream = new GZipStream(resultStream, compressionLevel, true))
                {
                    gzipStream.Write(bytes, 0, bytes.Length);
                }
                
                return resultStream.ToArray();
            }
            catch (Exception ex)
            {
                throw new Exception($"GZip压缩失败: {ex.Message}");
            }
        }

        /// <summary>
        /// GZip压缩为Base64字符串
        /// </summary>
        /// <param name="data">要压缩的字符串</param>
        /// <param name="compressionLevel">压缩级别</param>
        /// <returns>Base64编码的压缩数据</returns>
        public string CompressToBase64(string data, CompressionLevel compressionLevel = CompressionLevel.Optimal)
        {
            var compressedData = Compress(data, compressionLevel);
            return Convert.ToBase64String(compressedData);
        }

        /// <summary>
        /// 自动检测字节数组的编码
        /// </summary>
        private static string AutoDetectEncoding(byte[] data)
        {
            // 尝试UTF-8
            try
            {
                return Encoding.UTF8.GetString(data);
            }
            catch
            {
                // 尝试ASCII
                try
                {
                    return Encoding.ASCII.GetString(data);
                }
                catch
                {
                    // 尝试默认编码
                    return Encoding.Default.GetString(data);
                }
            }
        }

        /// <summary>
        /// 检测数据是否为GZip格式
        /// </summary>
        /// <param name="data">要检测的数据</param>
        /// <returns>如果是GZip格式返回true，否则返回false</returns>
        public bool IsGZipData(byte[] data)
        {
            if (data == null || data.Length < 2)
                return false;

            // GZip文件头特征：1F 8B
            return data[0] == 0x1F && data[1] == 0x8B;
        }

        /// <summary>
        /// 检测Base64字符串是否为GZip格式
        /// </summary>
        /// <param name="base64Data">Base64字符串</param>
        /// <returns>如果是GZip格式返回true，否则返回false</returns>
        public bool IsGZipBase64(string base64Data)
        {
            try
            {
                var data = Convert.FromBase64String(base64Data);
                return IsGZipData(data);
            }
            catch
            {
                return false;
            }
        }
    }
}