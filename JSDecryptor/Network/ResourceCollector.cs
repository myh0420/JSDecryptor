using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using JSDecryptor.Models;
using JSDecryptor.Security;

namespace JSDecryptor.Network
{
    /// <summary>
    /// 资源收集器
    /// 负责从网页收集JavaScript和JSON资源
    /// </summary>
    public class ResourceCollector : IDisposable
    {
        private static readonly Regex ScriptTagRegex = new(
            @"<script\b(?<attrs>[^>]*)>(?<body>.*?)</script\s*>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex SrcAttributeRegex = new(
            @"\bsrc\s*=\s*(?:""(?<url>[^""]*)""|'(?<url>[^']*)'|(?<url>[^\s""'>]+))",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex TypeAttributeRegex = new(
            @"\btype\s*=\s*(?:""(?<type>[^""]*)""|'(?<type>[^']*)'|(?<type>[^\s""'>]+))",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly RequestConfig _config;
        private readonly HttpClient _httpClient;
        private bool _disposed;

        public ResourceCollector(RequestConfig? config = null)
        {
            // GBK/GB18030 等代码页默认不可用，注册后才能正确解码国内站点。
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            _config = config ?? new RequestConfig();
            _httpClient = CreateHttpClient();
        }

        /// <summary>
        /// 释放底层 HttpClient；ResourceCollector 被 ApplicationCore 长期持有时避免连接池泄漏。
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _httpClient.Dispose();
        }

        /// <summary>
        /// 创建配置好的HttpClient
        /// </summary>
        private HttpClient CreateHttpClient()
        {
            // ConnectCallback 会在建立 TCP 连接前重新解析并过滤内网地址，
            // 同时关闭自动重定向/系统代理，避免绕过逐跳校验。
            var handler = SafeHttpClientFactory.CreateHandler();

            // 配置安全选项
            handler.SslOptions.RemoteCertificateValidationCallback = (sender, cert, chain, sslPolicyErrors) =>
            {
                if (!_config.ValidateCertificates)
                    return true;

                return sslPolicyErrors == System.Net.Security.SslPolicyErrors.None;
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
        public async Task<CollectionResult> CollectFromUrlAsync(
            string url, CancellationToken cancellationToken = default)
        {
            var result = new CollectionResult { SourceUrl = url };
            cancellationToken.ThrowIfCancellationRequested();

            // 入口先校验：CLI -u 直接传内网地址时不能等到请求阶段才被 HttpClient 拒绝。
            var urlValidation = await InputValidator.ValidateUrlAsync(url);
            if (!urlValidation.IsValid)
            {
                result.Success = false;
                result.ErrorMessage = $"URL验证失败: {string.Join("; ", urlValidation.Errors)}";
                return result;
            }

            url = urlValidation.NormalizedValue ?? url;

            // robots.txt 在抓页面之前判定；抓取失败按允许处理，不会因为站点没有 robots 就报错。
            if (_config.RespectRobotsTxt && !await RobotsPolicy.IsAllowedAsync(_httpClient, new Uri(url)))
            {
                result.Success = false;
                result.ErrorMessage = $"robots.txt 禁止抓取该路径: {new Uri(url).PathAndQuery}";
                return result;
            }

            try
            {
                // 模拟人类行为：随机延迟
                await SimulateHumanDelay(cancellationToken);

                // 获取网页内容
                var htmlContent = await FetchUrlContentAsync(url, cancellationToken);
                result.HtmlContent = htmlContent;

                // 提取内嵌JavaScript
                result.EmbeddedScripts = ExtractEmbeddedScripts(htmlContent);

                // 提取外部JavaScript链接
                var externalScriptUrls = ExtractExternalScriptUrls(htmlContent, url);
                
                // 下载外部JavaScript。限制并发为 4：串行下载几十个脚本会被随机延迟拖到几分钟，
                // 全并发又容易触发站点限流。
                // 页面里的 <script src> 可以指向内网域名，抓取前必须做字面量 + DNS 解析校验，
                // 否则这个工具会变成 SSRF 跳板。
                var candidates = externalScriptUrls
                    .Where(IsAllowedDomain)
                    .Take(Math.Max(0, _config.MaxExternalScripts))
                    .ToArray();

                var checks = await Task.WhenAll(candidates.Select(async candidate =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var validation = await InputValidator.ValidateUrlAsync(candidate);
                    if (!validation.IsValid)
                    {
                        return (Url: candidate, Valid: false);
                    }

                    if (_config.RespectRobotsTxt &&
                        !await RobotsPolicy.IsAllowedAsync(_httpClient, new Uri(candidate)))
                    {
                        return (Url: candidate, Valid: false);
                    }

                    return (Url: candidate, Valid: true);
                }));
                var allowedUrls = checks.Where(c => c.Valid).Select(c => c.Url).ToArray();

                using var downloadGate = new SemaphoreSlim(4);
                var downloadTasks = allowedUrls.Select(async scriptUrl =>
                {
                    await downloadGate.WaitAsync(cancellationToken);
                    try
                    {
                        return (Url: scriptUrl, Content: await DownloadExternalScriptAsync(scriptUrl, cancellationToken));
                    }
                    finally
                    {
                        downloadGate.Release();
                    }
                });

                foreach (var (scriptUrl, scriptContent) in await Task.WhenAll(downloadTasks))
                {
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
        /// 是否为需要手动跟随的重定向状态码。
        /// </summary>
        public static bool IsRedirect(HttpStatusCode status) =>
            status is HttpStatusCode.MultipleChoices
                or HttpStatusCode.MovedPermanently
                or HttpStatusCode.Found
                or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect
                or HttpStatusCode.PermanentRedirect;

        /// <summary>
        /// 发送 GET 并手动跟随重定向。
        /// HttpClient 的自动重定向不会重新校验目标，公共 URL 只要 302 到 127.0.0.1 就能绕过 SSRF 防护；
        /// 这里关闭自动重定向，每一跳都重新过 InputValidator。
        /// </summary>
        public static async Task<HttpResponseMessage> SendWithRedirectsAsync(
            HttpClient client, RequestConfig config, string url, CancellationToken cancellationToken = default)
        {
            var currentUrl = url;

            for (var hop = 0; ; hop++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (hop > config.MaxRedirects)
                {
                    throw new InvalidOperationException($"重定向次数超过 {config.MaxRedirects}: {url}");
                }

                var request = new HttpRequestMessage(HttpMethod.Get, currentUrl);
                request.Headers.UserAgent.ParseAdd(config.GetRandomUserAgent());

                var response = await client.SendAsync(request, cancellationToken);
                if (!IsRedirect(response.StatusCode))
                {
                    return response;
                }

                using (response)
                {
                    if (!config.AllowRedirects)
                    {
                        throw new HttpRequestException($"目标返回重定向，但重定向已禁用: {currentUrl}");
                    }

                    var location = response.Headers.Location
                        ?? throw new HttpRequestException($"重定向缺少 Location: {currentUrl}");
                    var target = location.IsAbsoluteUri
                        ? location
                        : new Uri(new Uri(currentUrl), location);

                    var redirectValidation = await InputValidator.ValidateUrlAsync(target.ToString());
                    if (!redirectValidation.IsValid)
                    {
                        throw new InvalidOperationException($"重定向目标被拒绝（可能是内网地址）: {target}");
                    }

                    currentUrl = target.ToString();
                }
            }
        }

        /// <summary>
        /// 获取URL内容
        /// </summary>
        private async Task<string> FetchUrlContentAsync(string url, CancellationToken cancellationToken = default)
        {
            for (int i = 0; i <= _config.RetryCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    using var response = await SendWithRedirectsAsync(
                        _httpClient, _config, url, cancellationToken);

                    // 429/503 优先按服务端 Retry-After 退避，避免把限流打成封禁。
                    if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable &&
                        i < _config.RetryCount)
                    {
                        await Task.Delay(GetRetryDelay(response, i), cancellationToken);
                        continue;
                    }

                    response.EnsureSuccessStatusCode();

                    var declaredLength = response.Content.Headers.ContentLength;
                    if (declaredLength > _config.MaxResponseBytes)
                    {
                        throw new InvalidOperationException(
                            $"响应体 {declaredLength} 字节，超过上限 {_config.MaxResponseBytes} 字节: {url}");
                    }

                    var bytes = await ReadLimitedBytesAsync(
                        response.Content, _config.MaxResponseBytes, url, cancellationToken);

                    return DecodeResponse(bytes, response.Content.Headers.ContentType?.CharSet);
                }
                catch (Exception ex) when (i < _config.RetryCount &&
                                           ex is HttpRequestException or TaskCanceledException)
                {
                    await Task.Delay(_config.RetryDelay * (i + 1), cancellationToken);
                    continue;
                }
            }

            throw new Exception($"无法获取URL内容: {url}");
        }

        /// <summary>
        /// 计算 429/503 的退避时长：优先 Retry-After，其次线性退避，并限制在 30 秒内。
        /// </summary>
        private TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
        {
            var retryAfter = response.Headers.RetryAfter;

            double milliseconds;
            if (retryAfter?.Delta is { } delta)
                milliseconds = delta.TotalMilliseconds;
            else if (retryAfter?.Date is { } date)
                milliseconds = (date - DateTimeOffset.Now).TotalMilliseconds;
            else
                milliseconds = _config.RetryDelay * (attempt + 1);

            return TimeSpan.FromMilliseconds(Math.Clamp(milliseconds, 500, 30_000));
        }

        /// <summary>
        /// 按响应头 charset 解码；未声明 charset 时先按严格 UTF-8 尝试，
        /// 失败再回退 GB18030，避免国内 GBK 站点整页乱码。
        /// </summary>
        /// <summary>
        /// 流式读取响应体，超过上限立即中止。
        /// ReadAsByteArrayAsync 会先把整个响应读进内存再检查，遇到超大文件会直接把进程撑爆。
        /// </summary>
        public static async Task<byte[]> ReadLimitedBytesAsync(
            HttpContent content, long maxBytes, string url, CancellationToken cancellationToken = default)
        {
            await using var stream = await content.ReadAsStreamAsync(cancellationToken);
            using var buffer = new MemoryStream();

            var chunk = new byte[81920];
            long total = 0;
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
            {
                total += read;
                if (total > maxBytes)
                {
                    throw new InvalidOperationException(
                        $"响应体超过上限 {maxBytes} 字节，已中止: {url}");
                }

                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }

        internal static string DecodeResponse(byte[] bytes, string? charset)
        {
            if (!string.IsNullOrWhiteSpace(charset))
            {
                try
                {
                    return Encoding.GetEncoding(charset.Trim().Trim('"', '\''))
                        .GetString(bytes);
                }
                catch (ArgumentException)
                {
                    // 未知 charset，走下面的探测逻辑。
                }
            }

            try
            {
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                try
                {
                    return Encoding.GetEncoding("GB18030").GetString(bytes);
                }
                catch (ArgumentException)
                {
                    return Encoding.UTF8.GetString(bytes);
                }
            }
        }

        /// <summary>
        /// 提取内嵌JavaScript。
        /// 带 src 的标签属于外部脚本，必须跳过；JSON-LD、模板等非 JS 类型也不能当脚本收录。
        /// </summary>
        internal static List<string> ExtractEmbeddedScripts(string htmlContent)
        {
            var scripts = new List<string>();

            foreach (Match match in ScriptTagRegex.Matches(htmlContent))
            {
                var attributes = match.Groups["attrs"].Value;

                // 有 src 就是外部脚本，标签之间的内容只是 fallback/空白，不能算内嵌脚本。
                if (SrcAttributeRegex.IsMatch(attributes))
                    continue;

                var typeMatch = TypeAttributeRegex.Match(attributes);
                if (typeMatch.Success && !IsJavaScriptType(typeMatch.Groups["type"].Value))
                    continue;

                var scriptContent = match.Groups["body"].Value.Trim();
                if (!string.IsNullOrWhiteSpace(scriptContent))
                    scripts.Add(scriptContent);
            }

            return scripts;
        }

        private static bool IsJavaScriptType(string type)
        {
            if (string.IsNullOrWhiteSpace(type))
                return true;

            var normalized = type.Trim().ToLowerInvariant();
            return normalized is "module" or "text/js" or "application/js" or "text/javascript" or "application/javascript"
                || normalized.Contains("ecmascript", StringComparison.Ordinal);
        }

        /// <summary>
        /// 提取外部JavaScript URL。
        /// 支持单引号、双引号和无引号属性，并按 &lt;base href&gt; 解析相对地址。
        /// </summary>
        internal static List<string> ExtractExternalScriptUrls(string htmlContent, string baseUrl)
        {
            var urls = new List<string>();
            var baseUri = HtmlUrlResolver.GetBaseUri(htmlContent, baseUrl);

            foreach (Match match in ScriptTagRegex.Matches(htmlContent))
            {
                var srcMatch = SrcAttributeRegex.Match(match.Groups["attrs"].Value);
                if (!srcMatch.Success)
                    continue;

                var resolved = HtmlUrlResolver.Resolve(baseUri, srcMatch.Groups["url"].Value);
                if (!string.IsNullOrEmpty(resolved))
                    urls.Add(resolved);
            }

            return [.. urls.Distinct()];
        }

        /// <summary>
        /// 下载外部JavaScript
        /// </summary>
        private async Task<string> DownloadExternalScriptAsync(
            string url, CancellationToken cancellationToken = default)
        {
            try
            {
                await SimulateHumanDelay(cancellationToken);
                return await FetchUrlContentAsync(url, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // 取消不是“下载失败”，必须让调用方看到。
                throw;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 域名白名单校验；未配置白名单时不限制。
        /// </summary>
        private bool IsAllowedDomain(string url)
        {
            if (_config.AllowedDomains.Count == 0)
                return true;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;

            return _config.AllowedDomains.Any(domain =>
                !string.IsNullOrWhiteSpace(domain) &&
                (uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
                 uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase)));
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
        private async Task SimulateHumanDelay(CancellationToken cancellationToken = default)
        {
            var delay = _config.GetRandomDelay();
            if (delay > 0)
            {
                await Task.Delay(delay, cancellationToken);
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