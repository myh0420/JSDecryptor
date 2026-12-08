# robots.txt 策略

## 1. 默认行为

URL 入口默认开启 robots.txt 判定，由 `RequestConfig.RespectRobotsTxt` 控制，默认 `true`。

```csharp
var config = new RequestConfig
{
    RespectRobotsTxt = true
};

var collector = new ResourceCollector(config);
```

命令行等价开关：

```powershell
# 默认遵守
JSDecryptor https://example.com

# 已获得授权、明确忽略
JSDecryptor https://example.com --ignore-robots
```

`--ignore-robots` 只关闭 robots 判定，不会绕过 SSRF 校验、域名白名单或响应体上限。

## 2. 解析语义

实现位于 `JSDecryptor/Network/RobotsPolicy.cs`，采用常见的爬虫语义，不声称覆盖 RFC 9309 的全部细节。

### 2.1 分组选择

1. 按行解析，忽略空行和 `#` 注释，兼容首行 BOM。
2. 连续的 `User-agent` 行归入同一组；出现 `Allow` / `Disallow` 后，下一个 `User-agent` 开始新组。
3. 优先选择与当前 UA 精确匹配（大小写不敏感）的组；没有精确匹配时使用 `*` 组。
4. 默认 UA 为 `JSDecryptor`。
5. 组内规则为空、或所有 `Disallow` 都是空值时，视为全部允许。

### 2.2 路径匹配

- `*` 匹配任意字符序列；
- 规则以 `$` 结尾时表示路径结束锚点，否则自动追加 `*`；
- `?` 按普通字符处理，不做查询串通配；
- 匹配对象是 `PathAndQuery`（路径 + 查询串）；
- 多条规则命中时，模式最长者优先；长度相同且一 Allow 一 Disallow 时，Allow 优先；
- 没有任何规则命中时默认允许。

示例：

```text
User-agent: *
Disallow: /private/
Allow: /private/public/
Disallow: /*.json$
```

- `/private/a.js` → 命中 `Disallow: /private/`，拒绝；
- `/private/public/a.js` → Allow 模式更长，允许；
- `/data/list.json` → 命中 `$` 锚点，拒绝；
- `/data/list.json?x=1` → 不匹配 `$` 锚点，默认允许。

## 3. 抓取与缓存

- 每个 origin（scheme + host + port）缓存一份解析结果；
- 缓存使用 `ConcurrentDictionary<string, Lazy<Task<RobotsRules>>>`，同一个 origin 的并发请求只抓取一次；
- 请求 `/robots.txt` 使用 **3 秒**超时；
- 最多读取 **512KB**，超出部分截断；
- `4xx` / `5xx` / 超时 / 网络错误 / 解析异常一律按 `AllowAll` 降级；
- 失败结果也会进入缓存，避免同一进程内反复重试打满站点。

## 4. 接入点

robots 判定在真正发起资源请求前执行：

| 位置 | 说明 |
| --- | --- |
| `ResourceCollector.CollectFromUrlAsync` | URL 入口 |
| `ResourceCollector` 外部脚本候选 | 候选脚本并发判定 |
| `AdvancedResourceCollector.DeepCollectAsync` | 深度收集入口 |
| `AdvancedResourceCollector.IsUrlSafeToFetchAsync` | 递归链接、外部脚本、样式表统一判定 |

被 robots 拒绝的 URL 不会进入下载与解析流程。入口处先做 SSRF/协议校验，再判定 robots。

## 5. 测试覆盖

`JSDecryptor.Tests/RobotsTests.cs` 覆盖：

- 前缀规则拦截；
- `Allow` 覆盖更短的 `Disallow`；
- `*` 通配与 `$` 结尾锚点；
- 精确 UA 优先于 `*`；
- 空 `Disallow` 视为允许；
- 缓存命中，以及 404 时按允许降级。

## 6. 已知边界

- robots 抓取使用自己的 3 秒超时，当前没有把调用方的 `CancellationToken` 传入这次抓取；上层取消会在后续处理阶段生效。
- 缓存没有 TTL，进程生命周期内复用第一次结果；站点更新 robots.txt 后需要重启进程或调用内部 `ClearCache()`（仅测试可见）。
- 只实现常见的 `User-agent` / `Allow` / `Disallow` / `*` / `$` 语义，不处理 `Crawl-delay`、`Sitemap`、通配优先级的所有边缘差异。
- `--ignore-robots` 只应在本方拥有抓取授权时使用。
