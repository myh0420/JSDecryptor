using JSDecryptor.Core;
using JSDecryptor.Security;
using JSDecryptor.Utils;
using Xunit;

namespace JSDecryptor.Tests;

/// <summary>
/// 并行结果顺序、页面结果判定和配置文件落盘的回归测试。
/// </summary>
public class OrderAndReportTests
{
    [Fact]
    public async Task ProcessInParallel_PreservesInputOrder()
    {
        var items = Enumerable.Range(1, 12).ToList();

        var results = await PerformanceOptimizer.ProcessInParallel(
            items,
            async item =>
            {
                // 后面的元素先完成，验证返回顺序不受完成顺序影响。
                await Task.Delay((13 - item) * 5);
                return item;
            },
            maxDegreeOfParallelism: 4);

        Assert.Equal(items, results);
    }

    [Fact]
    public async Task ProcessBatchOptimized_PreservesInputOrderAcrossBatches()
    {
        var items = Enumerable.Range(1, 23).Select(i => i.ToString()).ToList();

        var batchResult = await PerformanceOptimizer.ProcessBatchOptimized(
            items,
            async item =>
            {
                await Task.Delay((24 - int.Parse(item)) % 7 * 3);
                return item;
            },
            batchSize: 5);

        Assert.Equal(items, batchResult.Results);
        Assert.Equal(items.Count, batchResult.TotalCount);
    }

    [Fact]
    public void EvaluatePages_AllScriptsFailed_IsNotSuccess()
    {
        var pages = new List<ProcessedPage>
        {
            new()
            {
                Url = "https://example.com/app.js",
                ProcessedScripts =
                [
                    new ProcessedResource { Success = false, ErrorMessage = "解密失败" },
                    new ProcessedResource { Success = false, ErrorMessage = "解密失败" }
                ]
            }
        };

        var success = EnhancedApplicationCore.EvaluatePages(pages, out var total, out var succeeded, out var error);

        Assert.False(success);
        Assert.Equal(2, total);
        Assert.Equal(0, succeeded);
        Assert.Contains("所有脚本处理失败", error);
    }

    [Fact]
    public void EvaluatePages_OneSuccessfulScript_IsSuccess()
    {
        var pages = new List<ProcessedPage>
        {
            new()
            {
                ProcessedScripts =
                [
                    new ProcessedResource { Success = false },
                    new ProcessedResource { Success = true }
                ]
            }
        };

        var success = EnhancedApplicationCore.EvaluatePages(pages, out var total, out var succeeded, out var error);

        Assert.True(success);
        Assert.Equal(2, total);
        Assert.Equal(1, succeeded);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void EvaluatePages_NoScripts_IsSuccess()
    {
        var success = EnhancedApplicationCore.EvaluatePages(
            [], out var total, out var succeeded, out var error);

        Assert.True(success);
        Assert.Equal(0, total);
        Assert.Equal(0, succeeded);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void SummaryReport_NoScripts_DoesNotPrintNaN()
    {
        using var core = new EnhancedApplicationCore();

        var report = core.GenerateSummaryReport(new EnhancedProcessResult
        {
            SourceUrl = "https://example.com/",
            Success = true,
            ProcessedPages = []
        });

        Assert.DoesNotContain("NaN", report);
        Assert.Contains("成功率", report);
    }

    [Fact]
    public async Task ProcessWithCache_DoesNotCacheFailure()
    {
        using var optimizer = new PerformanceOptimizer();
        var calls = 0;

        async Task<string> ProcessAsync()
        {
            calls++;
            await Task.Yield();
            return calls == 1 ? "fail" : "ok";
        }

        // 第一次失败不写缓存，第二次重试能拿到成功结果。
        var first = await optimizer.ProcessWithCacheAsync(
            "retry-key", ProcessAsync, TimeSpan.FromMinutes(1), r => r == "ok");
        var second = await optimizer.ProcessWithCacheAsync(
            "retry-key", ProcessAsync, TimeSpan.FromMinutes(1), r => r == "ok");
        // 成功结果按默认行为缓存，第三次不再执行处理器。
        var third = await optimizer.ProcessWithCacheAsync(
            "retry-key", ProcessAsync, TimeSpan.FromMinutes(1), r => r == "ok");

        Assert.Equal("fail", first);
        Assert.Equal("ok", second);
        Assert.Equal("ok", third);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task EnhancedBatch_ReportsProcessingTime()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"batch_time_{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(root);
            await File.WriteAllTextAsync(Path.Combine(root, "a.js"), "var a=1;");

            using var core = new EnhancedApplicationCore();
            var result = await core.ProcessDirectoryOptimizedAsync(root);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.True(result.ProcessingTime > TimeSpan.Zero, $"ProcessingTime={result.ProcessingTime}");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    public void SecurityConfig_Save_ReloadsAndLeavesNoTempFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"jsdec_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);

        try
        {
            var configPath = Path.Combine(directory, "security.config");

            var config = new SecurityConfig(configPath);
            config.AddKeyForUrl("https://example.com/app.js", "secret-key");

            Assert.True(File.Exists(configPath));
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));

            // 重新构造应当能读回密钥，证明落盘内容是完整可解密的。
            var reloaded = new SecurityConfig(configPath);
            Assert.Equal("secret-key", reloaded.GetKeyForUrl("https://example.com/app.js"));
            Assert.True(reloaded.HasKeyForUrl("https://EXAMPLE.com/app.js"));
        }
        finally
        {
            try
            {
                Directory.Delete(directory, true);
            }
            catch
            {
                // 测试清理失败不影响断言结果。
            }
        }
    }
}
