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
        public async Task<EnhancedProcessResult> ProcessUrlOptimizedAsync(
            string url, string? outputDirectory = null, string? passphrase = null,
            CancellationToken cancellationToken = default)
        {
            var result = new EnhancedProcessResult { SourceUrl = url };
            var stopwatch = Stopwatch.StartNew();

            try
            {
                // 使用性能优化的资源收集；抓取失败不写缓存，否则一小时内重试都拿到同一个失败结果。
                var collectionResult = await _optimizer.ProcessWithCacheAsync(
                    $"collection_{url}",
                    () => _advancedCollector.DeepCollectAsync(url, 2, cancellationToken),
                    TimeSpan.FromHours(1),
                    shouldCache: r => r.Success
                );

                if (!collectionResult.Success)
                {
                    result.Success = false;
                    result.ErrorMessage = collectionResult.ErrorMessage;
                    // 提前返回也要停表并带上性能统计，失败结果的耗时不应是 0。
                    stopwatch.Stop();
                    result.ProcessingTime = stopwatch.Elapsed;
                    result.PerformanceStats = _optimizer.GetPerformanceStats();
                    return result;
                }

                result.CollectionResult = collectionResult;

                // 并行处理所有页面
                var processedPages = await PerformanceOptimizer.ProcessInParallel(
                    collectionResult.Pages,
                    async page => await ProcessPageOptimizedAsync(page, passphrase, cancellationToken),
                    maxDegreeOfParallelism: 4,
                    cancellationToken: cancellationToken
                );

                var pages = processedPages.Where(p => p != null).Select(p => p!).ToList();
                result.ProcessedPages = pages;

                // 收集成功不等于处理成功：所有脚本都解不开时不能回报 Success=true，
                // 否则调用方会以为拿到了可用结果。
                result.Success = EvaluatePages(pages, out _, out _, out var pageError);
                result.ErrorMessage = pageError;

                // 保存结果（如果指定了输出目录）
                if (!string.IsNullOrEmpty(outputDirectory))
                {
                    await SaveUrlProcessResultsAsync(outputDirectory, result);
                }
            }
            catch (OperationCanceledException)
            {
                // 取消不是处理失败，原样抛出，避免上层把取消当成“URL 处理完成但失败”。
                throw;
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
        private async Task<ProcessedPage> ProcessPageOptimizedAsync(
            PageCollectionResult page, string? passphrase = null, CancellationToken cancellationToken = default)
        {
            var processedPage = new ProcessedPage { Url = page.Url };

            // 并行处理所有脚本
            var scriptTasks = page.Scripts.Select(async script =>
            {
                if (!string.IsNullOrEmpty(script.Content))
                {
                    return await ProcessScriptOptimizedAsync(
                        script.Content, $"脚本: {script.Url}", passphrase, script.Url, cancellationToken);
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
        private async Task<ProcessedResource> ProcessScriptOptimizedAsync(
            string content, string description, string? passphrase = null, string sourceUrl = "",
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // 口令参与缓存键：同一段密文用不同口令解出的结果不同，不能命中同一条缓存。
            // 没给口令时结果还取决于 sourceUrl 查到的密钥，URL 也必须并入键里。
            var keySource = string.IsNullOrEmpty(passphrase) ? sourceUrl : string.Empty;
            var cacheKey = $"script_{CalculateContentHash(content)}_" +
                           $"{(string.IsNullOrEmpty(passphrase) ? "none" : CalculateContentHash(passphrase))}_" +
                           $"{(string.IsNullOrEmpty(keySource) ? "none" : CalculateContentHash(keySource))}";

            var processed = await _optimizer.ProcessWithCacheAsync(
                cacheKey,
                async () =>
                {
                    var result = await _core.ProcessScriptAsync(
                        content, description, passphrase, sourceUrl, cancellationToken);

                    // 应用插件处理
                    if (result.Success)
                    {
                        var pluginContext = new PluginContext
                        {
                            SourceUrl = description,
                            Logger = new PluginLoggerAdapter()
                        };

                        var pluginResult = _pluginSystem.ProcessContent(result.FinalContent, pluginContext);
                        
                        if (pluginResult.SuccessfulPlugins.Count != 0)
                        {
                            result.FinalContent = pluginResult.FinalContent;
                            result.PluginResults = pluginResult;
                        }
                    }

                    return result;
                },
                TimeSpan.FromHours(24), // 缓存24小时
                // 解密/反混淆失败的结果不进缓存：用户补上口令或密钥后应能立即重试。
                shouldCache: r => r.Success
            );

            // 缓存里存的是同一个对象；调用方会按文件改写 FilePath/Description，
            // 内容相同的两个文件（常见于打包产物）不能互相覆盖路径。
            return CloneProcessedResource(processed);
        }

        /// <summary>
        /// 复制处理结果，避免缓存对象被调用方原地修改。
        /// </summary>
        private static ProcessedResource CloneProcessedResource(ProcessedResource source)
        {
            return new ProcessedResource
            {
                Description = source.Description,
                Url = source.Url,
                FilePath = source.FilePath,
                OriginalContent = source.OriginalContent,
                FinalContent = source.FinalContent,
                OriginalSize = source.OriginalSize,
                FinalSize = source.FinalSize,
                CompressionRatio = source.CompressionRatio,
                ObfuscationScore = source.ObfuscationScore,
                DecryptionResult = source.DecryptionResult,
                DecompressionApplied = source.DecompressionApplied,
                BasicDeobfuscationApplied = source.BasicDeobfuscationApplied,
                AdvancedDeobfuscationApplied = source.AdvancedDeobfuscationApplied,
                AdvancedDeobfuscationResult = source.AdvancedDeobfuscationResult,
                Success = source.Success,
                ErrorMessage = source.ErrorMessage,
                PluginResults = source.PluginResults,
                IsObfuscated = source.IsObfuscated
            };
        }

        /// <summary>
        /// 判定一次 URL/页面处理是否算成功。
        /// 没有脚本可处理时按成功处理（页面本身抓取成功）；有脚本但全部失败时失败。
        /// </summary>
        internal static bool EvaluatePages(
            IEnumerable<ProcessedPage> pages, out int totalScripts, out int succeededScripts, out string errorMessage)
        {
            totalScripts = 0;
            succeededScripts = 0;

            foreach (var page in pages)
            {
                foreach (var script in page.ProcessedScripts)
                {
                    totalScripts++;
                    if (script.Success)
                    {
                        succeededScripts++;
                    }
                }
            }

            if (totalScripts > 0 && succeededScripts == 0)
            {
                errorMessage = $"所有脚本处理失败（共 {totalScripts} 个）";
                return false;
            }

            errorMessage = string.Empty;
            return true;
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
        /// 处理一段脚本内容（优化版，带缓存）。
        /// </summary>
        public async Task<ProcessedResource> ProcessContentAsync(
            string content, string description = "内容", string? passphrase = null, string? sourceUrl = null,
            CancellationToken cancellationToken = default)
        {
            return await ProcessScriptOptimizedAsync(
                content, description, passphrase, sourceUrl ?? string.Empty, cancellationToken);
        }

        /// <summary>
        /// 单文件处理（优化版）。只处理指定文件，不会把所在目录整体扫一遍。
        /// </summary>
        public async Task<ProcessedResource> ProcessFileOptimizedAsync(
            string filePath, string? outputDirectory = null, string? passphrase = null, string? sourceUrl = null,
            CancellationToken cancellationToken = default)
        {
            if (!File.Exists(filePath))
            {
                return new ProcessedResource
                {
                    FilePath = filePath,
                    Success = false,
                    ErrorMessage = "文件不存在"
                };
            }

            var content = await FileHelper.ReadScriptAsync(filePath);
            var processed = await ProcessScriptOptimizedAsync(
                content, $"文件: {filePath}", passphrase, sourceUrl ?? string.Empty, cancellationToken);
            processed.FilePath = filePath;

            if (!string.IsNullOrEmpty(outputDirectory) && processed.Success)
            {
                FileHelper.EnsureDirectoryExists(outputDirectory);
                var target = Path.Combine(outputDirectory, FileHelper.GetSafeFileName(Path.GetFileName(filePath)));
                await FileHelper.WriteAllTextSafeAsync(target, processed.FinalContent);
            }

            return processed;
        }

        /// <summary>
        /// 批量处理目录（优化版）。
        /// </summary>
        /// <param name="retainContents">
        /// 是否在返回结果里保留每个文件的原文/最终内容。处理上万个大文件时，
        /// 全部驻留会占用数 GB 内存；指定输出目录并设为 false 时会在处理完单个文件后立即落盘并释放内容。
        /// </param>
        public async Task<EnhancedBatchResult> ProcessDirectoryOptimizedAsync(string directoryPath, string? outputDirectory = null, string? passphrase = null, bool retainContents = true, CancellationToken cancellationToken = default)
        {
            // 原实现从未给 ProcessingTime 赋值，批量结果里耗时永远是 0。
            var stopwatch = Stopwatch.StartNew();
            var result = await ProcessDirectoryOptimizedCoreAsync(
                directoryPath, outputDirectory, passphrase, retainContents, cancellationToken);
            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;
            return result;
        }

        private async Task<EnhancedBatchResult> ProcessDirectoryOptimizedCoreAsync(string directoryPath, string? outputDirectory, string? passphrase, bool retainContents, CancellationToken cancellationToken)
        {
            var result = new EnhancedBatchResult { SourceDirectory = directoryPath };

            if (!Directory.Exists(directoryPath))
            {
                result.Success = false;
                result.ErrorMessage = "目录不存在";
                return result;
            }

            // 查找所有文件。必须限制数量：递归枚举一个被误选的盘符根目录
            // 会把整台机器的文件都读进内存。
            const int maxFiles = 10_000;
            var outputPrefix = string.IsNullOrWhiteSpace(outputDirectory)
                ? null
                : Path.GetFullPath(outputDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            var enumerationOptions = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                // 跳过符号链接/目录联接，避免递归死循环。
                AttributesToSkip = FileAttributes.ReparsePoint
            };

            var allFiles = Directory.EnumerateFiles(directoryPath, "*.*", enumerationOptions)
                .Where(f => f.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                            // GZip 包装的脚本由 ReadScriptAsync 解压，解出来仍是 JS。
                            f.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
                // 输出目录在输入目录内时，重复运行不能把上次的产物当输入再处理一遍。
                .Where(f => outputPrefix == null ||
                            !Path.GetFullPath(f).StartsWith(outputPrefix, StringComparison.OrdinalIgnoreCase))
                .Take(maxFiles + 1)
                .ToArray();

            if (allFiles.Length == 0)
            {
                result.Success = false;
                result.ErrorMessage = "目录中没有 .js、.json 或 .gz 文件";
                return result;
            }

            if (allFiles.Length > maxFiles)
            {
                result.Success = false;
                result.ErrorMessage = $"文件数 {allFiles.Length} 超过单次处理上限 {maxFiles}，请缩小目录范围";
                return result;
            }

            // retainContents=false 且指定了输出目录时，每处理完一个文件就落盘并释放内容，
            // 避免把整个目录的原文+结果都留在 ProcessedFiles 里。
            var saveImmediately = !retainContents && !string.IsNullOrEmpty(outputDirectory);
            var outputLock = new object();
            var usedOutputPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var outputIndex = 0;

            // 使用优化批量处理
            var batchResult = await PerformanceOptimizer.ProcessBatchOptimized(
                allFiles,
                async filePath =>
                {
                    try
                    {
                        var content = await FileHelper.ReadScriptAsync(filePath);
                        cancellationToken.ThrowIfCancellationRequested();
                        var processed = await ProcessScriptOptimizedAsync(
                            content, $"文件: {filePath}", passphrase, cancellationToken: cancellationToken);
                        // 保留源文件路径，保存结果时才能还原同名文件
                        processed.FilePath = filePath;

                        if (saveImmediately && processed.Success && !string.IsNullOrEmpty(processed.FinalContent))
                        {
                            string targetPath;
                            lock (outputLock)
                            {
                                targetPath = BatchOutputPath.Build(
                                    outputDirectory!, directoryPath, filePath, ++outputIndex, usedOutputPaths);
                            }

                            await FileHelper.WriteAllTextSafeAsync(targetPath, processed.FinalContent);
                        }

                        if (saveImmediately)
                        {
                            // 成功的结果已经落盘；失败结果也没有调用方会再读内容。
                            // 两种情况都释放大字符串，避免整目录处理时内存线性增长。
                            processed.OriginalContent = string.Empty;
                            processed.FinalContent = string.Empty;
                        }

                        return processed;
                    }
                    catch (OperationCanceledException)
                    {
                        // 取消要终止整批，不能记成“这一个文件失败”。
                        throw;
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
                batchSize: 50,
                cancellationToken: cancellationToken
            );

            result.ProcessedFiles = batchResult.Results;
            var succeeded = result.ProcessedFiles.Count(f => f.Success);
            result.Success = succeeded > 0;
            if (!result.Success)
                result.ErrorMessage = $"全部 {result.ProcessedFiles.Count} 个文件处理失败";
            result.PerformanceStats = _optimizer.GetPerformanceStats();

            // 保存结果
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                // retainContents=false 时文件已在处理过程中逐个写完，这里只补报告。
                await SaveEnhancedResultsAsync(outputDirectory, result, includeFiles: retainContents);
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
        internal string GenerateSummaryReport(EnhancedProcessResult result)
        {
            var summary = new StringBuilder();

            summary.AppendLine("URL处理汇总报告");
            summary.AppendLine("================");
            summary.AppendLine($"报告生成时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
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
            // 没有脚本时 direct 相除会得到 NaN，报告里出现 "NaN%"。
            var successRate = totalScripts > 0 ? (double)successfulScripts / totalScripts : 0;
            summary.AppendLine($"成功率: {successRate:P2}");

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
        private async Task SaveEnhancedResultsAsync(string outputDirectory, EnhancedBatchResult result, bool includeFiles = true)
        {
            FileHelper.EnsureDirectoryExists(outputDirectory);

            // 保存处理后的实际内容。原实现只写了两份报告，批量处理没有产物。
            if (includeFiles)
            {
                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var index = 0;
                foreach (var file in result.ProcessedFiles.Where(f => f.Success && !string.IsNullOrEmpty(f.FinalContent)))
                {
                    index++;
                    var targetPath = BatchOutputPath.Build(
                        outputDirectory, result.SourceDirectory, file.FilePath, index, usedNames);

                    await FileHelper.WriteAllTextSafeAsync(targetPath, file.FinalContent);
                }
            }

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
            _disposed = true;

            if (disposing)
            {
                // 这些都是长期持有 HttpClient/计时器的对象，必须一起释放。
                _optimizer?.Dispose();
                _advancedCollector?.Dispose();
                _core?.Dispose();
            }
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