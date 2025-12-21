using System.Net;
using System.Text.RegularExpressions;
using JSDecryptor.Models;

namespace JSDecryptor.Network
{
    /// <summary>
    /// 资源收集器
    /// 负责从网页收集JavaScript和JSON资源
    /// </summary>
    public class ResourceCollector
    {
        private readonly RequestConfig _config;
        private readonly HttpClient _httpClient;

        public ResourceCollector(RequestConfig? config = null)
        {
            _config = config ?? new RequestConfig();
            _httpClient = CreateHttpClient();
        }

        /// <summary>
        /// 创建配置好的HttpClient
        /// </summary>
        private HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                UseCookies = true,
                CookieContainer = new CookieContainer(),
                // 配置安全选项
                ServerCertificateCustomValidationCallback = (sender, cert, chain, sslPolicyErrors) =>
                {
                    if (!_config.ValidateCertificates)
                        return true;
                    
                    return sslPolicyErrors == System.Net.Security.SslPolicyErrors.None;
                },
                AllowAutoRedirect = _config.AllowRedirects,
                MaxAutomaticRedirections = _config.MaxRedirects
            };

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMilliseconds(_config.Timeout)
            };

            // 设置默认请求头
            foreach (var header in _config.DefaultHeaders)
            {
                client.DefaultRequestHeaders.Add(header.Key, header.Value);
            }

            return client;
        }

        /// <summary>
        /// 从URL收集资源
        /// </summary>
        public async Task<CollectionResult> CollectFromUrlAsync(string url)
        {
            var result = new CollectionResult { SourceUrl = url };
            
            try
            {
                // 模拟人类行为：随机延迟
                await SimulateHumanDelay();

                // 获取网页内容
                var htmlContent = await FetchUrlContentAsync(url);
                result.HtmlContent = htmlContent;

                // 提取内嵌JavaScript
                result.EmbeddedScripts = ExtractEmbeddedScripts(htmlContent);

                // 提取外部JavaScript链接
                var externalScriptUrls = ExtractExternalScriptUrls(htmlContent, url);
                
                // 下载外部JavaScript
                foreach (var scriptUrl in externalScriptUrls)
                {
                    var scriptContent = await DownloadExternalScriptAsync(scriptUrl);
                    if (!string.IsNullOrEmpty(scriptContent))
                    {
                        result.ExternalScripts.Add(new ExternalScript
                        {
                            Url = scriptUrl,
                            Content = scriptContent
                        });
                    }
                }

                // 提取JSON资源
                result.JsonResources = ExtractJsonResources(htmlContent);

                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"资源收集失败: {ex.Message}";
            }

            return result;
        }

        /// <summary>
        /// 获取URL内容
        /// </summary>
        private async Task<string> FetchUrlContentAsync(string url)
        {
            for (int i = 0; i <= _config.RetryCount; i++)
            {
                try
                {
                    var request = new HttpRequestMessage(HttpMethod.Get, url);
                    request.Headers.UserAgent.ParseAdd(_config.GetRandomUserAgent());

                    var response = await _httpClient.SendAsync(request);
                    response.EnsureSuccessStatusCode();

                    return await response.Content.ReadAsStringAsync();
                }
                catch (Exception) when (i < _config.RetryCount)
                {
                    await Task.Delay(_config.RetryDelay * (i + 1));
                    continue;
                }
            }

            throw new Exception($"无法获取URL内容: {url}");
        }

        /// <summary>
        /// 提取内嵌JavaScript
        /// </summary>
        private static List<string> ExtractEmbeddedScripts(string htmlContent)
        {
            var scripts = new List<string>();
            var scriptPattern = @"<script[^>]*>(.*?)</script>";
            var matches = Regex.Matches(htmlContent, scriptPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 1 && !string.IsNullOrWhiteSpace(match.Groups[1].Value))
                {
                    var scriptContent = match.Groups[1].Value.Trim();
                    if (!scriptContent.StartsWith("src=", StringComparison.OrdinalIgnoreCase))
                    {
                        scripts.Add(scriptContent);
                    }
                }
            }

            return scripts;
        }

        /// <summary>
        /// 提取外部JavaScript URL
        /// </summary>
        private static List<string> ExtractExternalScriptUrls(string htmlContent, string baseUrl)
        {
            var urls = new List<string>();
            var scriptPattern = @"<script[^>]*src=""([^""]*)""[^>]*>";
            var matches = Regex.Matches(htmlContent, scriptPattern, RegexOptions.IgnoreCase);
            
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
            {
                return urls;
            }

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 1)
                {
                    var url = match.Groups[1].Value;
                    if (string.IsNullOrWhiteSpace(url))
                        continue;
                        
                    if (url.StartsWith("http") || url.StartsWith("//"))
                    {
                        // 绝对URL或协议相对URL
                        urls.Add(url.StartsWith("//") ? $"https:{url}" : url);
                    }
                    else
                    {
                        // 处理相对URL
                        if (Uri.TryCreate(baseUri, url, out var absoluteUri))
                        {
                            urls.Add(absoluteUri.ToString());
                        }
                    }
                }
            }

            return [.. urls.Distinct()];
        }

        /// <summary>
        /// 下载外部JavaScript
        /// </summary>
        private async Task<string> DownloadExternalScriptAsync(string url)
        {
            try
            {
                await SimulateHumanDelay();
                return await FetchUrlContentAsync(url);
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 提取JSON资源
        /// </summary>
        private static List<JsonResource> ExtractJsonResources(string htmlContent)
        {
            var resources = new List<JsonResource>();
            
            // 提取JSON-LD数据
            var jsonLdPattern = @"<script[^>]*type=""application/ld\+json""[^>]*>(.*?)</script>";
            var jsonLdMatches = Regex.Matches(htmlContent, jsonLdPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);
            
            foreach (Match match in jsonLdMatches)
            {
                if (match.Groups.Count > 1)
                {
                    resources.Add(new JsonResource
                    {
                        Type = "JSON-LD",
                        Content = match.Groups[1].Value.Trim()
                    });
                }
            }

            // 提取其他JSON数据
            var jsonPattern = @"({[^{}]*(((?<counter>{)[^{}]*)+((?<-counter>})[^{}]*)+)*(?(counter)(?!))})";
            var jsonMatches = Regex.Matches(htmlContent, jsonPattern, RegexOptions.Singleline);
            
            foreach (Match match in jsonMatches)
            {
                if (match.Success && IsValidJson(match.Value))
                {
                    resources.Add(new JsonResource
                    {
                        Type = "EmbeddedJSON",
                        Content = match.Value
                    });
                }
            }

            return resources;
        }

        /// <summary>
        /// 验证JSON格式
        /// </summary>
        private static bool IsValidJson(string content)
        {
            try
            {
                System.Text.Json.JsonDocument.Parse(content);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 模拟人类延迟
        /// </summary>
        private async Task SimulateHumanDelay()
        {
            var delay = _config.GetRandomDelay();
            if (delay > 0)
            {
                await Task.Delay(delay);
            }
        }
    }

    /// <summary>
    /// 收集结果类
    /// </summary>
    public class CollectionResult
    {
        public string SourceUrl { get; set; } = string.Empty;
        public string HtmlContent { get; set; } = string.Empty;
        public List<string> EmbeddedScripts { get; set; } = [];
        public List<ExternalScript> ExternalScripts { get; set; } = [];
        public List<JsonResource> JsonResources { get; set; } = [];
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
    }

    /// <summary>
    /// 外部脚本类
    /// </summary>
    public class ExternalScript
    {
        public string Url { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }

    /// <summary>
    /// JSON资源类
    /// </summary>
    public class JsonResource
    {
        public string Type { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }
}