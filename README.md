# JavaScript解密器 - 完整项目说明和使用示例

## 项目概述

**JavaScript解密器**是一个基于C# .NET 8.0开发的综合性工具，专门用于获取、解密、解压缩和分析加密压缩的JavaScript内容。该项目采用模块化设计，支持插件系统，提供完整的代码分析和处理能力。

## 详细文档

`docs/` 下按主题维护详细说明，本 README 只保留总览和示例：

| 文档 | 内容 |
| --- | --- |
| [docs/README.md](docs/README.md) | 文档索引与维护约定 |
| [docs/architecture.md](docs/architecture.md) | 模块划分、处理链路、三套门面关系 |
| [docs/cli.md](docs/cli.md) | 全部参数、退出码、批量行为 |
| [docs/robots.md](docs/robots.md) | robots.txt 规则、缓存、接入点与边界 |
| [docs/cancellation.md](docs/cancellation.md) | 取消令牌 API、检查点、CLI 行为 |
| [docs/ast-transforms.md](docs/ast-transforms.md) | AST 死代码消除与变量重命名规则 |
| [docs/output-directory.md](docs/output-directory.md) | 输出目录守卫与批量路径规则 |
| [docs/testing.md](docs/testing.md) | 测试分层、运行命令、CI 与新增用例约定 |

## 完整项目结构

```
JSDecryptor/
├── Core/                           # 核心协调模块
│   ├── ApplicationCore.cs          # 应用程序核心
│   ├── EnhancedApplicationCore.cs  # 增强应用程序核心
│   ├── SecureApplicationCore.cs    # 带输入/路径校验的安全门面
│   ├── ProcessingDirectoryGuard.cs # 输出目录校验与安全工作空间
│   └── PluginSystem.cs             # 插件系统
├── Crypto/                         # 加密解密模块
│   ├── DecryptionService.cs        # 解密服务
│   └── EncryptionDetector.cs       # 加密检测器
├── Decompression/                  # 解压缩模块
│   ├── GZipDecompressor.cs         # GZip解压缩器
│   ├── DeflateDecompressor.cs      # Deflate解压缩器
│   ├── CompressionService.cs       # 压缩服务
│   └── CompressionRestorePlugin.cs # 压缩代码还原插件
├── Deobfuscation/                  # 反混淆模块
│   ├── JsDeobfuscator.cs           # 基础反混淆器
│   ├── AdvancedDeobfuscator.cs     # 高级反混淆器
│   ├── MachineLearningDeobfuscator.cs # 机器学习反混淆器
│   ├── PackerDecoder.cs            # Dean Edwards packer 解包
│   ├── JsCodeScanner.cs            # 字面量/括号轻量扫描
│   ├── JsAstValidator.cs           # Acornima AST 语法校验
│   ├── AstDeadCodeRemover.cs       # AST 级常量分支/不可达尾部删除
│   ├── AstVariableRenamer.cs       # AST 级函数内短名 var 重命名
│   └── RegexDecryptorPlugin.cs     # 正则表达式解密插件
├── Network/                        # 网络模块
│   ├── ResourceCollector.cs        # 资源收集器
│   ├── SafeHttpClientFactory.cs    # 连接期 SSRF 防护的 HttpClient 工厂
│   ├── RobotsPolicy.cs             # robots.txt 解析/缓存/判定
│   └── AdvancedResourceCollector.cs # 高级资源收集器
├── Analysis/                       # 分析模块
│   ├── DependencyAnalyzerPlugin.cs # 依赖分析插件
│   ├── ObfuscationDetectorPlugin.cs # 混淆检测插件
│   ├── PerformanceAnalyzerPlugin.cs # 性能分析插件
│   ├── CompatibilityCheckerPlugin.cs # 兼容性检查插件
│   └── CodeQualityEvaluatorPlugin.cs # 代码质量评估插件
├── Security/                       # 安全模块
│   ├── InputValidator.cs           # 输入校验
│   ├── FileSystemSecurityManager.cs # 文件系统安全
│   ├── MalwareDetectorPlugin.cs    # 恶意代码检测插件
│   └── SecureExceptionHandler.cs   # 安全异常处理
├── Utils/                          # 工具模块
│   ├── FileHelper.cs               # 文件操作工具
│   ├── BatchOutputPath.cs          # 批量输出路径/重名编号规则
│   ├── JsonHelper.cs               # JSON处理工具
│   ├── Logger.cs                   # 日志记录器
│   └── PerformanceOptimizer.cs     # 性能优化器
├── Models/                         # 数据模型
│   ├── RequestConfig.cs            # 请求配置
│   ├── DecryptionResult.cs         # 解密结果
│   └── (其他模型类)
└── Program.cs                      # 主程序入口
```

## 环境要求

- **开发环境**: Visual Studio 2022
- **目标框架**: .NET 8.0
- **依赖包**:
  - Newtonsoft.Json (13.0.3+)
  - System.Text.Encoding.CodePages (8.0.0+)

## 快速开始

### 1. 编译项目

```bash
# 使用.NET CLI
dotnet build

# 运行回归测试（255 个用例）
dotnet test JSDecryptor.Tests/JSDecryptor.Tests.csproj

# 或使用Visual Studio 2022打开解决方案文件
```

CI 配置在 `.github/workflows/ci.yml`，在 `windows-latest` 上执行 restore / build / test。

### 2. 基础使用

#### 命令行模式

```bash
# 从URL收集并解密资源
JSDecryptor https://example.com
JSDecryptor https://example.com -k "your-passphrase" --out ./output

# 默认遵守 robots.txt；确认有授权、需要忽略时显式关闭
JSDecryptor https://example.com --ignore-robots

# 处理本地加密文件（-k 用于 CryptoJS OpenSSL 等需要口令的格式）
JSDecryptor -f encrypted.js
JSDecryptor -f encrypted.js -k "your-passphrase"

# 把解密结果直接写入文件（失败时不落盘）
JSDecryptor -f encrypted.js -k "your-passphrase" --out decrypted.js

# 解密后继续做混淆评分与反混淆，输出最终脚本
JSDecryptor -f packed.js --deobfuscate --out readable.js
JSDecryptor -e "eval(function(p,a,c,k,e,d){...})" --deobfuscate --json
JSDecryptor -d ./scripts --out ./output --recursive --deobfuscate

# 直接解密内容；U2FsdGVkX1... 为 CryptoJS OpenSSL 格式
JSDecryptor -e "U2FsdGVkX1+v2p2gL5bZ..." -k "your-passphrase"
JSDecryptor -e "U2FsdGVkX1+v2p2gL5bZ..." -k "your-passphrase" --out result.js

# 输出 JSON，便于脚本消费
JSDecryptor -e "U2FsdGVkX1+v2p2gL5bZ..." -k "your-passphrase" --json

# 批量解密目录，默认只处理一层；--recursive 递归并保留相对目录结构
JSDecryptor -d ./scripts --out ./output
JSDecryptor -d ./scripts --out ./output --recursive -k "your-passphrase" --json

# 大目录并行处理（1-8，默认 1；输出 JSON 会按相对路径排序，结果可复现）
JSDecryptor -d ./scripts --out ./output --recursive --jobs 4

# 逐文件回显处理结果，便于观察长任务进度（与 --json 同用时自动静默，保证纯 JSON）
JSDecryptor -d ./scripts --out ./output --recursive --verbose

# 进入交互模式
JSDecryptor -i
```

退出码：`0` 表示本次运行全部成功；`1` 表示参数错误或存在解密失败的文件。`--json` 模式下退出码含义相同，便于 CI/批量脚本判断。

默认只做“解密 + 解压”，不改变脚本内容；加 `--deobfuscate` 后走与库层一致的完整链路（混淆评分 → 基础反混淆 → 高级反混淆），`--json` 会额外输出 `obfuscationScore`、`decompressionApplied`、`basicDeobfuscationApplied`、`advancedDeobfuscationApplied`。

`-d` 的 JSON 汇总包含 `total / succeeded / failed / skipped`。非 GZip 的二进制文件（图片、压缩包等）和超过 64MB 的文件会被跳过并计入 `skipped`，不算失败，也不会写出乱码产物。递归时会自动跳过 `.git` 与 `node_modules` 目录，以及 `.bak/.tmp` 中间文件。单次最多处理 100,000 个文件，超过时直接报错退出，避免误选盘符根目录后长时间空转。

批量处理中按 `Ctrl+C` 会停止调度新文件；取消令牌已透传到正在处理的单个脚本的解密/解压缩/基础反混淆/高级反混淆各阶段之间，该文件会在下一个阶段边界抛出 `OperationCanceledException`，不会把取消记成“这个文件失败”，批量调度随即停止。`--json` 模式会输出 `{"success":false,"error":"操作已取消"}`。

#### 交互模式示例

```bash
=== JavaScript解密器 ===
版本: 1.0.0
开发环境: .NET 8.0 + VS2022

请选择操作:
1. 从URL收集资源
2. 解密本地文件  
3. 直接解密内容
4. 设置解密密钥
5. 退出
选择: 1
请输入URL: https://example.com
```

## 核心功能详解

### 1. 加密解密系统

```csharp
using JSDecryptor.Crypto;

// 创建解密服务
var decryptionService = new DecryptionService();

// 为特定URL添加密钥
decryptionService.AddKeyForUrl("https://example.com", "my-secret-key");

// 自动解密内容
var result = decryptionService.AutoDecrypt(encryptedContent, "https://example.com");

if (result.Success)
{
    Console.WriteLine($"解密成功!");
    Console.WriteLine($"加密类型: {result.EncryptionType}");
    Console.WriteLine($"解密方法: {result.DecryptionMethod}");
    Console.WriteLine($"解密内容: {result.DecryptedContent}");
}
```

**支持的加密类型**:
- Base64编码
- AES加密 (128/192/256位)
- RSA加密（仅识别特征，未实现自动解密）
- CryptoJS OpenSSL（`U2FsdGVkX1...`，需通过 `-k/--key` 提供口令）
- GZip压缩
- Deflate压缩（含无 zlib 头的 raw deflate，检测阶段会实际解压验证）
- JavaScript混淆

本地文件与批量目录统一按“严格 UTF-8 → 失败回退 GB18030”解码，GZip/含 NUL 的二进制负载按 Latin1 保留原始字节；大量国内老脚本是 GBK 编码，不会再被当成乱码二进制跳过。

> 解压阶段默认限制输出为 64MB，超过时抛出 `DecompressionLimitExceededException`，防止小体积压缩包解出数 GB 内容；单文件入口同样默认只读取 64MB。

检测阶段不再只看关键词：AES 需要“算法标记 + 加解密调用”，或可解码且长度按 16 字节对齐的 Base64；JS 混淆的强特征（`_0x`、`\x`、`\u`、Packer 头等）命中任意一个即可，弱特征（`eval`、普通 `function` 等）需要至少两个，减少把普通代码误判成混淆。

### 2. 资源收集系统

```csharp
using JSDecryptor.Network;

// 基础资源收集
var collector = new ResourceCollector();
var result = await collector.CollectFromUrlAsync("https://example.com");

// 高级深度收集
var advancedCollector = new AdvancedResourceCollector();
var deepResult = await advancedCollector.DeepCollectAsync("https://example.com", maxDepth: 2);
```

**收集功能**:
- 内嵌JavaScript提取
- 外部JavaScript下载
- JSON资源识别
- CSS样式表收集
- 图片链接提取
- 元数据分析

### 3. 反混淆系统

```csharp
using JSDecryptor.Deobfuscation;

// 基础反混淆
var deobfuscator = new JsDeobfuscator();
var basicResult = deobfuscator.Deobfuscate(obfuscatedCode);

// 高级反混淆
var advancedDeobfuscator = new AdvancedDeobfuscator();
var advancedResult = advancedDeobfuscator.Deobfuscate(obfuscatedCode);

// Dean Edwards packer 解包（也可由高级反混淆自动触发）
if (PackerDecoder.TryUnpack(obfuscatedCode, out var unpacked))
    Console.WriteLine(unpacked);

// 机器学习反混淆
var mlDeobfuscator = new MachineLearningDeobfuscator();
var mlResult = mlDeobfuscator.Process(obfuscatedCode, new PluginContext());
```

**反混淆技术**:
- Dean Edwards packer 解包（`eval(function(p,a,c,k,e,d){...})`）
- 字符串解密（十六进制、Unicode、八进制）
- 死代码清除
- 函数内联
- 数组还原
- 正则表达式解密
- 基于机器学习的智能反混淆
- AST 语法校验（Acornima）与失败回滚
- AST 级死代码消除（`if(false/true)`、`!0/!1` 常量分支折叠；只删 `return/throw/break/continue` 之后纯表达式的不可达尾部；涉及声明提升、`eval`/`with` 时自动放弃）
- AST 级变量重命名（只改函数内短名 `var`，要求作用域内唯一声明、无嵌套遮蔽、所有出现都是普通标识符、且能从初始化表达式推断语义；属性键/标签/简写属性一律跳过，改完重新解析）

### 4. 插件系统

```csharp
using JSDecryptor.Core;

// 创建插件系统
var pluginSystem = new PluginSystem();

// 注册内置插件
pluginSystem.RegisterPlugin(new MalwareDetectorPlugin());
pluginSystem.RegisterPlugin(new CodeQualityEvaluatorPlugin());
pluginSystem.RegisterPlugin(new PerformanceAnalyzerPlugin());

// 加载外部插件
pluginSystem.LoadPlugins("Plugins");

// 处理内容
var context = new PluginContext { SourceUrl = "example.js" };
var pluginResult = pluginSystem.ProcessContent(javascriptCode, context);
```

**内置插件列表**:
1. **代码美化器** - 自动格式化代码
2. **正则表达式解密器** - 处理正则加密
3. **恶意代码检测器** - 安全威胁识别
4. **依赖分析器** - 模块依赖分析
5. **压缩代码还原器** - 还原压缩代码
6. **混淆检测器** - 深度混淆分析
7. **性能分析器** - 性能瓶颈识别
8. **兼容性检查器** - 浏览器兼容性
9. **代码质量评估器** - 全面质量评估
10. **机器学习反混淆器** - 智能反混淆

## 完整使用示例

### 示例1：完整的URL处理流程

```csharp
using JSDecryptor.Core;
using JSDecryptor.Models;

class Program
{
    static async Task Main(string[] args)
    {
        // 创建增强应用程序核心
        var core = new EnhancedApplicationCore();
        
        // 加载外部插件
        core.LoadExternalPlugins("Plugins");
        
        // 处理URL
        var result = await core.ProcessUrlOptimizedAsync(
            "https://example.com", 
            "Output_Results"
        );

        if (result.Success)
        {
            Console.WriteLine("✅ 处理成功!");
            Console.WriteLine($"📊 性能统计:");
            Console.WriteLine($"   总耗时: {result.ProcessingTime.TotalSeconds:F2}秒");
            Console.WriteLine($"   缓存命中率: {result.PerformanceStats.CacheHitRate:P2}");
            Console.WriteLine($"   处理文件数: {result.ProcessedPages.Sum(p => p.ProcessedScripts.Count)}");
            
            // 显示详细分析结果
            foreach (var page in result.ProcessedPages)
            {
                Console.WriteLine($"\n📄 页面: {page.Url}");
                foreach (var script in page.ProcessedScripts)
                {
                    Console.WriteLine($"   📜 脚本: {script.Description}");
                    Console.WriteLine($"      原始大小: {script.OriginalSize} 字符");
                    Console.WriteLine($"      最终大小: {script.FinalSize} 字符");
                    Console.WriteLine($"      压缩率: {(1 - script.CompressionRatio):P2}");
                    
                    // 显示插件处理结果
                    if (script.PluginResults != null)
                    {
                        Console.WriteLine($"      应用插件: {string.Join(", ", script.PluginResults.SuccessfulPlugins)}");
                    }
                }
            }
        }
        else
        {
            Console.WriteLine($"❌ 处理失败: {result.ErrorMessage}");
        }
    }
}
```

### 示例2：批量文件处理

> 命令行等价：`JSDecryptor -d InputFiles --out OutputResults`（只输出解密结果，不生成分析报告）。
> 下例使用 `EnhancedApplicationCore`，会额外跑插件分析并写报告，适合需要评估报告的批量场景。

```csharp
using JSDecryptor.Core;
using JSDecryptor.Utils;

class BatchProcessor
{
    static async Task Main(string[] args)
    {
        var core = new EnhancedApplicationCore();
        var optimizer = new PerformanceOptimizer();
        
        // 批量处理目录；大目录可加 retainContents:false，处理完一个文件立即落盘并释放内容
        var batchResult = await core.ProcessDirectoryOptimizedAsync(
            "InputFiles",
            "OutputResults"
        );

        Console.WriteLine("🎯 批量处理完成!");
        Console.WriteLine($"📁 源目录: {batchResult.SourceDirectory}");
        Console.WriteLine($"📊 处理统计:");
        Console.WriteLine($"   总文件数: {batchResult.ProcessedFiles.Count}");
        Console.WriteLine($"   成功数: {batchResult.ProcessedFiles.Count(f => f.Success)}");
        Console.WriteLine($"   失败数: {batchResult.ProcessedFiles.Count(f => !f.Success)}");
        Console.WriteLine($"   总耗时: {batchResult.ProcessingTime.TotalSeconds:F2}秒");

        // 显示性能优化统计
        var stats = batchResult.PerformanceStats;
        Console.WriteLine($"\n⚡ 性能统计:");
        Console.WriteLine($"   缓存命中: {stats.CacheHits} 次");
        Console.WriteLine($"   缓存未命中: {stats.CacheMisses} 次");
        Console.WriteLine($"   平均处理时间: {stats.AverageProcessingTime.TotalMilliseconds:F2}ms");
        Console.WriteLine($"   内存使用: {FileHelper.GetHumanReadableSize(stats.MemoryUsage)}");

        // 生成详细报告
        await GenerateBatchReport(batchResult);
    }

    static async Task GenerateBatchReport(EnhancedBatchResult result)
    {
        var report = new StringBuilder();
        report.AppendLine("=== 批量处理详细报告 ===");
        report.AppendLine($"处理时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine($"总文件数: {result.ProcessedFiles.Count}");
        
        var successfulFiles = result.ProcessedFiles.Where(f => f.Success).ToList();
        var failedFiles = result.ProcessedFiles.Where(f => !f.Success).ToList();
        
        report.AppendLine($"成功文件: {successfulFiles.Count}");
        report.AppendLine($"失败文件: {failedFiles.Count}");
        report.AppendLine();

        // 成功文件统计
        if (successfulFiles.Any())
        {
            report.AppendLine("✅ 成功文件详情:");
            foreach (var file in successfulFiles.Take(10)) // 显示前10个
            {
                report.AppendLine($"  📄 {Path.GetFileName(file.FilePath)}");
                report.AppendLine($"     原始大小: {file.OriginalSize} 字符");
                report.AppendLine($"     最终大小: {file.FinalSize} 字符");
                report.AppendLine($"     压缩率: {(1 - file.CompressionRatio):P2}");
                if (file.ObfuscationScore > 0)
                {
                    report.AppendLine($"     混淆分数: {file.ObfuscationScore}");
                }
                report.AppendLine();
            }
        }

        // 失败文件统计
        if (failedFiles.Any())
        {
            report.AppendLine("❌ 失败文件详情:");
            foreach (var file in failedFiles)
            {
                report.AppendLine($"  📄 {Path.GetFileName(file.FilePath)}");
                report.AppendLine($"     错误: {file.ErrorMessage}");
                report.AppendLine();
            }
        }

        await FileHelper.WriteAllTextSafeAsync("OutputResults/batch_report.txt", report.ToString());
    }
}
```

### 库层口令与单文件处理

`passphrase` 在三个入口都可用，等价于命令行的 `-k`；URL 入口还会把页面地址作为 `sourceUrl` 传给密钥库。

```csharp
using JSDecryptor.Core;

using var core = new EnhancedApplicationCore();

// 1) 处理一段内容（带缓存）
var one = await core.ProcessContentAsync(cipherText, "登录接口脚本", passphrase: "secret");

// 2) 只处理一个文件，不会把所在目录整体扫一遍
var file = await core.ProcessFileOptimizedAsync(
    @"D:\samples\app.js",
    @"D:\samples\out",
    passphrase: "secret");

// 3) URL 抓取时透传口令；缓存键包含口令，换口令不会命中旧结果
var page = await core.ProcessUrlOptimizedAsync("https://example.com", @"D:\samples\out", "secret");
```

> `ProcessUrlOptimizedAsync` 的 `Success` 表示“至少有一个脚本被成功处理”：页面抓到了但所有脚本都解不开时返回 `false`，`ErrorMessage` 为 `所有脚本处理失败（共 N 个）`；页面里没有脚本时仍算成功。
>
> `ApplicationCore` 的 `ProcessScriptAsync` / `ProcessUrlAsync` / `ProcessDirectoryAsync` 同样接受可选 `passphrase`；批量读取统一走 `FileHelper.ReadScriptAsync`，GZip/Deflate 二进制负载在库层也能解。两个批量入口都会枚举 `.js`、`.json` 和 `.gz`：`.gz` 输入解压后去掉后缀（`app.js.gz` → `app.js`），同目录已有 `app.js` 时自动编号为 `app_2.js`，不会互相覆盖。
>
> `ProcessDirectoryAsync` 默认 4 路并发（`maxDegreeOfParallelism`，传 1 退回串行），返回结果顺序与枚举顺序一致；单个文件读取异常只记一条失败，不会中断整批。空目录或全部失败时 `Success=false`。传入 `retainContents:false` 且指定输出目录时，每个文件处理完立即落盘并释放内容，适合上万文件的目录。两个批量入口都接受 `CancellationToken`，取消时抛出 `OperationCanceledException`。
>
> 两个批量入口都会保留输入目录下的相对结构（`src/a/x.js` → `out/a/x.js`），不会把不同子目录的同名文件平铺后互相覆盖；内容相同的文件也不会共用同一个可变的缓存对象。`EnhancedApplicationCore.ProcessDirectoryOptimizedAsync` 同样支持 `retainContents:false`。
>
> 取消是逐阶段的：`ProcessScriptAsync`、`ProcessUrlAsync`、两个批量入口，`EnhancedApplicationCore` 的 `ProcessContentAsync` / `ProcessFileOptimizedAsync` / `ProcessUrlOptimizedAsync` / `ProcessDirectoryOptimizedAsync`，以及 `SecureApplicationCore` 的 `ProcessUrlSecurelyAsync` / `ProcessFileSecurelyAsync` / `ProcessContentSecurelyAsync` 都接受 `CancellationToken`；`JsDeobfuscator.Deobfuscate` 与 `AdvancedDeobfuscator.Deobfuscate` 也接受令牌。取消统一抛 `OperationCanceledException`，不会被 `catch (Exception)` 吞成 `Success=false`。
>
> `ApplicationCore`、`EnhancedApplicationCore`、`SecureApplicationCore` 都实现了 `IDisposable`，会释放底层 `HttpClient` 连接池与缓存计时器，库调用方建议用 `using`。
>
> 输出目录规则已收敛到 `ProcessingDirectoryGuard`：`SecureApplicationCore` 的 URL、文件、内存内容入口在显式传入目录时统一走 `InputValidator.ValidateDirectoryPath`，未传入时在非系统盘创建带时间戳的安全工作空间；输出路径指向一个已存在的文件时会在处理前直接拒绝，不会先跑完解密再写失败。

### 示例3：自定义插件开发

```csharp
using JSDecryptor.Core;

// 自定义插件示例
public class CustomStringDecoderPlugin : IJsDecryptorPlugin
{
    public string Name => "自定义字符串解码器";
    public string Version => "1.0.0";
    public string Description => "处理特定格式的字符串编码";

    public bool CanHandle(string content)
    {
        // 检测自定义编码模式
        return content.Contains("myCustomEncoding:") || 
               content.Contains("decodeSpecialString");
    }

    public PluginResult Process(string content, PluginContext context)
    {
        var result = new PluginResult();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            // 自定义解码逻辑
            var decodedContent = DecodeCustomStrings(content);
            
            result.ProcessedContent = decodedContent;
            result.Success = true;
            result.Metadata["DecodedStrings"] = CountDecodedStrings(content, decodedContent);
            result.Metadata["CustomProcessing"] = "应用了自定义解码算法";
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = $"自定义解码失败: {ex.Message}";
        }

        stopwatch.Stop();
        result.ProcessingTime = stopwatch.Elapsed;

        return result;
    }

    private string DecodeCustomStrings(string content)
    {
        // 实现自定义解码逻辑
        var result = content;
        
        // 示例：解码 base64 编码的字符串
        var base64Pattern = @"myCustomEncoding:([A-Za-z0-9+/=]+)";
        result = Regex.Replace(result, base64Pattern, match =>
        {
            try
            {
                var base64Data = match.Groups[1].Value;
                var decodedBytes = Convert.FromBase64String(base64Data);
                return Encoding.UTF8.GetString(decodedBytes);
            }
            catch
            {
                return match.Value; // 解码失败返回原值
            }
        });

        return result;
    }

    private int CountDecodedStrings(string original, string processed)
    {
        var originalMatches = Regex.Matches(original, @"myCustomEncoding:");
        var processedMatches = Regex.Matches(processed, @"myCustomEncoding:");
        return originalMatches.Count - processedMatches.Count;
    }
}

// 使用自定义插件
class CustomPluginDemo
{
    static void Main()
    {
        var core = new EnhancedApplicationCore();
        
        // 注册自定义插件
        core.RegisterPlugin(new CustomStringDecoderPlugin());
        
        // 处理包含自定义编码的内容
        var customContent = @"
            var secret = myCustomEncoding:VGhpcyBpcyBhIHNlY3JldCBtZXNzYWdl;
            function decodeSpecialString(str) { return atob(str); }
        ";
        
        var context = new PluginContext();
        var result = core.ProcessContent(customContent, context);
        
        Console.WriteLine($"应用插件: {string.Join(", ", result.SuccessfulPlugins)}");
    }
}
```

### 示例4：高级分析和报告生成

```csharp
using JSDecryptor.Core;
using JSDecryptor.Analysis;

class AdvancedAnalysisDemo
{
    static async Task Main()
    {
        var core = new EnhancedApplicationCore();
        
        // 处理复杂的JavaScript文件
        var analysisResult = await core.AnalyzeFileAsync("complex-obfuscated.js");
        
        if (analysisResult.Success)
        {
            Console.WriteLine("🔍 高级分析报告");
            Console.WriteLine("==================");
            Console.WriteLine($"文件: {analysisResult.FilePath}");
            Console.WriteLine($"大小: {FileHelper.GetHumanReadableSize(analysisResult.FileSize)}");
            Console.WriteLine($"类型: {analysisResult.ContentType}");
            
            if (analysisResult.ContentType == "JavaScript")
            {
                Console.WriteLine($"混淆分数: {analysisResult.ObfuscationScore}/100");
                Console.WriteLine($"是否混淆: {(analysisResult.IsObfuscated ? "是" : "否")}");
                Console.WriteLine($"行数: {analysisResult.LineCount}");
                Console.WriteLine($"函数数: {analysisResult.FunctionCount}");
                Console.WriteLine($"变量数: {analysisResult.VariableCount}");
            }
            
            // 生成详细分析报告
            await GenerateDetailedReport(analysisResult);
        }
    }

    static async Task GenerateDetailedReport(FileAnalysisResult result)
    {
        var report = new StringBuilder();
        
        report.AppendLine("=== 详细代码分析报告 ===");
        report.AppendLine($"分析时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine($"文件路径: {result.FilePath}");
        report.AppendLine($"文件大小: {FileHelper.GetHumanReadableSize(result.FileSize)}");
        report.AppendLine();
        
        // 代码质量评估
        var qualityPlugin = new CodeQualityEvaluatorPlugin();
        var qualityResult = qualityPlugin.Process(result.Content, new PluginContext());
        
        if (qualityResult.Success)
        {
            report.AppendLine("📊 代码质量评估");
            report.AppendLine($"   总体质量: {qualityResult.Metadata["QualityScore"]}/100");
            report.AppendLine($"   质量等级: {qualityResult.Metadata["QualityLevel"]}");
            report.AppendLine($"   可读性: {qualityResult.Metadata["ReadabilityScore"]}/100");
            report.AppendLine($"   可维护性: {qualityResult.Metadata["MaintainabilityScore"]}/100");
            report.AppendLine($"   最佳实践: {qualityResult.Metadata["BestPracticesScore"]}/100");
            report.AppendLine();
        }
        
        // 性能分析
        var performancePlugin = new PerformanceAnalyzerPlugin();
        var performanceResult = performancePlugin.Process(result.Content, new PluginContext());
        
        if (performanceResult.Success)
        {
            report.AppendLine("⚡ 性能分析");
            report.AppendLine($"   性能分数: {performanceResult.Metadata["PerformanceScore"]}/100");
            report.AppendLine($"   性能等级: {performanceResult.Metadata["PerformanceLevel"]}");
            report.AppendLine($"   优化建议: {performanceResult.Metadata["OptimizationSuggestions"]} 条");
            report.AppendLine();
        }
        
        // 兼容性检查
        var compatibilityPlugin = new CompatibilityCheckerPlugin();
        var compatibilityResult = compatibilityPlugin.Process(result.Content, new PluginContext());
        
        if (compatibilityResult.Success)
        {
            report.AppendLine("🌐 兼容性分析");
            report.AppendLine($"   兼容性分数: {compatibilityResult.Metadata["CompatibilityScore"]}/100");
            report.AppendLine($"   浏览器支持: {compatibilityResult.Metadata["BrowserSupport"]}");
            report.AppendLine($"   ES版本: {compatibilityResult.Metadata["ESVersion"]}");
            report.AppendLine($"   兼容性问题: {compatibilityResult.Metadata["CompatibilityIssues"]} 个");
            report.AppendLine();
        }
        
        // 安全分析
        var securityPlugin = new MalwareDetectorPlugin();
        var securityResult = securityPlugin.Process(result.Content, new PluginContext());
        
        if (securityResult.Success && securityResult.Metadata.ContainsKey("RiskLevel"))
        {
            report.AppendLine("🛡️ 安全分析");
            report.AppendLine($"   风险等级: {securityResult.Metadata["RiskLevel"]}");
            report.AppendLine($"   恶意代码检测: {securityResult.Metadata["MalwareDetections"]} 个");
            report.AppendLine();
        }
        
        await FileHelper.WriteAllTextSafeAsync("analysis_report.txt", report.ToString());
        Console.WriteLine("📄 详细报告已生成: analysis_report.txt");
    }
}
```

## 配置说明

### 请求配置

```csharp
var config = new RequestConfig
{
    Timeout = 30000,                    // 请求超时时间(毫秒)
    RetryCount = 3,                     // 重试次数
    RetryDelay = 1000,                  // 重试延迟(毫秒)
    EnableRandomDelay = true,           // 启用随机延迟
    MinDelay = 500,                     // 最小延迟(毫秒)
    MaxDelay = 3000,                    // 最大延迟(毫秒)
    
    // 自定义User-Agent
    UserAgents = new List<string>
    {
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36",
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36"
    },

    MaxExternalScripts = 50,             // 单页最多下载的外部脚本数
    MaxResponseBytes = 10 * 1024 * 1024, // 单个响应体上限，超出直接失败
    AllowedDomains = new List<string>(), // 空 = 不限制；填了就只下载这些域的脚本
    RespectRobotsTxt = true              // 默认遵守 robots.txt；CLI 用 --ignore-robots 关闭
};

var collector = new ResourceCollector(config);
```

`robots.txt` 默认开启：按 origin 缓存解析结果（最长 512KB、3 秒超时），支持 `User-agent` 分组、`Allow`/`Disallow` 的 `*` 通配与 `$` 结尾锚点，最长规则优先、同长度 `Allow` 优先；404/5xx/超时/网络错误一律按允许降级，不会因为拿不到 robots 就完全停止工作。命中的 URL 在入口和外部脚本/递归链接处统一拦截。只应在确认获得授权时使用 `--ignore-robots` 或把 `RespectRobotsTxt` 设为 `false`。

### 日志配置

```csharp
var logger = new Logger(
    logDirectory: "Logs",              // 日志目录
    minLogLevel: LogLevel.Info,        // 最小日志级别
    enableConsoleOutput: true,         // 启用控制台输出
    enableFileOutput: true             // 启用文件输出
);

logger.Info("开始处理资源");
logger.Warning("发现潜在问题");
logger.Error("处理失败", exception);
```

### 性能优化配置

```csharp
var optimizer = new PerformanceOptimizer();

// 配置并行处理（静态方法）
// 返回结果顺序与输入一致：内部按下标写回，不受任务完成先后影响
var results = await PerformanceOptimizer.ProcessInParallel(
    items: fileList,
    processor: async file => await ProcessFile(file),
    maxDegreeOfParallelism: Environment.ProcessorCount, // 0 表示使用所有 CPU 核心
    cancellationToken: cancellationToken
);

// 使用缓存
var cachedResult = await optimizer.ProcessWithCacheAsync(
    cacheKey: $"file_{fileHash}",
    processor: async () => await ProcessFile(content),
    cacheDuration: TimeSpan.FromHours(1)
);
```

> `ProcessWithCacheAsync` 额外接受 `shouldCache` 谓词：返回 false 的结果不写缓存。URL 抓取和解密链路都用 `r => r.Success`，避免一次网络抖动或缺少口令把失败结果缓存 1–24 小时，导致后续重试一直命中失败。

## 扩展开发

### 添加新的解密算法

1. 在 `EncryptionDetector` 中添加检测逻辑
2. 在 `DecryptionService` 中实现解密方法
3. 在 `AutoDecrypt` 方法中添加处理分支

### 创建自定义插件

1. 实现 `IJsDecryptorPlugin` 接口
2. 在 `CanHandle` 方法中定义处理条件
3. 在 `Process` 方法中实现处理逻辑
4. 注册插件到插件系统

### 自定义输出格式

```csharp
// 创建自定义报告生成器
public class CustomReportGenerator
{
    public async Task GenerateReport(ProcessResult result, string outputPath)
    {
        var report = new StringBuilder();
        
        // 自定义报告格式
        report.AppendLine("# JavaScript分析报告");
        report.AppendLine($"## 源URL: {result.SourceUrl}");
        report.AppendLine($"## 处理时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        
        // 添加自定义分析内容...
        
        await FileHelper.WriteAllTextSafeAsync(outputPath, report.ToString());
    }
}
```

## 故障排除

### 常见问题

1. **网络请求失败**
   - 检查网络连接
   - 调整超时时间
   - 验证URL可访问性

2. **解密失败**
   - 确认加密算法
   - 检查密钥正确性
   - 验证输入数据完整性

3. **内存不足**
   - 减少批量处理数量
   - 使用流式处理大文件
   - 增加系统内存

4. **插件加载失败**
   - 检查插件目录结构
   - 验证插件接口实现
   - 查看详细错误日志

5. **反混淆效果不佳**
   - 调整反混淆配置参数
   - 尝试高级反混淆模式
   - 手动分析混淆模式并扩展检测逻辑

### 调试技巧

```csharp
// 启用详细日志
var logger = new Logger(minLogLevel: LogLevel.Debug);

// 使用性能监控
var optimizer = new PerformanceOptimizer();
var stats = optimizer.GetPerformanceStats();
Console.WriteLine(stats.ToString());

// 分步调试处理流程
var stepByStepResult = await ProcessStepByStep(content);
```

## 总结

这个JavaScript解密器项目提供了完整的代码处理和分析解决方案，具有以下特点：

- **功能全面**: 支持加密解密、压缩解压、反混淆、代码分析等
- **模块化设计**: 各功能模块独立，便于维护和扩展
- **插件系统**: 支持动态加载和自定义插件
- **性能优化**: 包含缓存、并行处理等优化措施
- **易用性**: 提供命令行和编程接口两种使用方式
- **可扩展**: 支持自定义算法和插件开发

通过合理使用这些功能，可以高效地处理各种复杂的JavaScript代码分析任务。

## 安全注意事项

1. **密钥管理**：避免在代码中硬编码加密密钥
2. **输入验证**：对所有用户输入进行严格验证
3. **错误信息**：避免在错误信息中泄露敏感信息
4. **权限控制**：限制文件系统的访问权限
5. **SSRF 防护**：页面里的外部脚本、样式表与递归链接在抓取前都会过 `InputValidator.ValidateUrlAsync`：先做字面量校验，`127.0.0.0/8`、`0.0.0.0/8`、`10/8`、`172.16/12`、`192.168/16`、`169.254/16`、`100.64/10` 以及 IPv6 环回/链路本地/`fc00::/7`/IPv4 映射地址都不会被请求；域名还会解析一次，解析到上述网段同样拒绝（解析失败时放行并记录警告，因为请求本身也发不出去）；真正建立 TCP 连接时 `SocketsHttpHandler.ConnectCallback` 会重新解析并只连接公网 IP，同时关闭系统代理，避免 DNS rebinding 在校验后把地址换回内网；HTTP 重定向改为手动逐跳跟随，每一跳都重新校验，302 到内网同样会被拒绝
6. **响应体上限**：下载采用流式读取，超过 `MaxResponseBytes` 立即中止，不会先把整个响应缓存进内存

## 技术支持

如遇到问题，请：

1. 查看日志文件获取详细错误信息
2. 检查输入数据的格式和完整性
3. 验证环境配置和依赖项版本
4. 参考示例代码确保正确使用API

这个项目提供了完整的JavaScript解密和分析解决方案，具有高度的可扩展性和灵活性，可以满足各种复杂的JavaScript内容处理需求。