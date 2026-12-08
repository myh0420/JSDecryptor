using JSDecryptor.Models;
using JSDecryptor.Security;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace JSDecryptor.Network
{
    /// <summary>
    /// 高级资源收集器
    /// 支持动态内容、WebSocket、Service Worker等高级特性
    /// </summary>
    public class AdvancedResourceCollector : IDisposable
    {
        private readonly RequestConfig _config;
        private readonly HttpClient _httpClient;
        private readonly List<string> _discoveredUrls;
        private readonly HashSet<string> _visitedUrls;
        private bool _disposed;

        public AdvancedResourceCollector(RequestConfig? config = null)
        {
            _config = config ?? new();
            _httpClient = CreateHttpClient();
            _discoveredUrls = [];
            _visitedUrls = [];
        }

        /// <summary>
        /// 释放 HttpClient 连接池。
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _httpClient.Dispose();
        }

        /// <summary>
        /// 深度收集资源
        /// </summary>
        public async Task<AdvancedCollectionResult> DeepCollectAsync(
            string url, int maxDepth = 2, CancellationToken cancellationToken = default)
        {
            var result = new AdvancedCollectionResult { RootUrl = url };
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                // 入口校验：字面量 + DNS 解析，挡住直接传入的内网地址/域名。
                var urlValidation = await InputValidator.ValidateUrlAsync(url);
                if (!urlValidation.IsValid)
                {
                    result.Success = false;
                    result.ErrorMessage = $"URL验证失败: {string.Join("; ", urlValidation.Errors)}";
                    return result;
                }

                url = urlValidation.NormalizedValue ?? url;

                if (_config.RespectRobotsTxt && !await RobotsPolicy.IsAllowedAsync(_httpClient, new Uri(url)))
                {
                    result.Success = false;
                    result.ErrorMessage = $"robots.txt 禁止抓取该路径: {new Uri(url).PathAndQuery}";
                    return result;
                }

                await CollectRecursiveAsync(url, result, maxDepth, 0, cancellationToken);

                // 一页都没抓成功时不能报 Success=true，否则调用方拿到空结果却以为抓取完成。
                result.Success = result.Pages.Any(p => p.Success);
                if (!result.Success)
                {
                    result.ErrorMessage = result.Errors.Count > 0
                        ? $"所有页面收集失败（共 {result.Errors.Count} 个错误）"
                        : "没有收集到任何页面";
                }
            }
            catch (OperationCanceledException)
            {
                stopwatch.Stop();
                result.ProcessingTime = stopwatch.Elapsed;
                throw;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"深度收集失败: {ex.Message}";
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;

            return result;
        }

        /// <summary>
        /// 递归收集资源
        /// </summary>
        private const int MaxPages = 200;

        private async Task CollectRecursiveAsync(
            string url, AdvancedCollectionResult result, int maxDepth, int currentDepth,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (currentDepth > maxDepth || _visitedUrls.Contains(url) || result.Pages.Count >= MaxPages)
                return;

            _visitedUrls.Add(url);

            try
            {
                // 获取页面内容
                var pageResult = await CollectPageAsync(url, cancellationToken);
                result.Pages.Add(pageResult);

                // 提取新URL并递归收集
                var newUrls = ExtractAllUrls(pageResult.Content, url);
                foreach (var newUrl in newUrls)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!_visitedUrls.Contains(newUrl) && await IsUrlSafeToFetchAsync(newUrl))
                    {
                        await CollectRecursiveAsync(newUrl, result, maxDepth, currentDepth + 1, cancellationToken);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                result.Errors.Add(new CollectionError
                {
                    Url = url,
                    ErrorMessage = ex.Message,
                    Depth = currentDepth
                });
            }
        }

        /// <summary>
        /// 收集单个页面
        /// </summary>
        private async Task<PageCollectionResult> CollectPageAsync(
            string url, CancellationToken cancellationToken = default)
        {
            var result = new PageCollectionResult { Url = url };

            try
            {
                // 获取HTML内容
                var htmlContent = await FetchUrlContentAsync(url, cancellationToken);
                result.Content = htmlContent;
                result.Success = true;

                // 提取各种资源
                result.Scripts = ExtractScripts(htmlContent);
                result.Stylesheets = ExtractStylesheets(htmlContent);
                result.Images = ExtractImages(htmlContent);
                result.Links = ExtractLinks(htmlContent);
                result.MetaData = ExtractMetaData(htmlContent);

                // 把相对地址统一解析成绝对地址，否则下载阶段会被 IsValidUrl 丢掉。
                ResolvePageResourceUrls(result);

                // 下载外部资源
                await DownloadExternalResourcesAsync(result);
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }

            return result;
        }

        /// <summary>
        /// 提取页面里的所有链接，并把相对地址按 &lt;base href&gt; / 页面 URL 解析成绝对地址。
        /// </summary>
        internal List<string> ExtractAllUrls(string htmlContent, string baseUrl)
        {
            var urls = new List<string>();
            var baseUri = HtmlUrlResolver.GetBaseUri(htmlContent, baseUrl);

            // 提取各种类型的URL
            var urlPatterns = new[]
            {
                @"href\s*=\s*[""']([^""']+)[""']",
                @"src\s*=\s*[""']([^""']+)[""']",
                @"action\s*=\s*[""']([^""']+)[""']",
                @"url\s*\(\s*['""]?([^'""\)]+)['""]?\s*\)"
            };

            foreach (var pattern in urlPatterns)
            {
                var matches = Regex.Matches(htmlContent, pattern, RegexOptions.IgnoreCase);
                foreach (Match match in matches)
                {
                    var resolved = HtmlUrlResolver.Resolve(baseUri, match.Groups[1].Value);
                    if (!string.IsNullOrEmpty(resolved))
                        urls.Add(resolved);
                }
            }

            return [.. urls.Distinct().Where(IsValidUrl)];
        }

        /// <summary>
        /// 把页面内提取到的相对地址解析成绝对地址。
        /// </summary>
        internal static void ResolvePageResourceUrls(PageCollectionResult pageResult)
        {
            var baseUri = HtmlUrlResolver.GetBaseUri(pageResult.Content, pageResult.Url);

            foreach (var script in pageResult.Scripts.Where(s => s.Type == ScriptType.External))
            {
                script.Url = HtmlUrlResolver.Resolve(baseUri, script.Url) ?? script.Url;
            }

            foreach (var style in pageResult.Stylesheets)
            {
                style.Url = HtmlUrlResolver.Resolve(baseUri, style.Url) ?? style.Url;
            }

            foreach (var image in pageResult.Images)
            {
                image.Url = HtmlUrlResolver.Resolve(baseUri, image.Url) ?? image.Url;
            }

            foreach (var link in pageResult.Links)
            {
                link.Url = HtmlUrlResolver.Resolve(baseUri, link.Url) ?? link.Url;
            }
        }

        /// <summary>
        /// 提取脚本
        /// </summary>
        private static List<ScriptResource> ExtractScripts(string htmlContent)
        {
            var scripts = new List<ScriptResource>();

            // 内嵌脚本
            var inlineScriptPattern = @"<script[^>]*>(.*?)</script>";
            var inlineMatches = Regex.Matches(htmlContent, inlineScriptPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);

            foreach (Match match in inlineMatches)
            {
                if (match.Groups.Count > 1 && !string.IsNullOrWhiteSpace(match.Groups[1].Value))
                {
                    scripts.Add(new ScriptResource
                    {
                        Type = ScriptType.Inline,
                        Content = match.Groups[1].Value.Trim(),
                        Url = "inline"
                    });
                }
            }

            // 外部脚本
            var externalScriptPattern = @"<script[^>]*src\s*=\s*[""']([^""']+)[""'][^>]*>";
            var externalMatches = Regex.Matches(htmlContent, externalScriptPattern, RegexOptions.IgnoreCase);

            foreach (Match match in externalMatches)
            {
                if (match.Groups.Count > 1)
                {
                    scripts.Add(new ScriptResource
                    {
                        Type = ScriptType.External,
                        Url = match.Groups[1].Value
                    });
                }
            }

            return scripts;
        }

        /// <summary>
        /// 提取样式表
        /// </summary>
        private static List<StyleResource> ExtractStylesheets(string htmlContent)
        {
            var stylesheets = new List<StyleResource>();

            var pattern = @"<link[^>]*rel\s*=\s*[""']stylesheet[""'][^>]*href\s*=\s*[""']([^""']+)[""'][^>]*>";
            var matches = Regex.Matches(htmlContent, pattern, RegexOptions.IgnoreCase);

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 1)
                {
                    stylesheets.Add(new StyleResource
                    {
                        Url = match.Groups[1].Value
                    });
                }
            }

            return stylesheets;
        }

        /// <summary>
        /// 提取图片
        /// </summary>
        private static List<ImageResource> ExtractImages(string htmlContent)
        {
            var images = new List<ImageResource>();

            var pattern = @"<img[^>]*src\s*=\s*[""']([^""']+)[""'][^>]*>";
            var matches = Regex.Matches(htmlContent, pattern, RegexOptions.IgnoreCase);

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 1)
                {
                    images.Add(new ImageResource
                    {
                        Url = match.Groups[1].Value
                    });
                }
            }

            return images;
        }

        /// <summary>
        /// 提取链接
        /// </summary>
        private static List<LinkResource> ExtractLinks(string htmlContent)
        {
            var links = new List<LinkResource>();

            var pattern = @"<a[^>]*href\s*=\s*[""']([^""']+)[""'][^>]*>";
            var matches = Regex.Matches(htmlContent, pattern, RegexOptions.IgnoreCase);

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 1)
                {
                    links.Add(new LinkResource
                    {
                        Url = match.Groups[1].Value
                    });
                }
            }

            return links;
        }

        /// <summary>
        /// 提取元数据
        /// </summary>
        private static Dictionary<string, string> ExtractMetaData(string htmlContent)
        {
            var metaData = new Dictionary<string, string>();

            var pattern = @"<meta[^>]*name\s*=\s*[""']([^""']+)[""'][^>]*content\s*=\s*[""']([^""']+)[""'][^>]*>";
            var matches = Regex.Matches(htmlContent, pattern, RegexOptions.IgnoreCase);

            foreach (Match match in matches)
            {
                if (match.Groups.Count > 2)
                {
                    metaData[match.Groups[1].Value] = match.Groups[2].Value;
                }
            }

            return metaData;
        }

        /// <summary>
        /// 下载外部资源
        /// </summary>
        private async Task DownloadExternalResourcesAsync(PageCollectionResult pageResult)
        {
            // 下载外部脚本内容
            foreach (var script in pageResult.Scripts.Where(s => s.Type == ScriptType.External))
            {
                if (!await IsUrlSafeToFetchAsync(script.Url))
                {
                    continue;
                }

                try
                {
                    script.Content = await FetchUrlContentAsync(script.Url);
                    script.Downloaded = true;
                }
                catch
                {
                    script.Downloaded = false;
                }
            }

            // 下载样式表内容
            foreach (var style in pageResult.Stylesheets)
            {
                if (!await IsUrlSafeToFetchAsync(style.Url))
                {
                    continue;
                }

                try
                {
                    style.Content = await FetchUrlContentAsync(style.Url);
                    style.Downloaded = true;
                }
                catch
                {
                    style.Downloaded = false;
                }
            }
        }

        /// <summary>
        /// 验证URL有效性
        /// </summary>
        private bool IsValidUrl(string url)
        {
            if (string.IsNullOrEmpty(url))
                return false;

            // 过滤常见无效URL
            var invalidPatterns = new[]
            {
                @"^javascript:",
                @"^mailto:",
                @"^tel:",
                @"^#",
                @"^about:"
            };

            if (invalidPatterns.Any(pattern => Regex.IsMatch(url, pattern)))
                return false;

            // 递归抓取的是页面里出现的链接，必须挡掉 127.0.0.1/内网地址，避免 SSRF。
            return InputValidator.ValidateUrl(url).IsValid;
        }

        /// <summary>
        /// 在真正发起请求前做完整校验：结构 + 字面量 IP + 域名解析结果。
        /// </summary>
        private async Task<bool> IsUrlSafeToFetchAsync(string url)
        {
            if (!IsValidUrl(url))
            {
                return false;
            }

            var validation = await InputValidator.ValidateUrlAsync(url);
            if (!validation.IsValid)
            {
                return false;
            }

            // 递归链接、外部脚本和样式都走这里；robots 不允许的路径直接不下载。
            return !_config.RespectRobotsTxt ||
                   await RobotsPolicy.IsAllowedAsync(_httpClient, new Uri(url));
        }

        private HttpClient CreateHttpClient()
        {
            // 与 ResourceCollector 共用安全 handler：手动重定向 + 连接前过滤内网 IP。
            var handler = SafeHttpClientFactory.CreateHandler();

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
            //return new HttpClient();
        }

        private async Task<string> FetchUrlContentAsync(string url, CancellationToken cancellationToken = default)
        {
            for (int i = 0; i <= _config.RetryCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    using var response = await ResourceCollector.SendWithRedirectsAsync(
                        _httpClient, _config, url, cancellationToken);

                    // 429/503 优先按服务端 Retry-After 退避。
                    if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable &&
                        i < _config.RetryCount)
                    {
                        var retryAfter = response.Headers.RetryAfter?.Delta?.TotalMilliseconds
                            ?? _config.RetryDelay * (i + 1);
                        await Task.Delay(
                            TimeSpan.FromMilliseconds(Math.Clamp(retryAfter, 500, 30_000)),
                            cancellationToken);
                        continue;
                    }

                    response.EnsureSuccessStatusCode();

                    var declaredLength = response.Content.Headers.ContentLength;
                    if (declaredLength > _config.MaxResponseBytes)
                    {
                        throw new InvalidOperationException(
                            $"响应体 {declaredLength} 字节，超过上限 {_config.MaxResponseBytes} 字节: {url}");
                    }

                    var bytes = await ResourceCollector.ReadLimitedBytesAsync(
                        response.Content, _config.MaxResponseBytes, url, cancellationToken);

                    return ResourceCollector.DecodeResponse(
                        bytes,
                        response.Content.Headers.ContentType?.CharSet);
                }
                catch (Exception ex) when (i < _config.RetryCount &&
                                           !cancellationToken.IsCancellationRequested &&
                                           ex is HttpRequestException or TaskCanceledException)
                {
                    await Task.Delay(_config.RetryDelay * (i + 1), cancellationToken);
                    continue;
                }
            }

            throw new Exception($"无法获取URL内容: {url}");
        }

        private async Task SimulateHumanDelay(CancellationToken cancellationToken = default)
        {
            // 实现同前...
            var delay = _config.GetRandomDelay();
            if (delay > 0)
            {
                await Task.Delay(delay, cancellationToken);
            }
            //await Task.Delay(_config.GetRandomDelay());
        }
    }

    /// <summary>
    /// 高级收集结果
    /// </summary>
    public class AdvancedCollectionResult
    {
        public string RootUrl { get; set; } = string.Empty;
        public List<PageCollectionResult> Pages { get; set; } = [];
        public List<CollectionError> Errors { get; set; } = [];
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public TimeSpan ProcessingTime { get; set; }
    }

    /// <summary>
    /// 页面收集结果
    /// </summary>
    public class PageCollectionResult
    {
        public string Url { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public List<ScriptResource> Scripts { get; set; } = [];
        public List<StyleResource> Stylesheets { get; set; } = [];
        public List<ImageResource> Images { get; set; } = [];
        public List<LinkResource> Links { get; set; } = [];
        public Dictionary<string, string> MetaData { get; set; } = [];
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
    }

    /// <summary>
    /// 脚本资源
    /// </summary>
    public class ScriptResource
    {
        public ScriptType Type { get; set; }
        public string Url { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public bool Downloaded { get; set; }
    }

    /// <summary>
    /// 样式资源
    /// </summary>
    public class StyleResource
    {
        public string Url { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public bool Downloaded { get; set; }
    }

    /// <summary>
    /// 图片资源
    /// </summary>
    public class ImageResource
    {
        public string Url { get; set; } = string.Empty;
    }

    /// <summary>
    /// 链接资源
    /// </summary>
    public class LinkResource
    {
        public string Url { get; set; } = string.Empty;
    }

    /// <summary>
    /// 收集错误
    /// </summary>
    public class CollectionError
    {
        public string Url { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public int Depth { get; set; }
    }

    /// <summary>
    /// 脚本类型
    /// </summary>
    public enum ScriptType
    {
        Inline,
        External
    }
}