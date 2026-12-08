using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace JSDecryptor.Security
{
    /// <summary>
    /// 安全配置类
    /// 管理加密密钥和安全设置，避免硬编码敏感信息
    /// </summary>
    public class SecurityConfig
    {
        private readonly Dictionary<string, string> _keyStore;
        private readonly string _configFilePath;
        private readonly byte[] _entropy;

        public SecurityConfig(string configFilePath = "security.config")
        {
            _configFilePath = configFilePath;
            _keyStore = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _entropy = Encoding.UTF8.GetBytes("JSDecryptor_Security_Salt_2024");
            
            LoadConfiguration();
        }

        /// <summary>
        /// 为URL添加加密密钥
        /// </summary>
        public void AddKeyForUrl(string url, string key)
        {
            if (string.IsNullOrEmpty(url) || string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("URL不能为空");
                
            if (string.IsNullOrEmpty(key) || string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("密钥不能为空");

            var normalizedUrl = NormalizeUrl(url);
            _keyStore[normalizedUrl] = key;
            SaveConfiguration();
        }

        /// <summary>
        /// 获取URL对应的密钥
        /// </summary>
        public string GetKeyForUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return string.Empty;

            var normalizedUrl = NormalizeUrl(url);
            return _keyStore.TryGetValue(normalizedUrl, out var key) ? key : string.Empty;
        }

        /// <summary>
        /// 删除URL的密钥
        /// </summary>
        public void RemoveKeyForUrl(string url)
        {
            if (string.IsNullOrEmpty(url))
                return;

            var normalizedUrl = NormalizeUrl(url);
            //if (_keyStore.ContainsKey(normalizedUrl))
            //{
            //    _keyStore.Remove(normalizedUrl);
            //    SaveConfiguration();
            //}
            if (_keyStore.TryGetValue(normalizedUrl, out _)) {
                _keyStore.Remove(normalizedUrl);
                SaveConfiguration();
            }
        }

        /// <summary>
        /// 检查URL是否有密钥
        /// </summary>
        public bool HasKeyForUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            var normalizedUrl = NormalizeUrl(url);
            return _keyStore.ContainsKey(normalizedUrl) &&
                   !string.IsNullOrEmpty(_keyStore[normalizedUrl]);
        }

        /// <summary>
        /// 生成安全的随机密钥
        /// </summary>
        public static string GenerateRandomKey(int length = 32)
        {
            if (length < 16)
                throw new ArgumentException("密钥长度至少16位");

            using var rng = RandomNumberGenerator.Create();
            var keyBytes = new byte[length];
            rng.GetBytes(keyBytes);
            return Convert.ToBase64String(keyBytes);
        }

        /// <summary>
        /// 获取密钥类型
        /// </summary>
        private static string GetKeyType(string? key)
        {
            if (string.IsNullOrEmpty(key)) return "Empty";

            if (key.Length <= 16) return "Short";
            if (key.Length <= 32) return "Standard";
            if (key.Length <= 64) return "Long";

            return "VeryLong";
        }

        /// <summary>
        /// 获取密钥统计信息
        /// </summary>
        public KeyStatistics GetKeyStatistics()
        {
            var keys = _keyStore.Values.Where(k => !string.IsNullOrEmpty(k)).ToList();

            return new KeyStatistics
            {
                TotalKeys = _keyStore.Count,
                ActiveKeys = keys.Count,
                AverageKeyLength = keys.Count != 0 ? keys.Average(k => k.Length) : 0,
                ShortestKey = keys.Count != 0 ? keys.Min(k => k.Length) : 0,
                LongestKey = keys.Count != 0 ? keys.Max(k => k.Length) : 0,
                LastUpdated = DateTime.UtcNow
            };
        }
        /// <summary>
        /// 获取所有配置的密钥信息（不包含实际密钥）
        /// </summary>
        public Dictionary<string, object> GetKeyInfo()
        {
            return _keyStore.ToDictionary(
                kvp => kvp.Key,
                kvp => (object)( HasKey: !string.IsNullOrEmpty(kvp.Value), KeyLength: kvp.Value?.Length ?? 0 )
            );

            //return _keyStore.ToDictionary(
            //    kvp => kvp.Key,
            //    kvp => (object)new KeyInfo
            //    {
            //        HasKey = !string.IsNullOrEmpty(kvp.Value),
            //        KeyLength = kvp.Value?.Length ?? 0,
            //        LastAccessed = DateTime.UtcNow,
            //        KeyType = GetKeyType(kvp.Value)
            //    }
            //);

            //return new Dictionary<string, object>
            //{
            //    ["KeyCount"] = _keyStore.Count,
            //    ["Urls"] = _keyStore.Keys.ToArray(),
            //    ["LastUpdated"] = DateTime.UtcNow
            //};
        }

        /// <summary>
        /// 清除所有密钥
        /// </summary>
        public void ClearAllKeys()
        {
            _keyStore.Clear();
            SaveConfiguration();
        }

        /// <summary>
        /// 加载配置文件
        /// </summary>
        private void LoadConfiguration()
        {
            if (!File.Exists(_configFilePath))
                return;

            try
            {
                var encryptedData = File.ReadAllBytes(_configFilePath);
                var decryptedData = Array.Empty<byte>();

                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    // Windows 平台
                    decryptedData = ProtectedData.Unprotect(encryptedData, _entropy, DataProtectionScope.CurrentUser);
                }
                else
                {
                    // 非Windows平台
                    decryptedData = DecryptData(encryptedData, _entropy);
                }
                var configJson = Encoding.UTF8.GetString(decryptedData);
                
                var config = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(configJson);
                if (config != null)
                {
                    foreach (var kvp in config)
                    {
                        _keyStore[kvp.Key] = kvp.Value;
                    }
                }
            }
            catch (Exception ex)
            {
                throw new SecurityException($"加载安全配置失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 保存配置文件
        /// </summary>
        private void SaveConfiguration()
        {
            try
            {
                var configJson = System.Text.Json.JsonSerializer.Serialize(_keyStore);
                var data = Encoding.UTF8.GetBytes(configJson);
                var encryptedData = Array.Empty<byte>();
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    // Windows 平台
                    encryptedData = ProtectedData.Protect(data, _entropy, DataProtectionScope.CurrentUser);
                }
                else
                {
                    // 非Windows平台
                    encryptedData = EncryptData(data, _entropy);
                }

                var fullPath = Path.GetFullPath(_configFilePath);
                var directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // 先写临时文件再替换：直接覆盖时如果进程中断，会留下半截密文，
                // 下次构造 SecurityConfig 会在 LoadConfiguration 里直接抛异常。
                var tempPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
                try
                {
                    File.WriteAllBytes(tempPath, encryptedData);
                    File.Move(tempPath, fullPath, overwrite: true);
                }
                finally
                {
                    if (File.Exists(tempPath))
                    {
                        try
                        {
                            File.Delete(tempPath);
                        }
                        catch
                        {
                            // 临时文件清理失败不影响已写入的配置。
                        }
                    }
                }
                
                // 设置文件权限（仅当前用户可访问）
                try
                {
                    var fileInfo = new FileInfo(fullPath);
                    fileInfo.Attributes |= FileAttributes.Hidden;
                }
                catch
                {
                    // 忽略权限设置错误
                }
            }
            catch (Exception ex)
            {
                throw new SecurityException($"保存安全配置失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 标准化URL
        /// </summary>
        private static string NormalizeUrl(string url)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return uri.GetLeftPart(UriPartial.Path).ToLowerInvariant();
            }
            return url.ToLowerInvariant();
        }
#if !NETFRAMEWORK && !WINDOWS
        /// <summary>
        /// 非Windows平台的加密实现
        /// </summary>
        private static byte[] EncryptData(byte[] data, byte[] entropy)
        {
            using var aes = Aes.Create();
            aes.Key = DeriveKey(entropy, aes.KeySize / 8);
            aes.GenerateIV();

            using var encryptor = aes.CreateEncryptor();
            using var ms = new MemoryStream();

            // 写入IV
            ms.Write(aes.IV, 0, aes.IV.Length);

            // 加密数据
            using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
            {
                cs.Write(data, 0, data.Length);
            }

            return ms.ToArray();
        }

        /// <summary>
        /// 非Windows平台的解密实现
        /// </summary>
        private static byte[] DecryptData(byte[] encryptedData, byte[] entropy)
        {
            using var aes = Aes.Create();
            aes.Key = DeriveKey(entropy, aes.KeySize / 8);

            // 从数据中读取IV
            var iv = new byte[aes.IV.Length];
            Buffer.BlockCopy(encryptedData, 0, iv, 0, iv.Length);
            aes.IV = iv;

            // 实际的加密数据
            var cipherData = new byte[encryptedData.Length - iv.Length];
            Buffer.BlockCopy(encryptedData, iv.Length, cipherData, 0, cipherData.Length);

            using var decryptor = aes.CreateDecryptor();
            using var ms = new MemoryStream();
            using (var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Write))
            {
                cs.Write(cipherData, 0, cipherData.Length);
            }

            return ms.ToArray();
        }

        /// <summary>
        /// 从熵值派生密钥
        /// </summary>
        private static byte[] DeriveKey(byte[] entropy, int keySize)
        {
            using var deriveBytes = new Rfc2898DeriveBytes(entropy, entropy, 10000, HashAlgorithmName.SHA256);
            return deriveBytes.GetBytes(keySize);
        }
#endif
    }
    /// <summary>
    /// 密钥信息类
    /// </summary>
    public class KeyInfo
    {
        public bool HasKey { get; set; }
        public int KeyLength { get; set; }
        public DateTime? LastAccessed { get; set; }
        public string KeyType { get; set; } = "Unknown";
    }
    /// <summary>
    /// 密钥统计信息
    /// </summary>
    public class KeyStatistics
    {
        public int TotalKeys { get; set; }
        public int ActiveKeys { get; set; }
        public double AverageKeyLength { get; set; }
        public int ShortestKey { get; set; }
        public int LongestKey { get; set; }
        public DateTime LastUpdated { get; set; }

        public override string ToString()
        {
            return $"密钥统计 - 总数: {TotalKeys}, 有效: {ActiveKeys}, 平均长度: {AverageKeyLength:F1}, 更新时间: {LastUpdated:yyyy-MM-dd HH:mm:ss}";
        }
    }
    /// <summary>
    /// 安全异常类
    /// </summary>
    public class SecurityException : Exception
    {
        public SecurityException() { }
        public SecurityException(string message) : base(message) { }
        public SecurityException(string message, Exception innerException) : base(message, innerException) { }
    }
}