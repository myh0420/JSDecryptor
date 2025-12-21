using JSDecryptor.Core;
using JSDecryptor.Utils;
using System.Text;

namespace JSDecryptor.TestExample;
class BatchProcessorExample
{
    public static async Task Run()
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
        if (successfulFiles.Count != 0)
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
        if (failedFiles.Count != 0)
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