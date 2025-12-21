using JSDecryptor.Core;
using JSDecryptor.Analysis;
using JSDecryptor.Utils;
using System.Text;
using JSDecryptor.Security;

namespace JSDecryptor.TestExample;
/// <summary>
/// 高级分析和报告生成
/// </summary>
class AdvancedAnalysisDemo
{
    public static async Task Run()
    {
        using var core = new EnhancedApplicationCore();

        // 处理复杂的JavaScript文件
        var analysisResult = await EnhancedApplicationCore.AnalyzeFileAsync("complex-obfuscated.js");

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
        
        if (securityResult.Success && securityResult.Metadata.TryGetValue("RiskLevel", out object? value))
        {
            report.AppendLine("🛡️ 安全分析");
            report.AppendLine($"   风险等级: {value}");
            report.AppendLine($"   恶意代码检测: {securityResult.Metadata["MalwareDetections"]} 个");
            report.AppendLine();
        }
        
        await FileHelper.WriteAllTextSafeAsync("analysis_report.txt", report.ToString());
        Console.WriteLine("📄 详细报告已生成: analysis_report.txt");
    }
}