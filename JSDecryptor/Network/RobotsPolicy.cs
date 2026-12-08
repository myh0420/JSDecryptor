using System.Collections.Concurrent;
using System.Text;

namespace JSDecryptor.Network;

/// <summary>
/// robots.txt 规则。按 Google 的常见语义实现：最长匹配优先，同长度 Allow 优先；
/// 支持 * 通配与 $ 结尾锚点，? 按查询串字面量处理。
/// </summary>
internal sealed class RobotsRules
{
    public static readonly RobotsRules AllowAll = new([]);

    private readonly List<Rule> _rules;

    private RobotsRules(List<Rule> rules)
    {
        _rules = rules;
    }

    public bool IsAllowed(string pathAndQuery)
    {
        if (string.IsNullOrEmpty(pathAndQuery))
        {
            pathAndQuery = "/";
        }

        Rule? winner = null;
        foreach (var rule in _rules)
        {
            if (!rule.Matches(pathAndQuery))
            {
                continue;
            }

            if (winner == null ||
                rule.Specificity > winner.Specificity ||
                (rule.Specificity == winner.Specificity && rule.Allow && !winner.Allow))
            {
                winner = rule;
            }
        }

        return winner?.Allow ?? true;
    }

    public static RobotsRules Parse(string content, string userAgent = "JSDecryptor")
    {
        var groups = new List<Group>();
        Group? current = null;
        var lastKeyWasUserAgent = false;

        foreach (var rawLine in content.Split('\n'))
        {
            // 去掉注释与首尾空白；BOM 可能出现在第一行。
            var line = rawLine.Trim().TrimStart('\uFEFF');
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var separator = line.IndexOf(':');
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim().ToLowerInvariant();
            var value = line[(separator + 1)..].Trim();

            if (key == "user-agent")
            {
                if (current == null || !lastKeyWasUserAgent)
                {
                    current = new Group();
                    groups.Add(current);
                }

                current.Agents.Add(value);
                lastKeyWasUserAgent = true;
            }
            else if (key is "allow" or "disallow")
            {
                lastKeyWasUserAgent = false;
                current?.Rules.Add(new Rule(key == "allow", value));
            }
        }

        // 有精确匹配当前 UA 的分组时忽略 * 分组，符合主流爬虫的选择顺序。
        var selected = groups
            .Where(g => g.Agents.Any(a => a.Equals(userAgent, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (selected.Count == 0)
        {
            selected = groups.Where(g => g.Agents.Any(a => a == "*")).ToList();
        }

        var rules = selected
            .SelectMany(g => g.Rules)
            .Where(r => r.Pattern.Length > 0)
            .ToList();

        return rules.Count == 0 ? AllowAll : new RobotsRules(rules);
    }

    private sealed class Group
    {
        public List<string> Agents { get; } = [];
        public List<Rule> Rules { get; } = [];
    }

    private sealed class Rule(bool allow, string pattern)
    {
        public bool Allow { get; } = allow;

        public string Pattern { get; } = pattern;

        public int Specificity => Pattern.Length;

        public bool Matches(string pathAndQuery)
        {
            // `$` 表示路径结束：去掉锚点后做完整匹配，不再自动追加 `*`。
            var pattern = Pattern.EndsWith('$') ? Pattern[..^1] : Pattern + "*";

            return WildcardMatch(pattern, pathAndQuery);
        }

        private static bool WildcardMatch(string pattern, string text)
        {
            var p = 0;
            var t = 0;
            var star = -1;
            var match = 0;

            while (t < text.Length)
            {
                if (p < pattern.Length && pattern[p] == text[t])
                {
                    p++;
                    t++;
                }
                else if (p < pattern.Length && pattern[p] == '*')
                {
                    star = p++;
                    match = t;
                }
                else if (star >= 0)
                {
                    p = star + 1;
                    t = ++match;
                }
                else
                {
                    return false;
                }
            }

            while (p < pattern.Length && pattern[p] == '*')
            {
                p++;
            }

            return p == pattern.Length;
        }
    }
}

/// <summary>
/// robots.txt 获取与判定。按 origin 缓存，抓取失败（超时、4xx/5xx、网络错误）按允许处理，
/// 避免因为站点没有 robots.txt 把正常抓取全部挡掉。
/// </summary>
internal static class RobotsPolicy
{
    private const int MaxRobotsBytes = 512 * 1024;

    private static readonly ConcurrentDictionary<string, Lazy<Task<RobotsRules>>> Cache =
        new(StringComparer.OrdinalIgnoreCase);

    public static async Task<bool> IsAllowedAsync(HttpClient client, Uri uri, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(uri);

        var rules = await GetRulesAsync(client, uri, cancellationToken);
        return rules.IsAllowed(uri.PathAndQuery);
    }

    internal static void ClearCache()
    {
        Cache.Clear();
    }

    private static Task<RobotsRules> GetRulesAsync(HttpClient client, Uri uri, CancellationToken cancellationToken)
    {
        var origin = uri.GetLeftPart(UriPartial.Authority);

        var lazy = Cache.GetOrAdd(
            origin,
            _ => new Lazy<Task<RobotsRules>>(
                () => FetchAsync(client, origin),
                LazyThreadSafetyMode.ExecutionAndPublication));

        return lazy.Value;
    }

    private static async Task<RobotsRules> FetchAsync(HttpClient client, string origin)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var response = await client.GetAsync(
                $"{origin}/robots.txt", HttpCompletionOption.ResponseHeadersRead, timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                return RobotsRules.AllowAll;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            var buffer = new byte[MaxRobotsBytes];
            var total = 0;

            while (total < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(total), timeout.Token);
                if (read == 0)
                {
                    break;
                }

                total += read;
            }

            return RobotsRules.Parse(Encoding.UTF8.GetString(buffer, 0, total));
        }
        catch
        {
            // 拿不到 robots.txt 时不阻断抓取；这是常见爬虫的降级策略。
            return RobotsRules.AllowAll;
        }
    }
}
