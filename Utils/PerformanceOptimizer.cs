using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace JSDecryptor.Utils;

/// <summary>
/// 性能优化器
/// 提供内存管理、缓存、并行处理等性能优化功能
/// </summary>
public class PerformanceOptimizer : IDisposable
{
    private readonly MemoryCache _memoryCache;
    private readonly ConcurrentDictionary<string, object> _resourceCache;
    private readonly PerformanceMonitor _monitor;
    private bool _disposed = false;

    public PerformanceOptimizer()
    {
        _memoryCache = new MemoryCache(1024 * 1024 * 100); // 100MB缓存
        _resourceCache = new ConcurrentDictionary<string, object>();
        _monitor = new PerformanceMonitor();
    }

    /// <summary>
    /// 并行处理项目
    /// </summary>
    public static async Task<List<TResult>> ProcessInParallel<TItem, TResult>(
        IEnumerable<TItem> items,
        Func<TItem, Task<TResult>> processor,
        int maxDegreeOfParallelism = 0,
        CancellationToken cancellationToken = default)
    {
        if (maxDegreeOfParallelism <= 0)
        {
            maxDegreeOfParallelism = Environment.ProcessorCount;
        }

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism,
            CancellationToken = cancellationToken
        };

        var results = new ConcurrentBag<TResult>();
        var exceptions = new ConcurrentQueue<Exception>();

        try
        {
            await Parallel.ForEachAsync(items, options, async (item, ct) =>
            {
                try
                {
                    var result = await processor(item);
                    results.Add(result);
                }
                catch (Exception ex)
                {
                    exceptions.Enqueue(ex);
                }
            });
        }
        catch (Exception ex)
        {
            exceptions.Enqueue(ex);
        }

        if (!exceptions.IsEmpty)
        {
            throw new AggregateException(exceptions);
        }

        return [.. results];
    }

    /// <summary>
    /// 带缓存的处理
    /// </summary>
    public async Task<TResult> ProcessWithCacheAsync<TResult>(
        string cacheKey,
        Func<Task<TResult>> processor,
        TimeSpan? cacheDuration = null)
    {
        // 检查缓存
        if (_memoryCache.TryGetValue(cacheKey, out TResult cachedResult))
        {
            _monitor.RecordCacheHit();
            return cachedResult;
        }

        _monitor.RecordCacheMiss();

        // 执行处理
        var result = await processor();

        // 缓存结果
        var duration = cacheDuration ?? TimeSpan.FromMinutes(30);
        _memoryCache.Set(cacheKey, result, duration);

        return result;
    }

    /// <summary>
    /// 批量处理优化
    /// </summary>
    public static async Task<BatchProcessResult<T>> ProcessBatchOptimized<T>(
        IEnumerable<string> items,
        Func<string, Task<T>> processor,
        int batchSize = 100)
    {
        var result = new BatchProcessResult<T>();
        var batches = items.Batch(batchSize);

        foreach (var batch in batches)
        {
            var batchResults = await ProcessInParallel(batch, processor);
            result.Results.AddRange(batchResults.Where(r => r != null));
        }

        return result;
    }

    /// <summary>
    /// 内存优化处理
    /// </summary>
    public static async Task<TResult> ProcessMemoryOptimized<TResult>(
        string largeContent,
        Func<string, TResult> processor)
    {
        using var memoryManager = new MemoryManager(1024 * 1024 * 50); // 50MB限制

        // 使用流式处理大内容
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(largeContent));
        using var reader = new StreamReader(stream, Encoding.UTF8, false, 4096, true);

        var processedChunks = new List<string>();
        var buffer = new char[4096];
        int bytesRead;

        while ((bytesRead = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            var chunk = new string(buffer, 0, bytesRead);
            var processedChunk = processor(chunk);
            processedChunks.Add(processedChunk?.ToString() ?? string.Empty);

            // 检查内存使用
            if (memoryManager.IsMemoryCritical)
            {
                MemoryManager.ForceGarbageCollection();
            }
        }

        // 合并结果
        var finalResult = string.Join("", processedChunks);
        return (TResult)(object)finalResult;
    }

    /// <summary>
    /// 获取性能统计
    /// </summary>
    public PerformanceStats GetPerformanceStats()
    {
        return _monitor.GetStats();
    }

    /// <summary>
    /// 重置性能统计
    /// </summary>
    public void ResetStats()
    {
        _monitor.Reset();
    }

    //public void Dispose()
    //{
    //    if (!_disposed)
    //    {
    //        _memoryCache?.Dispose();
    //        _monitor?.Dispose();
    //        _disposed = true;
    //    }
    //}
    ~PerformanceOptimizer()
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
            _memoryCache?.Dispose();
            _monitor?.Dispose();
            //_disposed = true;
            // 释放托管资源
        }

        // 释放非托管资源
        _disposed = true;
    }
}

/// <summary>
/// 内存缓存
/// </summary>
internal class MemoryCache : IDisposable
{
    private readonly ConcurrentDictionary<string, (object item, DateTime expiry)> _cache;
    private readonly long _maxSize;
    private long _currentSize;
    private readonly Timer _cleanupTimer;

    public MemoryCache(long maxSize)
    {
        _cache = new ConcurrentDictionary<string, (object, DateTime)>();
        _maxSize = maxSize;
        _currentSize = 0;

        // 定期清理过期项目
        _cleanupTimer = new Timer(Cleanup, null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));
    }

    public bool TryGetValue<T>(string key, out T value)
    {
        value = default!;

        if (_cache.TryGetValue(key, out var cached) && DateTime.Now < cached.expiry)
        {
            value = (T)cached.item;
            return true;
        }

        return false;
    }

    public void Set<T>(string key, T value, TimeSpan duration)
    {
        var size = EstimateSize(value);

        // 如果超过最大大小，清理一些项目
        while (_currentSize + size > _maxSize && !_cache.IsEmpty)
        {
            RemoveOldest();
        }

        var expiry = DateTime.Now.Add(duration);
        ValueExpiry<T> valueExpiry = new(value, expiry);
        _cache[key] = valueExpiry!;
        _currentSize += size;
    }

    private static long EstimateSize<T>(T? value)
    {
        if (value == null) return 0;

        if (value is string str)
        {
            return Encoding.UTF8.GetByteCount(str);
        }

        // 简单估算，实际应该更精确
        return 100; // 默认估算大小
    }

    private void RemoveOldest()
    {
        var oldest = _cache.OrderBy(kvp => kvp.Value.expiry).FirstOrDefault();
        if (!string.IsNullOrEmpty(oldest.Key))
        {
            Remove(oldest.Key);
        }
    }

    public void Remove(string key)
    {
        if (_cache.TryRemove(key, out var removed))
        {
            _currentSize -= EstimateSize(removed.item);
        }
    }

    private void Cleanup(object? state)
    {
        var now = DateTime.Now;
        var expiredKeys = _cache.Where(kvp => kvp.Value.expiry < now).Select(kvp => kvp.Key).ToList();

        foreach (var key in expiredKeys)
        {
            Remove(key);
        }
    }

    public void Dispose()
    {
        _cleanupTimer?.Dispose();
        _cache.Clear();
        _currentSize = 0;
    }
}

/// <summary>
/// 性能监控器
/// </summary>
internal class PerformanceMonitor : IDisposable
{
    private readonly Stopwatch _totalTimer;
    private long _cacheHits;
    private long _cacheMisses;
    private long _processedItems;
    private readonly List<TimeSpan> _processingTimes;

    public PerformanceMonitor()
    {
        _totalTimer = Stopwatch.StartNew();
        _processingTimes = [];
    }

    public void RecordCacheHit() => Interlocked.Increment(ref _cacheHits);
    public void RecordCacheMiss() => Interlocked.Increment(ref _cacheMisses);
    public void RecordProcessedItem() => Interlocked.Increment(ref _processedItems);

    public void RecordProcessingTime(TimeSpan time)
    {
        lock (_processingTimes)
        {
            _processingTimes.Add(time);
        }
    }

    public PerformanceStats GetStats()
    {
        var stats = new PerformanceStats
        {
            TotalUptime = _totalTimer.Elapsed,
            CacheHits = _cacheHits,
            CacheMisses = _cacheMisses,
            ProcessedItems = _processedItems,
            CacheHitRate = _cacheHits + _cacheMisses > 0 ?
                (double)_cacheHits / (_cacheHits + _cacheMisses) : 0
        };

        lock (_processingTimes)
        {
            if (_processingTimes.Count > 0)
            {
                stats.AverageProcessingTime = TimeSpan.FromTicks(
                    (long)_processingTimes.Average(t => t.Ticks));
                stats.MinProcessingTime = _processingTimes.Min();
                stats.MaxProcessingTime = _processingTimes.Max();
            }
        }

        // 添加内存信息
        stats.MemoryUsage = GC.GetTotalMemory(false);
        stats.Generation0Collections = GC.CollectionCount(0);
        stats.Generation1Collections = GC.CollectionCount(1);
        stats.Generation2Collections = GC.CollectionCount(2);

        return stats;
    }

    public void Reset()
    {
        _cacheHits = 0;
        _cacheMisses = 0;
        _processedItems = 0;
        lock (_processingTimes)
        {
            _processingTimes.Clear();
        }
        _totalTimer.Restart();
    }

    public void Dispose()
    {
        _totalTimer.Stop();
    }
}

/// <summary>
/// 内存管理器
/// </summary>
internal class MemoryManager(long memoryLimit) : IDisposable
{
    private readonly long _memoryLimit = memoryLimit;
    private readonly long _initialMemory = GC.GetTotalMemory(true);

    public bool IsMemoryCritical
    {
        get
        {
            var currentMemory = GC.GetTotalMemory(false);
            return currentMemory - _initialMemory > _memoryLimit;
        }
    }

    public static void ForceGarbageCollection()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    public void Dispose()
    {
        ForceGarbageCollection();
    }
}

/// <summary>
/// 性能统计
/// </summary>
public class PerformanceStats
{
    public TimeSpan TotalUptime { get; set; }
    public long CacheHits { get; set; }
    public long CacheMisses { get; set; }
    public double CacheHitRate { get; set; }
    public long ProcessedItems { get; set; }
    public TimeSpan AverageProcessingTime { get; set; }
    public TimeSpan MinProcessingTime { get; set; }
    public TimeSpan MaxProcessingTime { get; set; }
    public long MemoryUsage { get; set; }
    public int Generation0Collections { get; set; }
    public int Generation1Collections { get; set; }
    public int Generation2Collections { get; set; }

    public override string ToString()
    {
        return $@"性能统计:
                        运行时间: {TotalUptime}
                        缓存命中: {CacheHits} (命中率: {CacheHitRate:P2})
                        处理项目: {ProcessedItems}
                        平均处理时间: {AverageProcessingTime.TotalMilliseconds:F2}ms
                        内存使用: {FileHelper.GetHumanReadableSize(MemoryUsage)}
                        GC 统计: Gen0={Generation0Collections}, Gen1={Generation1Collections}, Gen2={Generation2Collections}";
    }
}

/// <summary>
/// 批量处理结果
/// </summary>
public class BatchProcessResult<T>
{
    public List<T> Results { get; set; } = [];
    public int TotalCount => Results.Count;
    public int SuccessfulCount => Results.Count(r => r != null);
    public int FailedCount => TotalCount - SuccessfulCount;
}

internal record struct ValueExpiry<T>(T Value, DateTime Expiry)
{
    public static implicit operator (T value, DateTime expiry)(ValueExpiry<T> value)
    {
        return (value.Value, value.Expiry);
    }

    public static implicit operator ValueExpiry<T>((T value, DateTime expiry) value)
    {
        return new ValueExpiry<T>(value.value, value.expiry);
    }
}


// 扩展方法
public static class EnumerableExtensions
{
    public static IEnumerable<IEnumerable<T>> Batch<T>(this IEnumerable<T> source, int? batchSize)
    {
        var batch = new List<T>();
        foreach (var item in source)
        {
            batch.Add(item);
            if (batch.Count >= batchSize)
            {
                yield return batch;
                batch = [];
            }
        }

        if (batch.Count > 0)
            yield return batch;
    }
}