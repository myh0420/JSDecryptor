using System.IO;

namespace JSDecryptor.Decompression
{
    /// <summary>
    /// 解压后体积超过上限时抛出，便于调用方与普通格式错误区分开。
    /// </summary>
    public sealed class DecompressionLimitExceededException : Exception
    {
        public DecompressionLimitExceededException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// 解压安全护栏。
    /// 压缩数据可以在很小体积下解出极大内容，逐块读取并在超过上限时立即中止，
    /// 避免压缩炸弹把进程内存打满。
    /// </summary>
    internal static class DecompressionGuard
    {
        /// <summary>
        /// 默认解压后上限：64MB。脚本解压后极少需要超过这个体积。
        /// </summary>
        public const long DefaultMaxBytes = 64L * 1024 * 1024;

        /// <summary>
        /// 逐块读取解压流，超过上限立即抛出 <see cref="InvalidDataException"/>。
        /// </summary>
        public static byte[] ReadAllWithLimit(Stream source, long maxBytes, string format)
        {
            if (maxBytes <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxBytes), "解压上限必须大于 0。");

            using var result = new MemoryStream();
            var buffer = new byte[81920];
            long total = 0;
            int read;

            while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > maxBytes)
                {
                    throw new DecompressionLimitExceededException(
                        $"{format} 解压后超过上限 {maxBytes} 字节，已中止（疑似压缩炸弹）。");
                }

                result.Write(buffer, 0, read);
            }

            return result.ToArray();
        }
    }
}
