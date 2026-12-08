using System.IO.Compression;
using System.Text;

namespace JSDecryptor.Decompression
{
    /// <summary>
    /// Deflate解压缩器
    /// 提供Deflate格式的压缩和解压缩功能
    /// </summary>
    public class DeflateDecompressor
    {
        /// <summary>
        /// Deflate解压缩
        /// </summary>
        /// <param name="compressedData">压缩的数据字节数组</param>
        /// <param name="maxDecompressedBytes">解压后字节上限，防止压缩炸弹</param>
        /// <returns>解压缩后的字符串</returns>
        public string Decompress(byte[] compressedData, long maxDecompressedBytes = DecompressionGuard.DefaultMaxBytes)
        {
            try
            {
                using var compressedStream = new MemoryStream(compressedData);
                using var deflateStream = new DeflateStream(compressedStream, CompressionMode.Decompress);

                var decompressedBytes = DecompressionGuard.ReadAllWithLimit(
                    deflateStream, maxDecompressedBytes, "Deflate");

                // 尝试自动检测编码
                return AutoDetectEncoding(decompressedBytes);
            }
            catch (DecompressionLimitExceededException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new Exception($"Deflate解压缩失败: {ex.Message}");
            }
        }

        /// <summary>
        /// Deflate解压缩（从Base64字符串）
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
                throw new Exception($"Deflate Base64解压缩失败: {ex.Message}");
            }
        }

        /// <summary>
        /// Deflate压缩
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
                
                using (var deflateStream = new DeflateStream(resultStream, compressionLevel, true))
                {
                    deflateStream.Write(bytes, 0, bytes.Length);
                }
                
                return resultStream.ToArray();
            }
            catch (Exception ex)
            {
                throw new Exception($"Deflate压缩失败: {ex.Message}");
            }
        }

        /// <summary>
        /// Deflate压缩为Base64字符串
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
        /// 检测数据是否为Deflate格式
        /// </summary>
        /// <param name="data">要检测的数据</param>
        /// <returns>如果是Deflate格式返回true，否则返回false</returns>
        public bool IsDeflateData(byte[] data)
        {
            if (data == null || data.Length < 2)
                return false;

            byte firstByte = data[0];
            byte secondByte = data[1];
            
            // Deflate压缩数据通常以78 01, 78 9C, 78 DA开头
            return firstByte == 0x78 && (secondByte == 0x01 || secondByte == 0x9C || secondByte == 0xDA);
        }

        /// <summary>
        /// 检测Base64字符串是否为Deflate格式
        /// </summary>
        /// <param name="base64Data">Base64字符串</param>
        /// <returns>如果是Deflate格式返回true，否则返回false</returns>
        public bool IsDeflateBase64(string base64Data)
        {
            try
            {
                var data = Convert.FromBase64String(base64Data);
                return IsDeflateData(data);
            }
            catch
            {
                return false;
            }
        }
    }
}