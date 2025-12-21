using JSDecryptor.Core;
using JSDecryptor.Models;

namespace JSDecryptor.TestExample;
class ProcessUrlOptimizedExample
{
    public static async Task Run()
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