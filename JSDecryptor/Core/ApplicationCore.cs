using JSDecryptor.Crypto;
using JSDecryptor.Decompression;
using JSDecryptor.Deobfuscation;
using JSDecryptor.Models;
using JSDecryptor.Network;
using JSDecryptor.Utils;
using System.Text;

namespace JSDecryptor.Core
{
    /// <summary>
    /// 应用程序核心
    /// 协调各个模块的工作，提供统一的处理接口
    /// </summary>
    public class ApplicationCore : IDisposable
    {
        private readonly DecryptionService _decryptionService;
        private readonly CompressionService _compressionService;
        private readonly JsDeobfuscator _deobfuscator;
        private readonly AdvancedDeobfuscator _advancedDeobfuscator;
        private readonly ResourceCollector _resourceCollector;
        private readonly Logger _logger;
        private bool _disposed;

        /// <summary>
        /// 应用程序核心构造函数
        /// </summary>
        public ApplicationCore()
        {
            _decryptionService = new DecryptionService();
            _compressionService = new CompressionService();
            _deobfuscator = new JsDeobfuscator();
            _advancedDeobfuscator = new AdvancedDeobfuscator();
            _resourceCollector = new ResourceCollector();
            _logger = new Logger();
        }

        /// <summary>
        /// 释放网络资源；避免库调用方反复 new ApplicationCore 时耗尽连接/句柄。
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _resourceCollector.Dispose();
        }

        /// <summary>
        /// 处理URL并提取资源
        /// </summary>
        /// <param name="url">目标URL</param>
        /// <param name="outputDirectory">输出目录</param>
        /// <returns>处理结果</returns>
        public async Task<ProcessResult> ProcessUrlAsync(
            string url, string? outputDirectory = null, string? passphrase = null,
            CancellationToken cancellationToken = default)
        {
            var result = new ProcessResult { SourceUrl = url };
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                _logger.Info($"开始处理URL: {url}");

                // 1. 收集资源
                _logger.Info("正在收集资源...");
                var collectionResult = await _resourceCollector.CollectFromUrlAsync(url, cancellationToken);
                
                if (!collectionResult.Success)
                {
                    result.Success = false;
                    result.ErrorMessage = $"资源收集失败: {collectionResult.ErrorMessage}";
                    // 提前返回也要停表，否则失败结果的处理耗时永远是 0。
                    stopwatch.Stop();
                    result.ProcessingTime = stopwatch.Elapsed;
                    return result;
                }

                result.CollectionResult = collectionResult;
                _logger.Info($"资源收集完成: {collectionResult.EmbeddedScripts.Count} 个内嵌脚本, {collectionResult.ExternalScripts.Count} 个外部脚本, {collectionResult.JsonResources.Count} 个JSON资源");

                // 2. 处理资源
                var processedResources = new List<ProcessedResource>();

                // 处理内嵌脚本
                foreach (var script in collectionResult.EmbeddedScripts)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var processed = await ProcessScriptAsync(script, "嵌入式脚本", passphrase, url, cancellationToken);
                    processedResources.Add(processed);
                }

                // 处理外部脚本
                foreach (var externalScript in collectionResult.ExternalScripts)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var processed = await ProcessScriptAsync(
                        externalScript.Content, $"外部脚本: {externalScript.Url}", passphrase, externalScript.Url, cancellationToken);
                    processed.Url = externalScript.Url;
                    processedResources.Add(processed);
                }

                // 处理JSON资源
                foreach (var jsonResource in collectionResult.JsonResources)
                {
                    var processed = ProcessJsonResource(jsonResource);
                    processedResources.Add(processed);
                }

                result.ProcessedResources = processedResources;
                // 全部脚本都失败时不能报成功，否则调用方拿到 Success=true 却没有任何可用结果。
                result.Success = processedResources.Count == 0 || processedResources.Any(r => r.Success);
                if (!result.Success)
                {
                    result.ErrorMessage = $"所有脚本处理失败（共 {processedResources.Count} 个）";
                }

                // 3. 保存结果
                if (!string.IsNullOrEmpty(outputDirectory))
                {
                    await SaveResultsAsync(outputDirectory, collectionResult, processedResources);
                    _logger.Info($"结果已保存到: {outputDirectory}");
                }

                stopwatch.Stop();
                result.ProcessingTime = stopwatch.Elapsed;
                _logger.Info($"URL处理完成，总耗时: {result.ProcessingTime.TotalSeconds:F2}秒");
            }
            catch (OperationCanceledException)
            {
                stopwatch.Stop();
                result.Success = false;
                result.ErrorMessage = "操作已取消";
                result.ProcessingTime = stopwatch.Elapsed;
                throw;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                result.Success = false;
                result.ErrorMessage = $"处理URL时发生错误: {ex.Message}";
                result.ProcessingTime = stopwatch.Elapsed;
                _logger.Error($"处理URL失败: {ex.Message}", ex);
            }

            return result;
        }

        /// <summary>
        /// 处理单个脚本
        /// </summary>
        public async Task<ProcessedResource> ProcessScriptAsync(
            string content,
            string description,
            string? passphrase = null,
            string sourceUrl = "",
            CancellationToken cancellationToken = default,
            bool forceDeobfuscation = false)
        {
            var processed = new ProcessedResource
            {
                Description = description,
                OriginalContent = content,
                OriginalSize = content.Length
            };
            await Task.Run(() =>
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // 1. 解密（URL 抓取时用 sourceUrl 查密钥库，passphrase 优先）
                    var decryptionResult = _decryptionService.AutoDecrypt(content, sourceUrl, passphrase);
                    processed.DecryptionResult = decryptionResult;

                    if (!decryptionResult.Success)
                    {
                        processed.Success = false;
                        processed.ErrorMessage = $"解密失败: {decryptionResult.ErrorMessage}";
                        return processed;
                    }

                    cancellationToken.ThrowIfCancellationRequested();

                    // 2. 解压缩
                    string decompressedContent;
                    try
                    {
                        decompressedContent = _compressionService.AutoDecompressFromBase64(decryptionResult.DecryptedContent);
                        if (decompressedContent != decryptionResult.DecryptedContent)
                        {
                            processed.DecompressionApplied = true;
                        }
                    }
                    catch
                    {
                        decompressedContent = decryptionResult.DecryptedContent;
                    }

                    cancellationToken.ThrowIfCancellationRequested();

                    // 3. 基础反混淆
                    var obfuscationScore = JsDeobfuscator.CalculateObfuscationScore(decompressedContent);
                    processed.ObfuscationScore = obfuscationScore;

                    string deobfuscatedContent;
                    if (forceDeobfuscation || obfuscationScore > 30)
                    {
                        deobfuscatedContent = _deobfuscator.Deobfuscate(decompressedContent, cancellationToken);
                        processed.BasicDeobfuscationApplied = true;
                    }
                    else
                    {
                        deobfuscatedContent = decompressedContent;
                    }

                    cancellationToken.ThrowIfCancellationRequested();

                    // 4. 高级反混淆（如果需要）
                    // 显式 force 时不再看评分，避免 --deobfuscate 对低评分脚本完全不生效。
                    if (forceDeobfuscation || obfuscationScore > 60)
                    {
                        var advancedResult = _advancedDeobfuscator.Deobfuscate(
                            deobfuscatedContent, cancellationToken: cancellationToken);
                        if (advancedResult.Success)
                        {
                            deobfuscatedContent = advancedResult.Code;
                            processed.AdvancedDeobfuscationApplied = true;
                            processed.AdvancedDeobfuscationResult = advancedResult;
                        }
                    }

                    processed.FinalContent = deobfuscatedContent;
                    processed.FinalSize = deobfuscatedContent.Length;
                    processed.Success = true;

                    // 计算压缩率
                    if (processed.OriginalSize > 0)
                    {
                        processed.CompressionRatio = (double)processed.FinalSize / processed.OriginalSize;
                    }
                }
                catch (OperationCanceledException)
                {
                    // 取消不是“脚本处理失败”，原样抛出，让批量入口停止调度。
                    throw;
                }
                catch (Exception ex)
                {
                    processed.Success = false;
                    processed.ErrorMessage = $"处理脚本失败: {ex.Message}";
                    _logger.Error($"处理脚本失败: {ex.Message}", ex);
                }

                return processed;
            });
            return processed;
        }

        /// <summary>
        /// 处理JSON资源
        /// </summary>
        private static ProcessedResource ProcessJsonResource(JsonResource jsonResource)
        {
            var processed = new ProcessedResource
            {
                Description = $"JSON资源: {jsonResource.Type}",
                OriginalContent = jsonResource.Content,
                OriginalSize = jsonResource.Content.Length
            };

            try
            {
                // 格式化JSON
                var formattedJson = JsonHelper.FormatJson(jsonResource.Content);
                processed.FinalContent = formattedJson;
                processed.FinalSize = formattedJson.Length;
                processed.Success = true;
            }
            catch (Exception ex)
            {
                processed.Success = false;
                processed.ErrorMessage = $"处理JSON资源失败: {ex.Message}";
            }

            return processed;
        }

        /// <summary>
        /// 保存处理结果
        /// </summary>
        private static async Task SaveResultsAsync(string outputDirectory, CollectionResult collectionResult, List<ProcessedResource> processedResources)
        {
            FileHelper.EnsureDirectoryExists(outputDirectory);

            // 保存原始HTML
            if (!string.IsNullOrEmpty(collectionResult.HtmlContent))
            {
                var htmlPath = Path.Combine(outputDirectory, "original.html");
                await FileHelper.WriteAllTextSafeAsync(htmlPath, collectionResult.HtmlContent);
            }

            // 保存处理后的资源
            int scriptIndex = 1;
            int jsonIndex = 1;

            foreach (var resource in processedResources)
            {
                string fileName;
                if (resource.Description.Contains("JSON"))
                {
                    fileName = $"json_{jsonIndex++}.json";
                }
                else
                {
                    fileName = $"script_{scriptIndex++}.js";
                }

                var filePath = Path.Combine(outputDirectory, fileName);
                
                if (resource.Success && !string.IsNullOrEmpty(resource.FinalContent))
                {
                    await FileHelper.WriteAllTextSafeAsync(filePath, resource.FinalContent);
                }
                else
                {
                    // 如果处理失败，保存原始内容
                    await FileHelper.WriteAllTextSafeAsync(filePath, resource.OriginalContent);
                }

                // 保存处理报告
                var reportPath = Path.Combine(outputDirectory, $"report_{Path.GetFileNameWithoutExtension(fileName)}.txt");
                await SaveResourceReportAsync(reportPath, resource);
            }

            // 保存总体报告
            var summaryReportPath = Path.Combine(outputDirectory, "processing_summary.txt");
            await SaveSummaryReportAsync(summaryReportPath, collectionResult, processedResources);
        }

        /// <summary>
        /// 保存资源处理报告
        /// </summary>
        private static async Task SaveResourceReportAsync(string reportPath, ProcessedResource resource)
        {
            var report = new StringBuilder();
            report.AppendLine("=== 资源处理报告 ===");
            report.AppendLine($"描述: {resource.Description}");
            report.AppendLine($"URL: {resource.Url}");
            report.AppendLine($"处理状态: {(resource.Success ? "成功" : "失败")}");
            
            if (!resource.Success)
            {
                report.AppendLine($"错误信息: {resource.ErrorMessage}");
            }

            report.AppendLine($"原始大小: {resource.OriginalSize} 字符");
            report.AppendLine($"最终大小: {resource.FinalSize} 字符");
            
            if (resource.OriginalSize > 0)
            {
                var compressionPercent = (1 - resource.CompressionRatio) * 100;
                report.AppendLine($"压缩率: {compressionPercent:F2}%");
            }

            report.AppendLine($"混淆分数: {resource.ObfuscationScore}");
            // ProcessedResource 上总有一个非 null 的 DecryptionResult（默认实例），
            // 用它判断“是否解密”会永远为真；应看解密本身是否成功。
            report.AppendLine($"解密应用: {resource.DecryptionResult.Success}");
            report.AppendLine($"解压缩应用: {resource.DecompressionApplied}");
            report.AppendLine($"基础反混淆应用: {resource.BasicDeobfuscationApplied}");
            report.AppendLine($"高级反混淆应用: {resource.AdvancedDeobfuscationApplied}");

            if (resource.DecryptionResult.Success)
            {
                report.AppendLine($"加密类型: {resource.DecryptionResult.EncryptionType}");
                report.AppendLine($"解密方法: {resource.DecryptionResult.DecryptionMethod}");
            }

            await FileHelper.WriteAllTextSafeAsync(reportPath, report.ToString());
        }

        /// <summary>
        /// 保存总体处理报告
        /// </summary>
        private static async Task SaveSummaryReportAsync(string reportPath, CollectionResult collectionResult, List<ProcessedResource> processedResources)
        {
            var report = new StringBuilder();
            report.AppendLine("=== 总体处理报告 ===");
            report.AppendLine($"源URL: {collectionResult.SourceUrl}");
            report.AppendLine($"处理时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            report.AppendLine();

            report.AppendLine("资源统计:");
            report.AppendLine($"- 内嵌脚本: {collectionResult.EmbeddedScripts.Count}");
            report.AppendLine($"- 外部脚本: {collectionResult.ExternalScripts.Count}");
            report.AppendLine($"- JSON资源: {collectionResult.JsonResources.Count}");
            report.AppendLine();

            var successfulResources = processedResources.Count(r => r.Success);
            var failedResources = processedResources.Count(r => !r.Success);

            report.AppendLine("处理结果:");
            report.AppendLine($"- 成功: {successfulResources}");
            report.AppendLine($"- 失败: {failedResources}");
            report.AppendLine($"- 总计: {processedResources.Count}");
            report.AppendLine();

            if (processedResources.Any(r => r.DecryptionResult.Success))
            {
                report.AppendLine("加密类型统计:");
                var encryptionTypes = processedResources
                    .Where(r => r.DecryptionResult.Success)
                    .GroupBy(r => r.DecryptionResult.EncryptionType)
                    .Select(g => new { Type = g.Key, Count = g.Count() });

                foreach (var type in encryptionTypes)
                {
                    report.AppendLine($"- {type.Type}: {type.Count}");
                }
                report.AppendLine();
            }

            report.AppendLine("详细结果:");
            foreach (var resource in processedResources)
            {
                var status = resource.Success ? "✓" : "✗";
                report.AppendLine($"{status} {resource.Description}");
                
                if (!string.IsNullOrEmpty(resource.Url))
                {
                    report.AppendLine($"  地址: {resource.Url}");
                }
                
                report.AppendLine($"  大小: {resource.OriginalSize} → {resource.FinalSize} 字符");
                
                if (resource.ObfuscationScore > 0)
                {
                    report.AppendLine($"  混淆分数: {resource.ObfuscationScore}");
                }
            }

            await FileHelper.WriteAllTextSafeAsync(reportPath, report.ToString());
        }

        /// <summary>
        /// 分析单个文件
        /// </summary>
        public async Task<FileAnalysisResult> AnalyzeFileAsync(string filePath)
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
                    result.ObfuscationScore = JsDeobfuscator.CalculateObfuscationScore(content);
                    result.IsObfuscated = JsDeobfuscator.IsObfuscated(content);
                    
                    // 高级分析
                    var advancedAnalysis = _advancedDeobfuscator.AnalyzeCode(content);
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
                _logger.Error($"分析文件失败: {ex.Message}", ex);
            }

            return result;
        }

        /// <summary>
        /// 批量处理目录中的文件。
        /// </summary>
        /// <param name="maxDegreeOfParallelism">并发处理文件的线程数，默认 4；传 1 退化为串行。</param>
        /// <param name="retainContents">
        /// 是否在返回结果里保留每个文件的原文/最终内容。指定输出目录并设为 false 时，
        /// 每个文件处理完立即落盘并释放内容；未指定输出目录时仍会保留内容。
        /// </param>
        public async Task<BatchProcessResult> ProcessDirectoryAsync(string directoryPath, string? outputDirectory = null, string? passphrase = null, int maxDegreeOfParallelism = 4, bool retainContents = true, CancellationToken cancellationToken = default)
        {
            var result = new BatchProcessResult { SourceDirectory = directoryPath };
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                if (!Directory.Exists(directoryPath))
                {
                    result.Success = false;
                    result.ErrorMessage = "目录不存在";
                    return result;
                }

                _logger.Info($"开始处理目录: {directoryPath}");

                // 单次枚举：原先对 .js/.json 各做一次全盘递归，遇到无权限目录还会整体抛异常。
                var enumerationOptions = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    // 跳过符号链接/目录联接，避免递归死循环。
                    AttributesToSkip = FileAttributes.ReparsePoint
                };

                const int maxFiles = 10_000;
                var allFiles = Directory.EnumerateFiles(directoryPath, "*.*", enumerationOptions)
                    .Where(f => f.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                                // GZip 包装的脚本由 ReadScriptAsync 解压，解出来仍是 JS。
                                f.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
                    // 输出目录在输入目录内时，重复运行不能把上次的产物再处理一遍。
                    .Where(f => string.IsNullOrEmpty(outputDirectory) || !IsUnderDirectory(f, outputDirectory))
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

                _logger.Info($"找到 {allFiles.Length} 个文件");

                // 大目录 + 输出目录：处理完一个文件立即落盘，避免全部结果驻留内存。
                var saveImmediately = !retainContents && !string.IsNullOrEmpty(outputDirectory);

                // 并行落盘时共享已占用路径，避免 app.js 与 app.js.gz 这类同源文件互相覆盖。
                var outputLock = new object();
                var usedOutputPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // 按下标写入数组，处理顺序并行但返回顺序与枚举顺序一致，结果可复现。
                var processed = new ProcessedResource?[allFiles.Length];
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, allFiles.Length),
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Clamp(maxDegreeOfParallelism, 1, 32),
                        CancellationToken = cancellationToken
                    },
                    async (index, ct) =>
                    {
                        var file = allFiles[index];
                        try
                        {
                            var content = await FileHelper.ReadScriptAsync(file);
                            var item = await ProcessScriptAsync(
                                content, $"文件: {Path.GetFileName(file)}", passphrase, cancellationToken: ct);
                            item.FilePath = file;

                            if (saveImmediately)
                            {
                                var stored = false;
                                try
                                {
                                    string outputPath;
                                    lock (outputLock)
                                    {
                                        outputPath = BatchOutputPath.Build(
                                            outputDirectory!, directoryPath, item.FilePath, index + 1, usedOutputPaths);
                                    }

                                    await WriteBatchItemAsync(outputPath, item);
                                    stored = true;
                                }
                                catch (Exception ex)
                                {
                                    // 写入失败时保留内容，至少还能在返回结果里拿到解密结果。
                                    _logger.Warning($"保存文件失败 {file}: {ex.Message}");
                                }

                                if (stored)
                                {
                                    item.OriginalContent = string.Empty;
                                    item.FinalContent = string.Empty;
                                }
                            }

                            processed[index] = item;
                        }
                        catch (OperationCanceledException)
                        {
                            // 取消要向上抛，让 Parallel.ForEachAsync 停止整批，而不是记成单文件失败。
                            throw;
                        }
                        catch (Exception ex)
                        {
                            // 单个文件读失败/解析异常不应让整批任务失败。
                            processed[index] = new ProcessedResource
                            {
                                FilePath = file,
                                Success = false,
                                ErrorMessage = ex.Message
                            };
                            _logger.Warning($"处理文件失败 {file}: {ex.Message}");
                        }
                    });

                var processedFiles = processed.Where(p => p != null).Select(p => p!).ToList();
                result.ProcessedFiles = processedFiles;

                var succeeded = processedFiles.Count(f => f.Success);
                result.Success = succeeded > 0;
                if (!result.Success)
                {
                    result.ErrorMessage = $"全部 {processedFiles.Count} 个文件处理失败";
                }

                // 保存结果
                if (!string.IsNullOrEmpty(outputDirectory))
                {
                    // saveImmediately 时文件已逐个写完，这里只补报告。
                    await SaveBatchResultsAsync(
                        outputDirectory, directoryPath, processedFiles, includeFiles: !saveImmediately, usedOutputPaths: usedOutputPaths);
                    _logger.Info($"批量处理结果已保存到: {outputDirectory}");
                }

                stopwatch.Stop();
                result.ProcessingTime = stopwatch.Elapsed;
                _logger.Info($"目录处理完成，总耗时: {result.ProcessingTime.TotalSeconds:F2}秒");
            }
            catch (OperationCanceledException)
            {
                stopwatch.Stop();
                result.Success = false;
                result.ErrorMessage = "操作已取消";
                result.ProcessingTime = stopwatch.Elapsed;
                _logger.Warning("目录处理已取消");
                throw;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                result.Success = false;
                result.ErrorMessage = $"处理目录时发生错误: {ex.Message}";
                result.ProcessingTime = stopwatch.Elapsed;
                _logger.Error($"处理目录失败: {ex.Message}", ex);
            }

            return result;
        }

        /// <summary>
        /// 判断文件是否位于指定目录下（比较完整路径前缀，避免 "out" 误匹配 "output2"）。
        /// </summary>
        private static bool IsUnderDirectory(string filePath, string directoryPath)
        {
            var root = Path.GetFullPath(directoryPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            return Path.GetFullPath(filePath)
                .StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 写出单个批量结果：成功写解密内容，失败保留原始文件。
        /// </summary>
        private static async Task WriteBatchItemAsync(string outputPath, ProcessedResource file)
        {
            var outputDir = Path.GetDirectoryName(outputPath);
            FileHelper.EnsureDirectoryExists(outputDir ?? "");

            if (file.Success && !string.IsNullOrEmpty(file.FinalContent))
            {
                await FileHelper.WriteAllTextSafeAsync(outputPath, file.FinalContent);
            }
            else if (File.Exists(file.FilePath))
            {
                // 处理失败时保留原始文件，方便人工复查；复制失败也不能中断整批保存。
                try
                {
                    File.Copy(file.FilePath, outputPath, true);
                }
                catch (IOException)
                {
                    // 目标被占用或源文件已删除：报告里仍有失败记录。
                }
                catch (UnauthorizedAccessException)
                {
                    // 无权限复制：跳过该文件，继续保存其余结果。
                }
            }
        }

        /// <summary>
        /// 保存批量处理结果。
        /// </summary>
        /// <param name="includeFiles">false 时只写报告（文件已在处理过程中逐个落盘）。</param>
        private static async Task SaveBatchResultsAsync(
            string outputDirectory,
            string sourceDirectory,
            List<ProcessedResource> processedFiles,
            bool includeFiles = true,
            HashSet<string>? usedOutputPaths = null)
        {
            FileHelper.EnsureDirectoryExists(outputDirectory);

            if (includeFiles)
            {
                var usedPaths = usedOutputPaths ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var index = 0;
                foreach (var file in processedFiles)
                {
                    index++;
                    if (string.IsNullOrWhiteSpace(file.FilePath))
                    {
                        continue;
                    }

                    var outputPath = BatchOutputPath.Build(
                        outputDirectory, sourceDirectory, file.FilePath, index, usedPaths);
                    await WriteBatchItemAsync(outputPath, file);
                }
            }

            // 保存批量处理报告
            var reportPath = Path.Combine(outputDirectory, "batch_processing_report.txt");
            await SaveBatchReportAsync(reportPath, processedFiles);
        }

        /// <summary>
        /// 保存批量处理报告
        /// </summary>
        private static async Task SaveBatchReportAsync(string reportPath, List<ProcessedResource> processedFiles)
        {
            var report = new StringBuilder();
            report.AppendLine("=== 批量处理报告 ===");
            report.AppendLine($"处理时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            report.AppendLine($"处理文件数: {processedFiles.Count}");
            report.AppendLine();

            var successfulFiles = processedFiles.Count(f => f.Success);
            var failedFiles = processedFiles.Count(f => !f.Success);

            report.AppendLine("处理结果统计:");
            report.AppendLine($"- 成功: {successfulFiles}");
            report.AppendLine($"- 失败: {failedFiles}");
            report.AppendLine();

            report.AppendLine("详细结果:");
            foreach (var file in processedFiles)
            {
                var status = file.Success ? "✓" : "✗";
                var fileName = Path.GetFileName(file.FilePath);
                report.AppendLine($"{status} {fileName}");
                
                if (!file.Success)
                {
                    report.AppendLine($"  错误: {file.ErrorMessage}");
                }
                
                report.AppendLine($"  大小: {file.OriginalSize} → {file.FinalSize} 字符");
                
                if (file.ObfuscationScore > 0)
                {
                    report.AppendLine($"  混淆分数: {file.ObfuscationScore}");
                }
                
                report.AppendLine();
            }

            await FileHelper.WriteAllTextSafeAsync(reportPath, report.ToString());
        }
    }

    /// <summary>
    /// 处理结果类
    /// </summary>
    public class ProcessResult
    {
        public string SourceUrl { get; set; } = string.Empty;
        public CollectionResult CollectionResult { get; set; } = new();
        public List<ProcessedResource> ProcessedResources { get; set; } = [];
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public TimeSpan ProcessingTime { get; set; } = new();
    }

    /// <summary>
    /// 文件分析结果类
    /// </summary>
    public class FileAnalysisResult
    {
        public string FilePath { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long FileSize { get; set; }
        public string Content { get; set; } = string.Empty;
        public int ObfuscationScore { get; set; }
        public bool IsObfuscated { get; set; }
        public bool IsValidJson { get; set; }
        public int LineCount { get; set; }
        public int FunctionCount { get; set; }
        public int VariableCount { get; set; }
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
    }

    /// <summary>
    /// 批量处理结果类
    /// </summary>
    public class BatchProcessResult
    {
        public string SourceDirectory { get; set; } = string.Empty;
        public List<ProcessedResource> ProcessedFiles { get; set; } = [];
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public TimeSpan ProcessingTime { get; set; } = new();
    }

    /// <summary>
    /// 处理后的资源类
    /// </summary>
    public class ProcessedResource
    {
        public string Description { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string OriginalContent { get; set; } = string.Empty;
        public string FinalContent { get; set; } = string.Empty;
        public int OriginalSize { get; set; }
        public int FinalSize { get; set; }
        public double CompressionRatio { get; set; } = 1.0;
        public int ObfuscationScore { get; set; }
        public DecryptionResult DecryptionResult { get; set; } = new();
        public bool DecompressionApplied { get; set; }
        public bool BasicDeobfuscationApplied { get; set; }
        public bool AdvancedDeobfuscationApplied { get; set; }
        public AdvancedDeobfuscator.DeobfuscationResult AdvancedDeobfuscationResult { get; set; } = new();
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public PluginProcessResult PluginResults { get; internal set; } = new();
        public bool IsObfuscated { get; internal set; }
    }
}