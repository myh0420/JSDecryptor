JSDecryptor/
├── Core/                    # 核心功能模块
├── Crypto/                  # 加密解密模块
├── Decompression/           # 解压缩模块
├── Deobfuscation/           # 反混淆模块
├── Network/                 # 网络请求模块
├── Models/                  # 数据模型
├── Utils/                   # 工具类
└── Program.cs              # 主程序

# JavaScript解密器 - 项目说明文档

## 项目概述
# JavaScript解密器 - 完整项目说明和使用示例

## 项目概述

**JavaScript解密器**是一个基于C# .NET 8.0开发的综合性工具，专门用于获取、解密、解压缩和分析加密压缩的JavaScript内容。该项目采用模块化设计，支持插件系统，提供完整的代码分析和处理能力。

## 完整项目结构

```
JSDecryptor/
├── Core/                           # 核心协调模块
│   ├── ApplicationCore.cs          # 应用程序核心
│   ├── EnhancedApplicationCore.cs  # 增强应用程序核心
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
│   └── RegexDecryptorPlugin.cs     # 正则表达式解密插件
├── Network/                        # 网络模块
│   ├── ResourceCollector.cs        # 资源收集器
│   └── AdvancedResourceCollector.cs # 高级资源收集器
├── Analysis/                       # 分析模块
│   ├── DependencyAnalyzerPlugin.cs # 依赖分析插件
│   ├── MalwareDetectorPlugin.cs    # 恶意代码检测插件
│   ├── ObfuscationDetectorPlugin.cs # 混淆检测插件
│   ├── PerformanceAnalyzerPlugin.cs # 性能分析插件
│   ├── CompatibilityCheckerPlugin.cs # 兼容性检查插件
│   └── CodeQualityEvaluatorPlugin.cs # 代码质量评估插件
├── Utils/                          # 工具模块
│   ├── FileHelper.cs               # 文件操作工具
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

# 或使用Visual Studio 2022打开解决方案文件
```

### 2. 基础使用

#### 命令行模式

```bash
# 从URL收集并解密资源
JSDecryptor https://example.com

# 处理本地加密文件
JSDecryptor -f encrypted.js

# 直接解密内容
JSDecryptor -e "U2FsdGVkX1+v2p2gL5bZ..."

# 进入交互模式
JSDecryptor -i
```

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
- RSA加密
- GZip压缩
- Deflate压缩
- JavaScript混淆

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
var advancedResult = advancedDeobfuscator.AdvancedDeobfuscate(obfuscatedCode);

// 机器学习反混淆
var mlDeobfuscator = new MachineLearningDeobfuscator();
var mlResult = mlDeobfuscator.Process(obfuscatedCode, new PluginContext());
```

**反混淆技术**:
- 字符串解密（十六进制、Unicode、八进制）
- 控制流平坦化还原
- 死代码清除
- 函数内联
- 数组还原
- 正则表达式解密
- 基于机器学习的智能反混淆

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

```csharp
using JSDecryptor.Core;
using JSDecryptor.Utils;

class BatchProcessor
{
    static async Task Main(string[] args)
    {
        var core = new EnhancedApplicationCore();
        var optimizer = new PerformanceOptimizer();
        
        // 批量处理目录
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
    }
};

var collector = new ResourceCollector(config);
```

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

// 配置并行处理
var results = await optimizer.ProcessInParallel(
    items: fileList,
    processor: async file => await ProcessFile(file),
    maxDegreeOfParallelism: Environment.ProcessorCount, // 使用所有CPU核心
    cancellationToken: cancellationToken
);

// 使用缓存
var cachedResult = await optimizer.ProcessWithCacheAsync(
    cacheKey: $"file_{fileHash}",
    processor: async () => await ProcessFile(content),
    cacheDuration: TimeSpan.FromHours(1)
);
```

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

## 故障排除

### 常见问题及解决方案

1. **网络请求失败**
   - 检查网络连接
   - 验证URL可访问性
   - 调整超时时间和重试次数

2. **解密失败**
   - 确认加密算法和密钥正确
   - 检查内容编码格式
   - 验证输入数据的完整性

3. **内存不足**
   - 减少批量处理的文件数量
   - 增加系统可用内存
   - 使用流式处理大文件

4. **反混淆效果不佳**
   - 调整反混淆配置参数
   - 尝试高级反混淆模式
   - 手动分析混淆模式并扩展检测逻辑

## 技术支持

如遇到问题，请：

1. 查看日志文件获取详细错误信息
2. 检查输入数据的格式和完整性
3. 验证环境配置和依赖项版本
4. 参考示例代码确保正确使用API

这个项目提供了完整的JavaScript解密和分析解决方案，具有高度的可扩展性和灵活性，可以满足各种复杂的JavaScript内容处理需求。