using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using JSDecryptor.Utils;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace JSDecryptor.Tests;

/// <summary>
/// 性能基准测试
/// 测试PerformanceOptimizer的各种性能优化功能
/// </summary>
[MemoryDiagnoser]
[RankColumn]
[Orderer(BenchmarkDotNet.Order.SummaryOrderPolicy.FastestToSlowest)]
[SimpleJob(RuntimeMoniker.Net80, iterationCount: 10, warmupCount: 3)]
public class PerformanceBenchmarks
{
    private const int TestItemsCount = 1000;
    private const int BatchSize = 100;
    private const int CacheItemsCount = 1000;
    private const int LargeContentSize = 1024 * 1024; // 1MB
    
    private List<string> _testItems = [];
    private PerformanceOptimizer _optimizerFifo = default!;
    private PerformanceOptimizer _optimizerLru = default!;
    private PerformanceOptimizer _optimizerLfu = default!;
    private string _largeContent = string.Empty;
    
    /// <summary>
    /// 初始化测试数据
    /// </summary>
    [GlobalSetup]
    public void GlobalSetup()
    {
        // 初始化测试项目
        _testItems = new List<string>(TestItemsCount);
        for (int i = 0; i < TestItemsCount; i++)
        {
            _testItems.Add($"TestItem_{i}_" + new string('x', 100));
        }
        
        // 初始化不同缓存策略的优化器
        _optimizerFifo = new PerformanceOptimizer(evictionPolicy: CacheEvictionPolicy.FIFO);
        _optimizerLru = new PerformanceOptimizer(evictionPolicy: CacheEvictionPolicy.LRU);
        _optimizerLfu = new PerformanceOptimizer(evictionPolicy: CacheEvictionPolicy.LFU);
        
        // 生成大内容
        var builder = new StringBuilder(LargeContentSize);
        for (int i = 0; i < LargeContentSize; i++)
        {
            builder.Append((char)('a' + (i % 26)));
        }
        _largeContent = builder.ToString();
    }
    
    /// <summary>
    /// 测试同步处理性能
    /// </summary>
    [Benchmark]
    public async Task<int> SyncProcessing()
    {
        var resultCount = 0;
        foreach (var item in _testItems)
        {
            var result = await ProcessItem(item);
            if (result != null) resultCount++;
        }
        return resultCount;
    }
    
    /// <summary>
    /// 测试并行处理性能
    /// </summary>
    [Benchmark]
    public async Task<int> ParallelProcessing()
    {
        var results = await PerformanceOptimizer.ProcessInParallel(_testItems, ProcessItem);
        return results.Count(r => r != null);
    }
    
    /// <summary>
    /// 测试自定义并行度的并行处理性能
    /// </summary>
    [Benchmark]
    public async Task<int> ParallelProcessingWithCustomDegree()
    {
        var results = await PerformanceOptimizer.ProcessInParallel(_testItems, ProcessItem, 4);
        return results.Count(r => r != null);
    }
    
    /// <summary>
    /// 测试批量处理优化性能
    /// </summary>
    [Benchmark]
    public async Task<int> BatchProcessingOptimized()
    {
        var result = await PerformanceOptimizer.ProcessBatchOptimized(_testItems, ProcessItem);
        return result.TotalCount;
    }
    
    /// <summary>
    /// 测试内存优化处理性能
    /// </summary>
    [Benchmark]
    public async Task<int> MemoryOptimizedProcessing()
    {
        return await PerformanceOptimizer.ProcessMemoryOptimized(_largeContent, async stream =>
        {
            using var reader = new StreamReader(stream);
            var content = await reader.ReadToEndAsync();
            return content.Length;
        });
    }
    
    /// <summary>
    /// 测试FIFO缓存策略性能
    /// </summary>
    [Benchmark]
    public async Task<int> FifoCachePerformance()
    {
        return await TestCachePerformance(_optimizerFifo);
    }
    
    /// <summary>
    /// 测试LRU缓存策略性能
    /// </summary>
    [Benchmark]
    public async Task<int> LruCachePerformance()
    {
        return await TestCachePerformance(_optimizerLru);
    }
    
    /// <summary>
    /// 测试LFU缓存策略性能
    /// </summary>
    [Benchmark]
    public async Task<int> LfuCachePerformance()
    {
        return await TestCachePerformance(_optimizerLfu);
    }
    
    /// <summary>
    /// 测试FIFO缓存策略带加密的性能
    /// </summary>
    [Benchmark]
    public async Task<int> FifoCacheWithEncryptionPerformance()
    {
        var optimizer = new PerformanceOptimizer(evictionPolicy: CacheEvictionPolicy.FIFO, enableCacheEncryption: true);
        return await TestCachePerformance(optimizer);
    }
    
    /// <summary>
    /// 测试LRU缓存策略带加密的性能
    /// </summary>
    [Benchmark]
    public async Task<int> LruCacheWithEncryptionPerformance()
    {
        var optimizer = new PerformanceOptimizer(evictionPolicy: CacheEvictionPolicy.LRU, enableCacheEncryption: true);
        return await TestCachePerformance(optimizer);
    }
    
    /// <summary>
    /// 测试LFU缓存策略带加密的性能
    /// </summary>
    [Benchmark]
    public async Task<int> LfuCacheWithEncryptionPerformance()
    {
        var optimizer = new PerformanceOptimizer(evictionPolicy: CacheEvictionPolicy.LFU, enableCacheEncryption: true);
        return await TestCachePerformance(optimizer);
    }
    
    /// <summary>
    /// 测试对象大小估算性能
    /// </summary>
    [Benchmark]
    public long EstimateSizePerformance()
    {
        long totalSize = 0;
        foreach (var item in _testItems)
        {
            totalSize += PerformanceOptimizer.EstimateSize(item);
        }
        return totalSize;
    }
    
    #region 辅助方法
    
    /// <summary>
    /// 测试单个项目的处理函数
    /// </summary>
    /// <param name="item">要处理的项目</param>
    /// <returns>处理结果</returns>
    private async Task<string> ProcessItem(string item)
    {
        // 模拟处理延迟
        await Task.Delay(1);
        return item.ToUpper();
    }
    
    /// <summary>
    /// 测试缓存性能的通用方法
    /// </summary>
    /// <param name="optimizer">性能优化器实例</param>
    /// <returns>缓存命中次数</returns>
    private async Task<int> TestCachePerformance(PerformanceOptimizer optimizer)
    {
        // 先填充缓存
        for (int i = 0; i < CacheItemsCount; i++)
        {
            var key = "cache_key_" + i;
            await optimizer.ProcessWithCacheAsync(key, async () =>
            {
                await Task.Delay(1);
                return "cache_value_" + i;
            }, TimeSpan.FromMinutes(1));
        }
        
        // 测试缓存命中
        for (int i = 0; i < CacheItemsCount; i++)
        {
            var key = "cache_key_" + i;
            await optimizer.ProcessWithCacheAsync(key, async () =>
            {
                await Task.Delay(1);
                return "cache_value_" + i;
            }, TimeSpan.FromMinutes(1));
        }
        
        var stats = optimizer.GetPerformanceStats();
        return (int)stats.CacheHits;
    }
    
    #endregion
}
