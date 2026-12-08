# 取消与超时

## 1. 设计目标

取消要满足三件事：

1. **能停**：批量处理中按 `Ctrl+C` 后不再调度新文件，正在处理的脚本在下一个阶段边界停止；
2. **不被误判**：取消不能被 `catch (Exception)` 吞成 `Success=false`，也不能被记成“单个文件失败”；
3. **不产生半成品**：取消发生在写文件之前时，不留下不完整产物。

## 2. 支持取消的入口

### 基础核心

```csharp
Task<ProcessedResource> ProcessScriptAsync(
    string content,
    string description,
    string? passphrase = null,
    string sourceUrl = "",
    CancellationToken cancellationToken = default);

Task<ProcessResult> ProcessUrlAsync(
    string url,
    string? outputDirectory = null,
    string? passphrase = null,
    CancellationToken cancellationToken = default);

Task<BatchProcessResult> ProcessDirectoryAsync(
    string directoryPath,
    string? outputDirectory = null,
    string? passphrase = null,
    int maxDegreeOfParallelism = 4,
    bool retainContents = true,
    CancellationToken cancellationToken = default);
```

### 增强核心

```csharp
Task<ProcessedResource> ProcessContentAsync(
    string content,
    string description = "内容",
    string? passphrase = null,
    string? sourceUrl = null,
    CancellationToken cancellationToken = default);

Task<ProcessedResource> ProcessFileOptimizedAsync(
    string filePath,
    string? outputDirectory = null,
    string? passphrase = null,
    string? sourceUrl = null,
    CancellationToken cancellationToken = default);

Task<EnhancedProcessResult> ProcessUrlOptimizedAsync(
    string url,
    string? outputDirectory = null,
    string? passphrase = null,
    CancellationToken cancellationToken = default);

Task<EnhancedBatchResult> ProcessDirectoryOptimizedAsync(
    string directoryPath,
    string? outputDirectory = null,
    string? passphrase = null,
    bool retainContents = true,
    CancellationToken cancellationToken = default);
```

### 安全门面

```csharp
Task<SecureProcessResult> ProcessUrlSecurelyAsync(
    string url, string? outputDirectory = null,
    CancellationToken cancellationToken = default);

Task<SecureProcessResult> ProcessFileSecurelyAsync(
    string filePath, string? outputDirectory = null,
    CancellationToken cancellationToken = default);

Task<SecureProcessResult> ProcessContentSecurelyAsync(
    string content,
    CancellationToken cancellationToken = default);
```

### 反混淆器

```csharp
string JsDeobfuscator.Deobfuscate(
    string code,
    CancellationToken cancellationToken = default);

DeobfuscationResult AdvancedDeobfuscator.Deobfuscate(
    string code,
    DeobfuscationConfig? options = null,
    CancellationToken cancellationToken = default);
```

### 资源收集

```csharp
Task<CollectionResult> ResourceCollector.CollectFromUrlAsync(
    string url,
    CancellationToken cancellationToken = default);

Task<AdvancedCollectionResult> AdvancedResourceCollector.DeepCollectAsync(
    string url,
    int maxDepth = 2,
    CancellationToken cancellationToken = default);
```

取消会透传到 HTTP 请求、响应体读取、重试退避和随机延迟；下载外部脚本时的 `OperationCanceledException` 不会被 `catch` 吞成空内容。

## 3. 检查点位置

`ApplicationCore.ProcessScriptAsync` 在每个阶段之间检查：

```text
开始
 → 解密
 → 检查
 → 解压缩
 → 检查
 → 混淆评分 / 基础反混淆
 → 检查
 → 高级反混淆
 → 完成
```

`AdvancedDeobfuscator.Deobfuscate` 在 Packer 解包后、数组解密、函数解包、表达式简化、字符串提取、常量传播、死代码移除、变量名还原、基础反混淆、格式化之间都检查。

`ProcessDirectoryAsync` 的并行体在每个文件开始时也会检查；`Parallel.ForEachAsync` 的调度令牌同时来自上层令牌。

## 4. 异常语义

取消统一抛 `OperationCanceledException`（或派生类型）。

关键实现点：

- `ApplicationCore.ProcessScriptAsync` 的内部 `catch (Exception)` 之前有 `catch (OperationCanceledException) { throw; }`；
- `ProcessUrlAsync`、`ProcessDirectoryAsync` 的批量 lambda、`EnhancedApplicationCore` 的 URL/目录入口、`SecureApplicationCore` 三个入口同样先重抛取消；
- `AdvancedDeobfuscator` 的 `catch (Exception)` 前也会重抛取消，避免“反混淆失败”覆盖取消；
- 批量 lambda 不会把取消写进 `processed[index]`，否则整批会继续跑完。

因此调用方可以这样区分：

```csharp
try
{
    var result = await core.ProcessDirectoryAsync(input, output, cancellationToken: token);
}
catch (OperationCanceledException)
{
    // 用户取消，不是业务失败
}
```

不要用 `result.Success == false` 判断取消；取消路径不会正常返回结果。

## 5. 使用示例

```csharp
using var cts = new CancellationTokenSource();

// 10 秒后取消
cts.CancelAfter(TimeSpan.FromSeconds(10));

using var core = new EnhancedApplicationCore();

try
{
    var result = await core.ProcessDirectoryOptimizedAsync(
        @"D:\samples",
        @"D:\samples\out",
        retainContents: false,
        cancellationToken: cts.Token);

    Console.WriteLine($"成功 {result.ProcessedFiles.Count(f => f.Success)}");
}
catch (OperationCanceledException)
{
    Console.WriteLine("已取消");
}
```

CLI：

```powershell
JSDecryptor -d .\scripts --out .\output --recursive
# 处理中按 Ctrl+C
```

`--json` 模式下输出：

```json
{"success":false,"error":"操作已取消"}
```

## 6. 边界与限制

- 取消是**协作式**的：只在检查点生效。单次同步解密、解压、正则变换或 AST 解析执行期间不会被打断，会在该操作返回后的下一个检查点退出。
- `ProcessScriptAsync` 使用 `Task.Run` 执行 CPU 密集阶段；取消令牌没有传给 `Task.Run` 本身，而是在任务体内部检查，因此已开始的任务会走到检查点后退出。
- 批量即时落盘时，取消可能发生在某个文件已经写完、下一个文件尚未开始的时刻；已写完的完整文件会保留，不会回滚。
- robots.txt 抓取当前使用独立的 3 秒超时，不接收上层取消令牌；详见 [robots.txt 策略](robots.md)。

## 7. 测试覆盖

`JSDecryptor.Tests/CancellationTests.cs`：

- 预取消令牌下 `ProcessScriptAsync` 抛 `OperationCanceledException`；
- 未取消时同一路径仍成功；
- `AdvancedDeobfuscator` 预取消抛异常；
- `JsDeobfuscator` 预取消抛异常；
- `EnhancedApplicationCore.ProcessContentAsync` 预取消抛异常；
- `EnhancedApplicationCore.ProcessDirectoryOptimizedAsync` 预取消抛异常。
