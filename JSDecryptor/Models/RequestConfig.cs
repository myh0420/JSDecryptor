using System.Text.Json.Serialization;

namespace JSDecryptor.Models
{
    /// <summary>
    /// 网络请求配置类
    /// 配置HTTP请求的各种参数，包括User-Agent、超时设置等
    /// </summary>
    public class RequestConfig
    {
        /// <summary>
        /// 用户代理列表，用于随机选择以模拟不同浏览器
        /// </summary>
        [JsonPropertyName("userAgents")]
        public List<string> UserAgents { get; set; } = [];

        /// <summary>
        /// 请求超时时间（毫秒）
        /// </summary>
        [JsonPropertyName("timeout")]
        public int Timeout { get; set; } = 30000;

        /// <summary>
        /// 重试次数
        /// </summary>
        [JsonPropertyName("retryCount")]
        public int RetryCount { get; set; } = 3;

        /// <summary>
        /// 重试间隔（毫秒）
        /// </summary>
        [JsonPropertyName("retryDelay")]
        public int RetryDelay { get; set; } = 1000;

        /// <summary>
        /// 是否启用随机延迟
        /// </summary>
        [JsonPropertyName("enableRandomDelay")]
        public bool EnableRandomDelay { get; set; } = true;

        /// <summary>
        /// 最小延迟时间（毫秒）
        /// </summary>
        [JsonPropertyName("minDelay")]
        public int MinDelay { get; set; } = 500;

        /// <summary>
        /// 最大延迟时间（毫秒）
        /// </summary>
        [JsonPropertyName("maxDelay")]
        public int MaxDelay { get; set; } = 3000;

        /// <summary>
    /// 默认请求头
    /// </summary>
    [JsonPropertyName("defaultHeaders")]
    public Dictionary<string, string> DefaultHeaders { get; set; } = [];
    
    /// <summary>
    /// 是否验证服务器证书
    /// </summary>
    [JsonPropertyName("validateCertificates")]
    public bool ValidateCertificates { get; set; } = true;
    
    /// <summary>
    /// 是否允许重定向
    /// </summary>
    [JsonPropertyName("allowRedirects")]
    public bool AllowRedirects { get; set; } = true;
    
    /// <summary>
    /// 最大重定向次数
    /// </summary>
    [JsonPropertyName("maxRedirects")]
    public int MaxRedirects { get; set; } = 5;
    
    /// <summary>
    /// 是否允许不安全的协议（如HTTP）
    /// </summary>
    [JsonPropertyName("allowInsecureProtocols")]
    public bool AllowInsecureProtocols { get; set; } = false;

    /// <summary>
    /// 单次收集最多下载的外部脚本数量，避免恶意页面用大量 script 标签拖垮任务
    /// </summary>
    [JsonPropertyName("maxExternalScripts")]
    public int MaxExternalScripts { get; set; } = 50;

    /// <summary>
    /// 允许抓取的域名白名单；为空时不限制（仍受同域/数量约束）。
    /// 匹配 host 本身或其子域名。
    /// </summary>
    [JsonPropertyName("allowedDomains")]
    public List<string> AllowedDomains { get; set; } = [];

    /// <summary>
    /// 单个响应的最大字节数，防止误抓大文件把内存打满。
    /// </summary>
    [JsonPropertyName("maxResponseBytes")]
    public long MaxResponseBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>
    /// 是否遵守目标站点的 robots.txt。默认开启；抓取 robots.txt 失败时按允许处理。
    /// 命令行可用 --ignore-robots 显式关闭。
    /// </summary>
    [JsonPropertyName("respectRobotsTxt")]
    public bool RespectRobotsTxt { get; set; } = true;

    public RequestConfig()
    {
        // 初始化默认User-Agent列表
        InitializeDefaultUserAgents();
        InitializeDefaultHeaders();
    }

        /// <summary>
        /// 初始化默认User-Agent列表
        /// </summary>
        private void InitializeDefaultUserAgents()
        {
            UserAgents.AddRange(
            [
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/91.0.4472.124 Safari/537.36",
                "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/91.0.4472.124 Safari/537.36",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:89.0) Gecko/20100101 Firefox/89.0",
                "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/14.1.1 Safari/605.1.15"
            ]);
        }

        /// <summary>
        /// 初始化默认请求头
        /// </summary>
        private void InitializeDefaultHeaders()
        {
            DefaultHeaders["Accept"] = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
            DefaultHeaders["Accept-Language"] = "zh-CN,zh;q=0.9,en;q=0.8";
            DefaultHeaders["Accept-Encoding"] = "gzip, deflate, br";
            DefaultHeaders["Cache-Control"] = "no-cache";
        }

        /// <summary>
        /// 获取随机User-Agent
        /// </summary>
        /// <returns>随机选择的User-Agent字符串</returns>
        public string GetRandomUserAgent()
        {
            if (UserAgents.Count == 0)
                return "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36";

            return UserAgents[Random.Shared.Next(UserAgents.Count)];
        }

        /// <summary>
        /// 获取随机延迟时间
        /// </summary>
        /// <returns>延迟毫秒数</returns>
        public int GetRandomDelay()
        {
            if (!EnableRandomDelay) return 0;

            return Random.Shared.Next(MinDelay, MaxDelay + 1);
        }
    }
}