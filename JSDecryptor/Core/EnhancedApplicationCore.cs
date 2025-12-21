using JSDecryptor.Analysis;
using JSDecryptor.Decompression;
using JSDecryptor.Deobfuscation;
using JSDecryptor.Network;
using JSDecryptor.Security;
using JSDecryptor.Utils;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace JSDecryptor.Core
{
    /// <summary>
    /// 增强的应用程序核心
    /// 集成性能优化和插件系统
    /// </summary>
    public partial class EnhancedApplicationCore : IDisposable
    {
        private readonly ApplicationCore _core;
        private readonly PerformanceOptimizer _optimizer;
        private readonly PluginSystem _pluginSystem;
        private readonly AdvancedResourceCollector _advancedCollector;
        private bool _disposed = false;

        public EnhancedApplicationCore()
        {
            _core = new ApplicationCore();
            _optimizer = new PerformanceOptimizer();
            _pluginSystem = new PluginSystem();
            _advancedCollector = new AdvancedResourceCollector();
            
            // 加载内置插件
            LoadBuiltinPlugins();
        }

        /// <summary>
        /// 加载内置插件
        /// </summary>
        private void LoadBuiltinPlugins()
        {
            // 注册机器学习反混淆器
            _pluginSystem.RegisterPlugin(new MachineLearningDeobfuscator());

            // 代码美化插件
            _pluginSystem.RegisterPlugin(new CodeBeautifierPlugin());

            // 正则表达式解密插件
            _pluginSystem.RegisterPlugin(new RegexDecryptorPlugin());

            // 恶意代码检测插件
            _pluginSystem.RegisterPlugin(new MalwareDetectorPlugin());

            // 依赖分析插件
            _pluginSystem.RegisterPlugin(new DependencyAnalyzerPlugin());

            // 新增的五个插件
            _pluginSystem.RegisterPlugin(new CompressionRestorePlugin());
            _pluginSystem.RegisterPlugin(new ObfuscationDetectorPlugin());
            _pluginSystem.RegisterPlugin(new PerformanceAnalyzerPlugin());
            _pluginSystem.RegisterPlugin(new CompatibilityCheckerPlugin());
            _pluginSystem.RegisterPlugin(new CodeQualityEvaluatorPlugin());
            // 可以添加更多内置插件...
        }
        /// <summary>
        /// 注册自定义插件
        /// </summary>
        /// <param name="plugin"></param>
        public void RegisterPlugin(IJsDecryptorPlugin plugin) {
            _pluginSystem.RegisterPlugin(plugin);
        }
        /// <summary>
        /// 加载外部插件
        /// </summary>
        public void LoadExternalPlugins(string pluginsDirectory = "Plugins")
        {
            _pluginSystem.LoadPlugins(pluginsDirectory);
        }


        /// <summary>
        /// 处理内容（插件系统）
        /// </summary>
        public PluginProcessResult ProcessContent(string content, PluginContext context)
        {
            return _pluginSystem.ProcessContent(content, context);
        }

        /// <summary>
        /// 高性能URL处理
        /// </summary>
        public async Task<EnhancedProcessResult> ProcessUrlOptimizedAsync(string url, string? outputDirectory = null)
        {
            var result = new EnhancedProcessResult { SourceUrl = url };
            var stopwatch = Stopwatch.StartNew();

            try
            {
                // 使用性能优化的资源收集
                var collectionResult = await _optimizer.ProcessWithCacheAsync(
                    $"collection_{url}",
                    () => _advancedCollector.DeepCollectAsync(url, 2),
                    TimeSpan.FromHours(1)
                );

                if (!collectionResult.Success)
                {
                    result.Success = false;
                    result.ErrorMessage = collectionResult.ErrorMessage;
                    return result;
                }

                result.CollectionResult = collectionResult;

                // 并行处理所有页面
                var processedPages = await PerformanceOptimizer.ProcessInParallel(
                    collectionResult.Pages,
                    async page => await ProcessPageOptimizedAsync(page),
                    maxDegreeOfParallelism: 4
                );

                result.ProcessedPages = [.. processedPages.Where(p => p != null)];
                result.Success = true;

                // 保存结果（如果指定了输出目录）
                if (!string.IsNullOrEmpty(outputDirectory))
                {
                    await SaveUrlProcessResultsAsync(outputDirectory, result);
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;
            result.PerformanceStats = _optimizer.GetPerformanceStats();

            return result;
        }



        /// <summary>
        /// 分析单个文件
        /// </summary>
        public static async Task<FileAnalysisResult> AnalyzeFileAsync(string filePath)
        {
            var result = new FileAnalysisResult { FilePath = filePath };

            try
            {
                if (!File.Exists(filePath))
                {
                    result.Success = false;
                    result.ErrorMessage = "文件不存在";
                    return result;
                }

                var content = await FileHelper.ReadAllTextSafeAsync(filePath);
                result.FileSize = new FileInfo(filePath).Length;
                result.Content = content;

                // 分析内容类型
                if (filePath.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                {
                    result.ContentType = "JavaScript";

                    // 使用反混淆器分析混淆程度
                    result.ObfuscationScore = JsDeobfuscator.CalculateObfuscationScore(content);
                    result.IsObfuscated = JsDeobfuscator.IsObfuscated(content);

                    // 高级分析
                    var advancedDeobfuscator = new AdvancedDeobfuscator();
                    var advancedAnalysis = advancedDeobfuscator.AnalyzeCode(content);
                    result.LineCount = advancedAnalysis.TotalLines;
                    result.FunctionCount = advancedAnalysis.FunctionCount;
                    result.VariableCount = advancedAnalysis.VariableCount;
                }
                else if (filePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    result.ContentType = "JSON";
                    result.IsValidJson = JsonHelper.IsValidJson(content);
                }
                else
                {
                    result.ContentType = "Unknown";
                }

                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"分析文件失败: {ex.Message}";
            }

            return result;
        }


        /// <summary>
        /// 优化处理单个页面
        /// </summary>
        private async Task<ProcessedPage> ProcessPageOptimizedAsync(PageCollectionResult page)
        {
            var processedPage = new ProcessedPage { Url = page.Url };

            // 并行处理所有脚本
            var scriptTasks = page.Scripts.Select(async script =>
            {
                if (!string.IsNullOrEmpty(script.Content))
                {
                    return await ProcessScriptOptimizedAsync(script.Content, $"脚本: {script.Url}");
                }
                return null;
            });

            var processedScripts = await Task.WhenAll(scriptTasks);
            processedPage.ProcessedScripts = [.. processedScripts.Where(s => s != null)];

            return processedPage;
        }

        /// <summary>
        /// 优化处理脚本
        /// </summary>
        private async Task<ProcessedResource> ProcessScriptOptimizedAsync(string content, string description)
        {
            var cacheKey = $"script_{CalculateContentHash(content)}";

            return await _optimizer.ProcessWithCacheAsync(
                cacheKey,
                async () =>
                {
                    var processed = await _core.ProcessScriptAsync(content, description);

                    // 应用插件处理
                    if (processed.Success)
                    {
                        var pluginContext = new PluginContext
                        {
                            SourceUrl = description,
                            Logger = new PluginLoggerAdapter()
                        };

                        var pluginResult = _pluginSystem.ProcessContent(processed.FinalContent, pluginContext);
                        
                        if (pluginResult.SuccessfulPlugins.Count != 0)
                        {
                            processed.FinalContent = pluginResult.FinalContent;
                            processed.PluginResults = pluginResult;
                        }
                    }

                    return processed;
                },
                TimeSpan.FromHours(24) // 缓存24小时
            );
        }

        /// <summary>
        /// 计算内容哈希
        /// </summary>
        private static string CalculateContentHash(string content)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            var hash = SHA256.HashData(bytes);
            return Convert.ToBase64String(hash);
        }

        /// <summary>
        /// 批量处理目录（优化版）
        /// </summary>
        public async Task<EnhancedBatchResult> ProcessDirectoryOptimizedAsync(string directoryPath, string? outputDirectory = null)
        {
            var result = new EnhancedBatchResult { SourceDirectory = directoryPath };

            if (!Directory.Exists(directoryPath))
            {
                result.Success = false;
                result.ErrorMessage = "目录不存在";
                return result;
            }

            // 查找所有文件
            var allFiles =  Directory.GetFiles(directoryPath, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".js", StringComparison.OrdinalIgnoreCase) || 
                           f.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            // 使用优化批量处理
            var batchResult = await PerformanceOptimizer.ProcessBatchOptimized(
                allFiles,
                async filePath =>
                {
                    try
                    {
                        var content = await FileHelper.ReadAllTextSafeAsync(filePath);
                        return await ProcessScriptOptimizedAsync(content, $"文件: {filePath}");
                    }
                    catch (Exception ex)
                    {
                        // 记录错误但继续处理其他文件
                        return new ProcessedResource
                        {
                            Success = false,
                            ErrorMessage = ex.Message,
                            FilePath = filePath
                        };
                    }
                },
                batchSize: 50
            );

            result.ProcessedFiles = batchResult.Results;
            result.Success = true;
            result.PerformanceStats = _optimizer.GetPerformanceStats();

            // 保存结果
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                await SaveEnhancedResultsAsync(outputDirectory, result);
            }

            return result;
        }

        /// <summary>
        /// 获取性能报告
        /// </summary>
        public PerformanceStats GetPerformanceReport()
        {
            return _optimizer.GetPerformanceStats();
        }
        /// <summary>
        /// 保存URL处理结果
        /// </summary>
        private async Task SaveUrlProcessResultsAsync(string outputDirectory, EnhancedProcessResult result)
        {
            FileHelper.EnsureDirectoryExists(outputDirectory);

            // 保存性能报告
            var performanceReport = Path.Combine(outputDirectory, "performance_report.txt");
            var performanceContent = $"URL处理性能报告\n" +
                                   $"==================\n" +
                                   $"URL: {result.SourceUrl}\n" +
                                   $"处理时间: {result.ProcessingTime.TotalSeconds:F2}秒\n" +
                                   $"成功: {result.Success}\n" +
                                   $"处理页面数: {result.ProcessedPages.Count}\n" +
                                   $"总脚本数: {result.ProcessedPages.Sum(p => p.ProcessedScripts.Count)}\n\n" +
                                   $"性能统计:\n" +
                                   $"{result.PerformanceStats}";
            await FileHelper.WriteAllTextSafeAsync(performanceReport, performanceContent);

            // 保存每个页面的处理结果
            for (int i = 0; i < result.ProcessedPages.Count; i++)
            {
                var page = result.ProcessedPages[i];
                var pageDir = Path.Combine(outputDirectory, $"page_{i + 1}");
                FileHelper.EnsureDirectoryExists(pageDir);

                // 保存页面信息
                var pageInfo = Path.Combine(pageDir, "page_info.txt");
                var pageInfoContent = $"页面信息\n" +
                                    $"========\n" +
                                    $"URL: {page.Url}\n" +
                                    $"脚本数量: {page.ProcessedScripts.Count}\n";
                await FileHelper.WriteAllTextSafeAsync(pageInfo, pageInfoContent);

                // 保存每个脚本的处理结果
                for (int j = 0; j < page.ProcessedScripts.Count; j++)
                {
                    var script = page.ProcessedScripts[j];
                    var scriptDir = Path.Combine(pageDir, $"script_{j + 1}");
                    FileHelper.EnsureDirectoryExists(scriptDir);

                    // 保存原始内容
                    if (!string.IsNullOrEmpty(script.OriginalContent))
                    {
                        var originalFile = Path.Combine(scriptDir, "original.js");
                        await FileHelper.WriteAllTextSafeAsync(originalFile, script.OriginalContent);
                    }

                    // 保存处理后的内容
                    if (!string.IsNullOrEmpty(script.FinalContent))
                    {
                        var finalFile = Path.Combine(scriptDir, "processed.js");
                        await FileHelper.WriteAllTextSafeAsync(finalFile, script.FinalContent);
                    }

                    // 保存脚本信息
                    var scriptInfo = Path.Combine(scriptDir, "script_info.txt");
                    var scriptInfoContent = $"脚本处理信息\n" +
                                          $"============\n" +
                                          $"描述: {script.Description}\n" +
                                          $"成功: {script.Success}\n" +
                                          $"原始大小: {script.OriginalSize} 字符\n" +
                                          $"最终大小: {script.FinalSize} 字符\n" +
                                          $"压缩率: {(1 - script.CompressionRatio):P2}\n" +
                                          $"混淆分数: {script.ObfuscationScore}\n" +
                                          $"是否混淆: {script.IsObfuscated}\n";

                    if (!string.IsNullOrEmpty(script.ErrorMessage))
                    {
                        scriptInfoContent += $"错误信息: {script.ErrorMessage}\n";
                    }

                    if (script.PluginResults != null && script.PluginResults.SuccessfulPlugins.Count != 0)
                    {
                        scriptInfoContent += $"应用插件: {string.Join(", ", script.PluginResults.SuccessfulPlugins)}\n";
                    }

                    await FileHelper.WriteAllTextSafeAsync(scriptInfo, scriptInfoContent);
                }
            }

            // 保存插件信息
            var pluginInfo = _pluginSystem.GetPluginInfo();
            var pluginReport = Path.Combine(outputDirectory, "plugin_report.txt");
            var pluginReportContent = $"插件使用报告\n" +
                                    $"============\n" +
                                    $"总插件数: {pluginInfo.Count}\n\n" +
                                    $"插件详情:\n" +
                                    $"{string.Join(Environment.NewLine, pluginInfo.Select(p => $"- {p.Name} v{p.Version}: {p.Description}"))}";
            await FileHelper.WriteAllTextSafeAsync(pluginReport, pluginReportContent);

            // 保存汇总报告
            var summaryReport = Path.Combine(outputDirectory, "summary_report.txt");
            var summaryContent = GenerateSummaryReport(result);
            await FileHelper.WriteAllTextSafeAsync(summaryReport, summaryContent);
        }

        /// <summary>
        /// 生成汇总报告
        /// </summary>
        private string GenerateSummaryReport(EnhancedProcessResult result)
        {
            var summary = new StringBuilder();

            summary.AppendLine("URL处理汇总报告");
            summary.AppendLine("================");
            summary.AppendLine($"处理时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            summary.AppendLine($"目标URL: {result.SourceUrl}");
            summary.AppendLine($"总体状态: {(result.Success ? "成功" : "失败")}");

            if (!result.Success)
            {
                summary.AppendLine($"错误信息: {result.ErrorMessage}");
                return summary.ToString();
            }

            summary.AppendLine($"处理时间: {result.ProcessingTime.TotalSeconds:F2}秒");
            summary.AppendLine($"处理页面数: {result.ProcessedPages.Count}");

            var totalScripts = result.ProcessedPages.Sum(p => p.ProcessedScripts.Count);
            var successfulScripts = result.ProcessedPages.Sum(p => p.ProcessedScripts.Count(s => s.Success));
            var failedScripts = totalScripts - successfulScripts;

            summary.AppendLine($"总脚本数: {totalScripts}");
            summary.AppendLine($"成功脚本: {successfulScripts}");
            summary.AppendLine($"失败脚本: {failedScripts}");
            summary.AppendLine($"成功率: {(double)successfulScripts / totalScripts:P2}");

            if (result.CollectionResult != null)
            {
                summary.AppendLine($"收集的页面数: {result.CollectionResult.Pages.Count}");
                summary.AppendLine($"收集的脚本数: {result.CollectionResult.Pages.Sum(p => p.Scripts.Count)}");
            }

            // 性能统计
            if (result.PerformanceStats != null)
            {
                summary.AppendLine();
                summary.AppendLine("性能统计:");
                summary.AppendLine($"  缓存命中: {result.PerformanceStats.CacheHits} 次");
                summary.AppendLine($"  缓存未命中: {result.PerformanceStats.CacheMisses} 次");
                summary.AppendLine($"  缓存命中率: {result.PerformanceStats.CacheHitRate:P2}");
                summary.AppendLine($"  平均处理时间: {result.PerformanceStats.AverageProcessingTime.TotalMilliseconds:F2}ms");
            }

            // 插件使用情况
            var pluginInfo = _pluginSystem.GetPluginInfo();
            var usedPlugins = result.ProcessedPages
                .SelectMany(p => p.ProcessedScripts)
                .Where(s => s.PluginResults != null)
                .SelectMany(s => s.PluginResults.SuccessfulPlugins)
                .Distinct()
                .ToList();

            summary.AppendLine();
            summary.AppendLine("使用的插件:");
            if (usedPlugins.Count != 0)
            {
                foreach (var plugin in usedPlugins)
                {
                    summary.AppendLine($"  - {plugin}");
                }
            }
            else
            {
                summary.AppendLine("  (无)");
            }

            return summary.ToString();
        }

        /// <summary>
        /// 保存增强结果
        /// </summary>
        private async Task SaveEnhancedResultsAsync(string outputDirectory, EnhancedBatchResult result)
        {
            FileHelper.EnsureDirectoryExists(outputDirectory);

            // 保存性能报告
            var performanceReport = Path.Combine(outputDirectory, "performance_report.txt");
            await FileHelper.WriteAllTextSafeAsync(performanceReport, result.PerformanceStats.ToString());

            // 保存插件信息
            var pluginInfo = _pluginSystem.GetPluginInfo();
            var pluginReport = Path.Combine(outputDirectory, "plugin_report.txt");
            var pluginReportContent = string.Join(Environment.NewLine, 
                pluginInfo.Select(p => $"{p.Name} v{p.Version}: {p.Description}"));
            await FileHelper.WriteAllTextSafeAsync(pluginReport, pluginReportContent);
        }

        ~EnhancedApplicationCore()
        {
            Dispose(false);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);  // 阻止终结器调用
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;

            if (disposing)
            {
                _optimizer?.Dispose();
                _disposed = true;
                // 释放托管资源
            }

            // 释放非托管资源
            _disposed = true;
        }
    }

    /// <summary>
    /// 增强的处理结果
    /// </summary>
    public class EnhancedProcessResult
    {
        public string SourceUrl { get; set; } = string.Empty;
        public AdvancedCollectionResult CollectionResult { get; set; } = new();
        public List<ProcessedPage> ProcessedPages { get; set; } = [];
        public PerformanceStats PerformanceStats { get; set; } = new();
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public TimeSpan ProcessingTime { get; set; }
    }

    /// <summary>
    /// 增强的批量结果
    /// </summary>
    public class EnhancedBatchResult
    {
        public string SourceDirectory { get; set; } = string.Empty;
        public List<ProcessedResource> ProcessedFiles { get; set; } = [];
        public PerformanceStats PerformanceStats { get; set; } = new();
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public TimeSpan ProcessingTime { get; set; }
    }

    /// <summary>
    /// 处理的页面
    /// </summary>
    public class ProcessedPage
    {
        public string Url { get; set; } = string.Empty;
        public List<ProcessedResource> ProcessedScripts { get; set; } = [];
    }

    /// <summary>
    /// 插件日志适配器
    /// </summary>
    internal class PluginLoggerAdapter : IJsDecryptorLogger
    {
        public void Info(string message)
        {
            // 可以集成到主日志系统
            Console.WriteLine($"[PLUGIN-INFO] {message}");
        }

        public void Warning(string message)
        {
            Console.WriteLine($"[PLUGIN-WARN] {message}");
        }

        public void Error(string message, Exception? ex = null)
        {
            Console.WriteLine($"[PLUGIN-ERROR] {message}");
            if (ex != null)
            {
                Console.WriteLine($"[PLUGIN-ERROR] {ex}");
            }
        }
    }
}