using System.IO.Compression;
using System.Text;

namespace JSDecryptor.Decompression
{
    /// <summary>
    /// 压缩服务
    /// 提供统一的压缩和解压缩接口，支持多种压缩格式
    /// </summary>
    public class CompressionService
    {
        private readonly GZipDecompressor _gzipDecompressor;
        private readonly DeflateDecompressor _deflateDecompressor;

        public CompressionService()
        {
            _gzipDecompressor = new GZipDecompressor();
            _deflateDecompressor = new DeflateDecompressor();
        }

        /// <summary>
        /// 自动检测并解压缩数据
        /// </summary>
        /// <param name="data">原始数据字节数组</param>
        /// <returns>解压缩后的字符串</returns>
        public string AutoDecompress(byte[] data)
        {
            if (data == null || data.Length == 0)
                return string.Empty;

            // 检测压缩格式并解压缩
            if (_gzipDecompressor.IsGZipData(data))
            {
                return _gzipDecompressor.Decompress(data);
            }
            else if (_deflateDecompressor.IsDeflateData(data))
            {
                return _deflateDecompressor.Decompress(data);
            }
            else
            {
                // 如果不是压缩数据，直接返回字符串
                return Encoding.UTF8.GetString(data);
            }
        }

        /// <summary>
        /// 自动检测并解压缩Base64数据
        /// </summary>
        /// <param name="base64Data">Base64编码的数据</param>
        /// <returns>解压缩后的字符串</returns>
        public string AutoDecompressFromBase64(string base64Data)
        {
            if (string.IsNullOrEmpty(base64Data))
                return string.Empty;

            try
            {
                var data = Convert.FromBase64String(base64Data);
                return AutoDecompress(data);
            }
            catch (Exception ex)
            {
                throw new Exception($"Base64解压缩失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 压缩数据
        /// </summary>
        /// <param name="data">要压缩的字符串</param>
        /// <param name="compressionType">压缩类型（GZip或Deflate）</param>
        /// <param name="compressionLevel">压缩级别</param>
        /// <returns>压缩后的字节数组</returns>
        public byte[] Compress(string data, string compressionType, CompressionLevel compressionLevel = CompressionLevel.Optimal)
        {
            return compressionType.ToLowerInvariant() switch
            {
                "gzip" => _gzipDecompressor.Compress(data, compressionLevel),
                "deflate" => _deflateDecompressor.Compress(data, compressionLevel),
                _ => throw new ArgumentException($"不支持的压缩类型: {compressionType}")
            };
        }

        /// <summary>
        /// 压缩数据为Base64字符串
        /// </summary>
        /// <param name="data">要压缩的字符串</param>
        /// <param name="compressionType">压缩类型</param>
        /// <param name="compressionLevel">压缩级别</param>
        /// <returns>Base64编码的压缩数据</returns>
        public string CompressToBase64(string data, string compressionType, CompressionLevel compressionLevel = CompressionLevel.Optimal)
        {
            var compressedData = Compress(data, compressionType, compressionLevel);
            return Convert.ToBase64String(compressedData);
        }

        /// <summary>
        /// 检测数据的压缩格式
        /// </summary>
        /// <param name="data">要检测的数据</param>
        /// <returns>压缩格式名称，如果不是压缩数据返回null</returns>
        public string DetectCompressionFormat(byte[] data)
        {
            if (_gzipDecompressor.IsGZipData(data))
                return "GZip";
            else if (_deflateDecompressor.IsDeflateData(data))
                return "Deflate";
            else
                return string.Empty;
        }

        /// <summary>
        /// 检测Base64数据的压缩格式
        /// </summary>
        /// <param name="base64Data">Base64字符串</param>
        /// <returns>压缩格式名称，如果不是压缩数据返回null</returns>
        public string DetectCompressionFormatFromBase64(string base64Data)
        {
            try
            {
                var data = Convert.FromBase64String(base64Data);
                return DetectCompressionFormat(data);
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 获取支持的压缩格式列表
        /// </summary>
        /// <returns>支持的压缩格式名称列表</returns>
        public static List<string> GetSupportedFormats()
        {
            return [ "GZip", "Deflate" ];
        }
    }
}