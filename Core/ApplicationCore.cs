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
    public class ApplicationCore
    {
        private readonly DecryptionService _decryptionService;
        private readonly CompressionService _compressionService;
        private readonly JsDeobfuscator _deobfuscator;
        private readonly AdvancedDeobfuscator _advancedDeobfuscator;
        private readonly ResourceCollector _resourceCollector;
        private readonly Logger _logger;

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
        /// 处理URL并提取资源
        /// </summary>
        /// <param name="url">目标URL</param>
        /// <param name="outputDirectory">输出目录</param>
        /// <returns>处理结果</returns>
        public async Task<ProcessResult> ProcessUrlAsync(string url, string? outputDirectory = null)
        {
            var result = new ProcessResult { SourceUrl = url };
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                _logger.Info($"开始处理URL: {url}");

                // 1. 收集资源
                _logger.Info("正在收集资源...");
                var collectionResult = await _resourceCollector.CollectFromUrlAsync(url);
                
                if (!collectionResult.Success)
                {
                    result.Success = false;
                    result.ErrorMessage = $"资源收集失败: {collectionResult.ErrorMessage}";
                    return result;
                }

                result.CollectionResult = collectionResult;
                _logger.Info($"资源收集完成: {collectionResult.EmbeddedScripts.Count} 个内嵌脚本, {collectionResult.ExternalScripts.Count} 个外部脚本, {collectionResult.JsonResources.Count} 个JSON资源");

                // 2. 处理资源
                var processedResources = new List<ProcessedResource>();

                // 处理内嵌脚本
                foreach (var script in collectionResult.EmbeddedScripts)
                {
                    var processed = await ProcessScriptAsync(script, "嵌入式脚本");
                    processedResources.Add(processed);
                }

                // 处理外部脚本
                foreach (var externalScript in collectionResult.ExternalScripts)
                {
                    var processed = await ProcessScriptAsync(externalScript.Content, $"外部脚本: {externalScript.Url}");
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
                result.Success = true;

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
        public async Task<ProcessedResource> ProcessScriptAsync(string content, string description)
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
                    // 1. 解密
                    var decryptionResult = _decryptionService.AutoDecrypt(content);
                    processed.DecryptionResult = decryptionResult;

                    if (!decryptionResult.Success)
                    {
                        processed.Success = false;
                        processed.ErrorMessage = $"解密失败: {decryptionResult.ErrorMessage}";
                        return processed;
                    }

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

                    // 3. 基础反混淆
                    var obfuscationScore = JsDeobfuscator.CalculateObfuscationScore(decompressedContent);
                    processed.ObfuscationScore = obfuscationScore;

                    string deobfuscatedContent;
                    if (obfuscationScore > 30)
                    {
                        deobfuscatedContent = _deobfuscator.Deobfuscate(decompressedContent);
                        processed.BasicDeobfuscationApplied = true;
                    }
                    else
                    {
                        deobfuscatedContent = decompressedContent;
                    }

                    // 4. 高级反混淆（如果需要）
                    if (obfuscationScore > 60)
                    {
                        var advancedResult = _advancedDeobfuscator.AdvancedDeobfuscate(deobfuscatedContent);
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
            report.AppendLine($"解密应用: {resource.DecryptionResult != null}");
            report.AppendLine($"解压缩应用: {resource.DecompressionApplied}");
            report.AppendLine($"基础反混淆应用: {resource.BasicDeobfuscationApplied}");
            report.AppendLine($"高级反混淆应用: {resource.AdvancedDeobfuscationApplied}");

            if (resource.DecryptionResult != null)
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

            if (processedResources.Any(r => r.DecryptionResult != null))
            {
                report.AppendLine("加密类型统计:");
                var encryptionTypes = processedResources
                    .Where(r => r.DecryptionResult != null)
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
        /// 批量处理目录中的文件
        /// </summary>
        public async Task<BatchProcessResult> ProcessDirectoryAsync(string directoryPath, string? outputDirectory = null)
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

                // 查找所有JS和JSON文件
                var jsFiles = Directory.GetFiles(directoryPath, "*.js", SearchOption.AllDirectories);
                var jsonFiles = Directory.GetFiles(directoryPath, "*.json", SearchOption.AllDirectories);
                var allFiles = jsFiles.Concat(jsonFiles).ToArray();

                _logger.Info($"找到 {allFiles.Length} 个文件 ({jsFiles.Length} 个JS文件, {jsonFiles.Length} 个JSON文件)");

                var processedFiles = new List<ProcessedResource>();

                foreach (var file in allFiles)
                {
                    _logger.Info($"处理文件: {file}");
                    var content = await FileHelper.ReadAllTextSafeAsync(file);
                    var processed = await ProcessScriptAsync(content, $"文件: {Path.GetFileName(file)}");
                    processed.FilePath = file;
                    processedFiles.Add(processed);
                }

                result.ProcessedFiles = processedFiles;
                result.Success = true;

                // 保存结果
                if (!string.IsNullOrEmpty(outputDirectory))
                {
                    await SaveBatchResultsAsync(outputDirectory, processedFiles);
                    _logger.Info($"批量处理结果已保存到: {outputDirectory}");
                }

                stopwatch.Stop();
                result.ProcessingTime = stopwatch.Elapsed;
                _logger.Info($"目录处理完成，总耗时: {result.ProcessingTime.TotalSeconds:F2}秒");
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
        /// 保存批量处理结果
        /// </summary>
        private static async Task SaveBatchResultsAsync(string outputDirectory, List<ProcessedResource> processedFiles)
        {
            FileHelper.EnsureDirectoryExists(outputDirectory);

            foreach (var file in processedFiles)
            {
                var relativePath = file.FilePath.Replace(Path.GetPathRoot(file.FilePath)??"", "");
                var outputPath = Path.Combine(outputDirectory, relativePath);

                // 确保输出目录存在
                var outputDir = Path.GetDirectoryName(outputPath);
                FileHelper.EnsureDirectoryExists(outputDir ?? "");

                if (file.Success && !string.IsNullOrEmpty(file.FinalContent))
                {
                    await FileHelper.WriteAllTextSafeAsync(outputPath, file.FinalContent);
                }
                else
                {
                    // 如果处理失败，复制原始文件
                    File.Copy(file.FilePath, outputPath, true);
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