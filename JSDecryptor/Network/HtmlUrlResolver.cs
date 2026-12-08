using System.Text.RegularExpressions;

namespace JSDecryptor.Network
{
    /// <summary>
    /// 把 HTML 里的相对地址解析成绝对地址。
    /// 统一处理 &lt;base href&gt;、协议相对地址（//host/x）以及 data:/javascript: 等不可抓取协议。
    /// </summary>
    internal static class HtmlUrlResolver
    {
        private static readonly Regex BaseHrefRegex = new(
            @"<base\b[^>]*\bhref\s*=\s*(?:""(?<url>[^""]*)""|'(?<url>[^']*)'|(?<url>[^\s""'>]+))",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// 计算页面实际使用的 base URI：优先 &lt;base href&gt;，否则用页面 URL。
        /// </summary>
        public static Uri? GetBaseUri(string htmlContent, string pageUrl)
        {
            if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var pageUri))
                return null;

            var baseMatch = BaseHrefRegex.Match(htmlContent);
            if (baseMatch.Success &&
                Uri.TryCreate(pageUri, baseMatch.Groups["url"].Value.Trim(), out var declaredBase))
            {
                return declaredBase;
            }

            return pageUri;
        }

        /// <summary>
        /// 解析单个地址；非 http/https 或空值返回 null。
        /// </summary>
        public static string? Resolve(Uri? baseUri, string rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl))
                return null;

            var raw = rawUrl.Trim();

            if (raw.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("blob:", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("tel:", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith('#'))
            {
                return null;
            }

            if (baseUri != null && Uri.TryCreate(baseUri, raw, out var absolute))
                return IsHttp(absolute) ? absolute.ToString() : null;

            return Uri.TryCreate(raw, UriKind.Absolute, out var direct) && IsHttp(direct)
                ? direct.ToString()
                : null;
        }

        private static bool IsHttp(Uri uri) =>
            uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
            uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }
}
