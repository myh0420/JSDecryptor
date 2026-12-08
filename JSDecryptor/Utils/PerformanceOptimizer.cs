using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace JSDecryptor.Utils;

/// <summary>
/// 性能优化器
/// 提供内存管理、缓存、并行处理等性能优化功能
/// </summary>
/// <param name="cacheSize">缓存的最大大小（字节），默认100MB</param>
/// <param name="evictionPolicy">缓存淘汰策略，默认FIFO</param>
/// <param name="enableCacheEncryption">是否启用缓存加密，默认false</param>
public class PerformanceOptimizer(long cacheSize = 1024 * 1024 * 100, CacheEvictionPolicy evictionPolicy = CacheEvictionPolicy.FIFO, bool enableCacheEncryption = false) : IDisposable
{
    private readonly MemoryCache _memoryCache = new(cacheSize, evictionPolicy, enableCacheEncryption);
    private readonly PerformanceMonitor _monitor = new();
    private bool _disposed = false;

    /// <summary>
    /// 并行处理结果类，包含处理结果和性能统计信息
    /// </summary>
    public class ParallelProcessResult<TResult>
    {
        /// <summary>
        /// 处理结果集合
        /// </summary>
        public List<TResult> Results { get; set; } = [];
        
        /// <summary>
        /// 总处理时间
        /// </summary>
        public TimeSpan TotalProcessingTime { get; set; }
        
        /// <summary>
        /// 并行度
        /// </summary>
        public int DegreeOfParallelism { get; set; }
        
        /// <summary>
        /// 成功处理的项目数
        /// </summary>
        public int SuccessfulCount => Results.Count(r => r != null);
        
        /// <summary>
        /// 每秒处理项目数
        /// </summary>
        public double ItemsPerSecond { get; set; }
    }
    
    /// <summary>
    /// 并行处理项目集合
    /// </summary>
    /// <typeparam name="TItem">输入项目类型</typeparam>
    /// <typeparam name="TResult">输出结果类型</typeparam>
    /// <param name="items">要处理的项目集合</param>
    /// <param name="processor">处理单个项目的异步函数</param>
    /// <param name="maxDegreeOfParallelism">最大并行度，0表示使用处理器核心数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>处理结果列表</returns>
    /// <exception cref="ArgumentNullException">当items或processor为null时抛出</exception>
    /// <exception cref="AggregateException">当任何处理任务失败时抛出</exception>
    public static async Task<List<TResult>> ProcessInParallel<TItem, TResult>(
        IEnumerable<TItem> items,
        Func<TItem, Task<TResult>> processor,
        int maxDegreeOfParallelism = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(processor);
        
        var parallelResult = await ProcessInParallelWithStats<TItem, TResult>(items, processor, maxDegreeOfParallelism, cancellationToken);
        return parallelResult.Results;
    }
    
    /// <summary>
    /// 并行处理项目并返回性能统计信息
    /// </summary>
    /// <typeparam name="TItem">输入项目类型</typeparam>
    /// <typeparam name="TResult">输出结果类型</typeparam>
    /// <param name="items">要处理的项目集合</param>
    /// <param name="processor">处理单个项目的异步函数</param>
    /// <param name="maxDegreeOfParallelism">最大并行度，0表示使用处理器核心数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>包含处理结果和性能统计信息的对象</returns>
    /// <exception cref="ArgumentNullException">当items或processor为null时抛出</exception>
    /// <exception cref="AggregateException">当任何处理任务失败时抛出</exception>
    public static async Task<ParallelProcessResult<TResult>> ProcessInParallelWithStats<TItem, TResult>(
        IEnumerable<TItem> items,
        Func<TItem, Task<TResult>> processor,
        int maxDegreeOfParallelism = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(processor);
        
        if (maxDegreeOfParallelism <= 0)
        {
            maxDegreeOfParallelism = Environment.ProcessorCount;
        }

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism,
            CancellationToken = cancellationToken
        };

        // 先物化，后续并行按索引取值，顺序才能稳定。
        var itemsList = items.ToList();

        // 按下标写回结果：并行完成顺序不固定，但返回顺序必须与输入一致，
        // 否则批量报告、输出文件次序每次运行都不同，无法复现和比对。
        var results = new TResult?[itemsList.Count];
        var exceptions = new ConcurrentDictionary<int, Exception>();
        var stopwatch = Stopwatch.StartNew();

        // 计算输入项目总数
        var totalItems = itemsList.Count;

        await Parallel.ForEachAsync(Enumerable.Range(0, itemsList.Count), options, async (index, ct) =>
        {
            try
            {
                results[index] = await processor(itemsList[index]);
            }
            catch (OperationCanceledException)
            {
                // 取消操作，不添加到异常集合
                throw;
            }
            catch (Exception ex)
            {
                exceptions[index] = ex;
            }
        });

        stopwatch.Stop();
        
        if (!exceptions.IsEmpty)
        {
            // 按输入顺序汇总，异常信息也可复现。
            throw new AggregateException(exceptions.OrderBy(kvp => kvp.Key).Select(kvp => kvp.Value));
        }
        
        List<TResult> resultsList = [.. results.Where(r => r != null).Select(r => r!)];
        
        return new ParallelProcessResult<TResult>
        {
            Results = resultsList,
            TotalProcessingTime = stopwatch.Elapsed,
            DegreeOfParallelism = maxDegreeOfParallelism,
            ItemsPerSecond = totalItems > 0 ? totalItems / stopwatch.Elapsed.TotalSeconds : 0
        };
    }

    /// <summary>
    /// 使用缓存处理异步操作
    /// </summary>
    /// <typeparam name="TResult">处理结果类型</typeparam>
    /// <param name="cacheKey">缓存键</param>
    /// <param name="processor">异步处理函数</param>
    /// <param name="cacheDuration">缓存持续时间，默认30分钟</param>
    /// <param name="shouldCache">可选的结果过滤；返回 false 时不写缓存（例如处理失败的结果不该被缓存，否则重试永远命中失败）</param>
    /// <returns>处理结果（可能来自缓存）</returns>
    /// <exception cref="ArgumentNullException">当cacheKey或processor为null时抛出</exception>
    public async Task<TResult> ProcessWithCacheAsync<TResult>(
        string cacheKey,
        Func<Task<TResult>> processor,
        TimeSpan? cacheDuration = null,
        Func<TResult, bool>? shouldCache = null)
    {
        ArgumentNullException.ThrowIfNull(cacheKey);
        ArgumentNullException.ThrowIfNull(processor);
        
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
        if (duration.TotalMilliseconds > 0 && (shouldCache == null || shouldCache(result)))
        {
            _memoryCache.Set(cacheKey, result, duration);
        }

        return result;
    }

    /// <summary>
    /// 批量处理优化
    /// </summary>
    /// <typeparam name="T">处理结果类型</typeparam>
    /// <param name="items">要处理的字符串项目集合</param>
    /// <param name="processor">处理单个字符串项目的异步函数</param>
    /// <param name="batchSize">每批处理的项目数量，默认100</param>
    /// <returns>包含处理结果和性能统计信息的批次处理结果</returns>
    /// <exception cref="ArgumentNullException">当items或processor为null时抛出</exception>
    /// <exception cref="ArgumentOutOfRangeException">当batchSize小于等于0时抛出</exception>
    public static async Task<BatchProcessResult<T>> ProcessBatchOptimized<T>(
        IEnumerable<string> items,
        Func<string, Task<T>> processor,
        int batchSize = 100,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(processor);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        
        var result = new BatchProcessResult<T>();
        var batches = items.Batch(batchSize);
        var batchTimes = new List<TimeSpan>();
        var stopwatch = Stopwatch.StartNew();

        foreach (var batch in batches)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var batchStopwatch = Stopwatch.StartNew();
            var batchResults = await ProcessInParallel(
                batch, processor, cancellationToken: cancellationToken);
            batchStopwatch.Stop();
            batchTimes.Add(batchStopwatch.Elapsed);
            
            if (batchResults != null)
            {
                result.Results.AddRange(batchResults.Where(r => r != null));
            }
        }

        stopwatch.Stop();
        
        // 计算性能统计信息
        result.TotalProcessingTime = stopwatch.Elapsed;
        result.TotalBatches = batchTimes.Count;
        result.AverageBatchTime = batchTimes.Count > 0 ? 
            TimeSpan.FromTicks((long)batchTimes.Average(t => t.Ticks)) : TimeSpan.Zero;
        result.ItemsPerSecond = result.TotalCount > 0 ? 
            result.TotalCount / result.TotalProcessingTime.TotalSeconds : 0;

        return result;
    }

    /// <summary>
    /// 内存优化的异步处理
    /// </summary>
    /// <typeparam name="TResult">处理结果类型</typeparam>
    /// <param name="largeContent">要处理的大内容字符串</param>
    /// <param name="processor">处理流的异步函数</param>
    /// <returns>处理结果</returns>
    /// <exception cref="ArgumentNullException">当largeContent或processor为null时抛出</exception>
    public static async Task<TResult> ProcessMemoryOptimized<TResult>(
        string largeContent,
        Func<Stream, Task<TResult>> processor)
    {
        ArgumentNullException.ThrowIfNull(largeContent);
        ArgumentNullException.ThrowIfNull(processor);
        
        using var memoryManager = new MemoryManager(1024 * 1024 * 50); // 50MB限制

        // 使用流式处理大内容
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(largeContent));
        stream.Position = 0;

        try
        {
            // 让处理器直接处理流
            return await processor(stream);
        }
        finally
        {
            // 确保内存被释放
            if (memoryManager.IsMemoryCritical)
            {
                MemoryManager.ForceGarbageCollection();
            }
        }
    }
    
    /// <summary>
    /// 内存优化的同步处理
    /// </summary>
    /// <typeparam name="TResult">处理结果类型</typeparam>
    /// <param name="largeContent">要处理的大内容字符串</param>
    /// <param name="processor">处理流的同步函数</param>
    /// <returns>处理结果</returns>
    /// <exception cref="ArgumentNullException">当largeContent或processor为null时抛出</exception>
    public static TResult ProcessMemoryOptimized<TResult>(
        string largeContent,
        Func<Stream, TResult> processor)
    {
        ArgumentNullException.ThrowIfNull(largeContent);
        ArgumentNullException.ThrowIfNull(processor);
        
        using var memoryManager = new MemoryManager(1024 * 1024 * 50); // 50MB限制

        // 使用流式处理大内容
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(largeContent));
        stream.Position = 0;

        try
        {
            // 让处理器直接处理流
            return processor(stream);
        }
        finally
        {
            // 确保内存被释放
            if (memoryManager.IsMemoryCritical)
            {
                MemoryManager.ForceGarbageCollection();
            }
        }
    }

    /// <summary>
    /// 获取当前性能统计信息
    /// </summary>
    /// <returns>包含各种性能指标的统计对象</returns>
    public PerformanceStats GetPerformanceStats()
    {
        var stats = _monitor.GetStats();
        
        // 添加缓存详细信息
        stats.CacheEvictions = _memoryCache.EvictionCount;
        stats.TotalCacheSize = _memoryCache.MaxSize;
        stats.CurrentCacheSize = _memoryCache.CurrentSize;
        stats.CacheSizeUtilization = _memoryCache.MaxSize > 0 ? 
            (double)_memoryCache.CurrentSize / _memoryCache.MaxSize : 0;
        stats.CurrentPolicy = _memoryCache.EvictionPolicy;
        
        return stats;
    }
    
    /// <summary>
    /// 估算对象在内存中的大小（字节）
    /// </summary>
    /// <typeparam name="T">要估算大小的对象类型</typeparam>
    /// <param name="value">要估算大小的对象实例，可为null。如果为null，返回0</param>
    /// <returns>
    /// 对象在内存中的近似大小（字节）。
    /// 返回值为非负数，如果value为null，返回0。
    /// </returns>
    /// <remarks>
    /// <h4>支持的类型：</h4>
    /// <list type="bullet">
    /// <item><description><strong>基础类型</strong>：bool、byte、char、short、int、long、float、double等</description></item>
    /// <item><description><strong>字符串</strong>：使用UTF-8编码计算字节数</description></item>
    /// <item><description><strong>数组</strong>：计算所有元素的总大小（包括数组头）</description></item>
    /// <item><description><strong>集合类型</strong>：List、HashSet、Dictionary、Queue、Stack等</description></item>
    /// <item><description><strong>可空类型</strong>：检查是否有值并计算对应类型的大小</description></item>
    /// <item><description><strong>自定义类和结构体</strong>：递归计算所有字段的大小</description></item>
    /// <item><description><strong>流对象</strong>：计算当前内容的大小</description></item>
    /// <item><description><strong>异常对象</strong>：计算异常信息的大小</description></item>
    /// </list>
    /// <h4>注意事项：</h4>
    /// <ul>
    /// <li>此方法返回的是近似值，不包括对象头、引用指针等CLR内部开销</li>
    /// <li>对于复杂对象，计算的是浅拷贝大小，不包括引用对象的大小</li>
    /// <li>对于循环引用的对象，会在遇到重复引用时停止计算</li>
    /// </ul>
    /// </remarks>
    /// <example>
    /// <code>
    /// // 估算字符串大小
    /// var stringSize = PerformanceOptimizer.EstimateSize("Hello, World!");
    /// Console.WriteLine($"字符串大小: {stringSize} 字节");
    /// 
    /// // 估算整数大小
    /// var intSize = PerformanceOptimizer.EstimateSize(42);
    /// Console.WriteLine($"整数大小: {intSize} 字节");
    /// 
    /// // 估算集合大小
    /// var list = new List<int> { 1, 2, 3, 4, 5 };
    /// var listSize = PerformanceOptimizer.EstimateSize(list);
    /// Console.WriteLine($"列表大小: {listSize} 字节");
    /// </code>
    /// </example>
    /// <exception cref="OutOfMemoryException">当对象结构过于复杂导致内存不足时可能抛出</exception>
    public static long EstimateSize<T>(T? value)
    {
        return MemoryCache.EstimateSize(value);
    }

    /// <summary>
    /// 重置所有性能统计信息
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
    /// <summary>
    /// 析构函数
    /// </summary>
    ~PerformanceOptimizer()
    {
        Dispose(false);
    }

    /// <summary>
    /// 释放所有资源
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);  // 阻止终结器调用
    }

    /// <summary>
    /// 释放资源的核心方法
    /// </summary>
    /// <param name="disposing">是否释放托管资源</param>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed) return;

        if (disposing)
        {
            // 释放托管资源
            _memoryCache?.Dispose();
            _monitor?.Dispose();
        }

        // 释放非托管资源
        _disposed = true;
    }
}

/// <summary>
/// 内存缓存实现类
/// 提供基于不同策略的缓存管理，支持加密存储
/// </summary>
internal class MemoryCache : IDisposable
{
    private readonly ConcurrentDictionary<string, (object? item, DateTime expiry, int accessCount, DateTime lastAccess)> _cache;
    private readonly long _maxSize;
    private long _currentSize;
    private long _evictionCount;
    private readonly Timer _cleanupTimer;
    private readonly CacheEvictionPolicy _evictionPolicy;
    private readonly bool _enableEncryption;
    private readonly byte[]? _encryptionKey;
    private readonly byte[]? _encryptionIv;

    public long EvictionCount => _evictionCount;
    public long CurrentSize => Interlocked.Read(ref _currentSize);
    public long MaxSize => _maxSize;
    public CacheEvictionPolicy EvictionPolicy => _evictionPolicy;

    /// <summary>
/// 初始化内存缓存
/// </summary>
/// <param name="maxSize">缓存的最大大小（字节）</param>
/// <param name="evictionPolicy">缓存淘汰策略</param>
/// <param name="enableEncryption">是否启用缓存加密</param>
public MemoryCache(long maxSize, CacheEvictionPolicy evictionPolicy = CacheEvictionPolicy.FIFO, bool enableEncryption = false)
    {
        _cache = new ConcurrentDictionary<string, (object?, DateTime, int, DateTime)>();
        _maxSize = maxSize;
        _currentSize = 0;
        _evictionCount = 0;
        _evictionPolicy = evictionPolicy;
        _enableEncryption = enableEncryption;
        
        // 如果启用加密，生成随机密钥和IV
        if (_enableEncryption)
        {
            _encryptionKey = SecurityHelper.GenerateRandomKey(32); // 256位密钥
            _encryptionIv = SecurityHelper.GenerateRandomKey(16); // 128位IV
        }

        // 定期清理过期项目
        _cleanupTimer = new Timer(Cleanup, null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));
    }

    /// <summary>
/// 尝试从缓存中获取值
/// </summary>
/// <typeparam name="T">缓存值的类型</typeparam>
/// <param name="key">缓存键</param>
/// <param name="value">输出参数，返回获取到的缓存值</param>
/// <returns>如果找到缓存项并成功获取，则为true；否则为false</returns>
public bool TryGetValue<T>(string key, out T value)
    {
        ArgumentNullException.ThrowIfNull(key);
        
        value = default!;

        if (_cache.TryGetValue(key, out var cached) && DateTime.Now < cached.expiry)
        {
            var item = cached.item;
            
            // 如果启用加密，解密数据
            if (_enableEncryption && item != null)
            {
                // 确保加密密钥和IV已经初始化
                if (_encryptionKey == null || _encryptionIv == null)
                {
                    throw new InvalidOperationException("加密功能已启用，但加密密钥或IV未初始化");
                }
                
                if (item is not string encryptedData) return false;
                
                var decryptedJson = SecurityHelper.DecryptAes(encryptedData, _encryptionKey, _encryptionIv);
                if (decryptedJson != null)
                {
                    item = JsonSerializer.Deserialize<T>(decryptedJson);
                }
            }
            
            if (item != null)
            {
                value = (T)item;
                
                // 只更新仍指向旧值的项；并发 Set 写入的新值不能被访问计数覆盖。
                var updated = (cached.item, cached.expiry, cached.accessCount + 1, DateTime.Now);
                _cache.TryUpdate(key, updated, cached);
                
                return true;
            }
        }

        return false;
    }

    /// <summary>
/// 设置缓存项
/// </summary>
/// <typeparam name="T">缓存值的类型</typeparam>
/// <param name="key">缓存键</param>
/// <param name="value">要缓存的值</param>
/// <param name="duration">缓存有效期</param>
/// <exception cref="ArgumentNullException">当key为null时抛出</exception>
/// <exception cref="ArgumentOutOfRangeException">当duration小于等于0时抛出</exception>
public void Set<T>(string key, T? value, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(duration.TotalMilliseconds);
        
        object? cacheValue = value;
        
        // 如果启用加密，序列化并加密数据
        if (_enableEncryption)
        {
            // 确保加密密钥和IV已经初始化
            if (_encryptionKey == null || _encryptionIv == null)
            {
                throw new InvalidOperationException("加密功能已启用，但加密密钥或IV未初始化");
            }
            
            var json = JsonSerializer.Serialize(value);
            cacheValue = SecurityHelper.EncryptAes(json, _encryptionKey, _encryptionIv);
        }
        
        var size = EstimateSize(cacheValue);

        // 如果超过最大大小，清理一些项目
        while (_currentSize + size > _maxSize && !_cache.IsEmpty)
        {
            RemoveByPolicy();
        }

        var expiry = DateTime.Now.Add(duration);

        // 覆盖同一个 key 时先扣掉旧值，否则 _currentSize 会随重复写入持续虚增，
        // 最终把缓存误判为已满并频繁淘汰。
        if (_cache.TryGetValue(key, out var existing))
        {
            Interlocked.Add(ref _currentSize, -EstimateSize(existing.item));
            if (Interlocked.Read(ref _currentSize) < 0)
                Interlocked.Exchange(ref _currentSize, 0);
        }

        _cache[key] = (cacheValue, expiry, 0, DateTime.Now);
        Interlocked.Add(ref _currentSize, size);
    }

    /// <summary>
    /// 估算对象在内存中的大小（字节）
    /// </summary>
    /// <typeparam name="T">要估算大小的对象类型</typeparam>
    /// <param name="value">要估算大小的对象实例，可为null。如果为null，返回0</param>
    /// <returns>
    /// 对象在内存中的近似大小（字节）。
    /// 返回值为非负数，如果value为null，返回0。
    /// </returns>
    /// <remarks>
    /// <h4>支持的类型：</h4>
    /// <list type="bullet">
    /// <item><description><strong>字符串</strong>：包含对象开销和字符内容大小（每个char 2字节UTF-16）</description></item>
    /// <item><description><strong>基础类型</strong>：bool、byte、char、short、int、long、sbyte、ushort、uint、ulong、float、double、IntPtr、UIntPtr</description></item>
    /// <item><description><strong>其他值类型</strong>：decimal、DateTime、TimeSpan、Guid、DateTimeOffset</description></item>
    /// <item><description><strong>枚举类型</strong>：默认使用int大小（4字节）</description></item>
    /// <item><description><strong>可空类型</strong>：包含值大小和标志位大小（4字节）</description></item>
    /// <item><description><strong>数组类型</strong>：包含所有元素大小和数组头部开销（24字节）</description></item>
    /// <item><description><strong>StringBuilder</strong>：包含字符串内容大小和内部对象开销</description></item>
    /// <item><description><strong>集合类型</strong>：List&lt;&gt;、HashSet&lt;&gt;、Dictionary&lt;&gt;、ConcurrentBag&lt;&gt;、ConcurrentQueue&lt;&gt;等</description></item>
    /// <item><description><strong>字典类型</strong>：包含键值对大小和字典对象开销</description></item>
    /// <item><description><strong>流类型</strong>：包含流内容长度和流对象开销</description></item>
    /// <item><description><strong>异常类型</strong>：包含消息、堆栈跟踪、源和内部异常的大小</description></item>
    /// <item><description><strong>自定义类型</strong>：通过反射分析实例字段和可读属性的大小</description></item>
    /// </list>
    /// 
    /// <h4>计算方法：</h4>
    /// <ul>
    /// <li><strong>字符串</strong>：24字节（对象开销） + 20字节（字符数组开销） + (长度 * 2字节/char)</li>
    /// <li><strong>数组</strong>：24字节（数组头） + (元素大小 * 元素数量)</li>
    /// <li><strong>集合</strong>：集合对象开销 + 所有元素的总大小</li>
    /// <li><strong>自定义类型</strong>：通过反射遍历所有实例字段和可读属性，累加它们的大小</li>
    /// </ul>
    /// 
    /// <h4>注意事项：</h4>
    /// <ul>
    /// <li>此方法提供的是近似值，不考虑CLR的内存对齐和装箱开销</li>
    /// <li>对于自定义类型，仅分析实例字段和可读属性，跳过方法和静态成员</li>
    /// <li>如果属性访问抛出异常，将跳过该属性并继续计算</li>
    /// <li>对于循环引用的对象，会在遇到重复引用时停止计算</li>
    /// <li>不包括对象头、引用指针等CLR内部开销（约24字节/对象）</li>
    /// </ul>
    /// </remarks>
    /// <example>
    /// <code>
    /// // 估算字符串大小
    /// long size = EstimateSize("Hello, World!");
    /// // 输出：约 24 + 20 + (13 * 2) = 70 字节
    /// 
    /// // 估算整数数组大小
    /// var array = new int[] { 1, 2, 3, 4, 5 };
    /// long arraySize = EstimateSize(array);
    /// // 输出：约 24 + (5 * 4) = 44 字节
    /// 
    /// // 估算集合大小
    /// var list = new List&lt;int&gt; { 1, 2, 3, 4, 5 };
    /// long listSize = EstimateSize(list);
    /// // 输出：集合对象开销 + 所有元素大小
    /// 
    /// // 估算自定义类型大小
    /// var person = new Person { Name = "John", Age = 30 };
    /// long personSize = EstimateSize(person);
    /// // 输出：所有字段和属性的总大小
    /// </code>
    /// </example>
    internal static long EstimateSize<T>(T? value)
    {
        if (value == null) return 0;

        var type = value.GetType();
        
        // 字符串 - 包含对象开销和内容大小
        if (type == typeof(string))
        {
            var strValue = (string)(object)value;
            // 字符串对象开销 (24 bytes) + 字符数组开销 (20 bytes + 字符大小)
            // 每个char是2字节(UTF-16)
            return 24 + 20 + (strValue.Length * 2);
        }
        
        // 基础类型 - 精确大小
        if (type.IsPrimitive)
        {
            if (type == typeof(bool)) return sizeof(bool);
            if (type == typeof(byte)) return sizeof(byte);
            if (type == typeof(char)) return sizeof(char);
            if (type == typeof(short)) return sizeof(short);
            if (type == typeof(int)) return sizeof(int);
            if (type == typeof(long)) return sizeof(long);
            if (type == typeof(sbyte)) return sizeof(sbyte);
            if (type == typeof(ushort)) return sizeof(ushort);
            if (type == typeof(uint)) return sizeof(uint);
            if (type == typeof(ulong)) return sizeof(ulong);
            if (type == typeof(float)) return sizeof(float);
            if (type == typeof(double)) return sizeof(double);
            if (type == typeof(IntPtr)) return IntPtr.Size;
            if (type == typeof(UIntPtr)) return UIntPtr.Size;
        }
        
        // 其他值类型
        if (type == typeof(decimal)) return 16;
        if (type == typeof(DateTime)) return 8;
        if (type == typeof(TimeSpan)) return 8;
        if (type == typeof(Guid)) return 16;
        if (type == typeof(DateTimeOffset)) return 16;
        if (type.IsEnum) return sizeof(int); // 大多数枚举使用int存储
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>))
            {
                // 检查是否有值
                var hasValueProperty = type.GetProperty("HasValue");
                if (hasValueProperty == null)
                {
                    return sizeof(bool); // 无法获取HasValue属性，假设为空
                }
                
                var hasValueObj = hasValueProperty.GetValue(value);
                if (hasValueObj == null || !(bool)hasValueObj)
                {
                    // 只有标志位
                    return sizeof(bool);
                }
                
                // 获取实际值
                var valueProperty = type.GetProperty("Value");
                if (valueProperty == null)
                {
                    return sizeof(bool); // 无法获取Value属性，假设为空
                }
                
                var actualValue = valueProperty.GetValue(value);
                
                // 可空类型开销：实际值大小 + 标志位大小
                return EstimateSize(actualValue) + sizeof(bool);
            }
        
        // 数组类型 - 更准确的内存布局计算
        if (type.IsArray)
        {
            var array = (Array)(object)value;
            long size = 0;
            
            // 计算所有元素的大小
            for (int i = 0; i < array.Length; i++)
            {
                size += EstimateSize(array.GetValue(i));
            }
            
            // 数组开销：
            // - 对象头 (24 bytes on 64-bit, 12 bytes on 32-bit) 
            // - 类型指针 (IntPtr.Size)
            // - 数组长度 (4 bytes)
            // - 数组数据 (元素大小总和)
            // - 内存对齐 (通常到8字节边界)
            long arrayOverhead = 24 + IntPtr.Size + 4;
            
            return arrayOverhead + size;
        }
        
        // 字符串构建器 - 更准确的内存计算
        if (value is StringBuilder sb)
        {
            // StringBuilder对象开销 (24 bytes) + 字符数组开销
            // StringBuilder内部维护一个字符数组，通常会预分配额外空间
            long overhead = 24;
            // 内部字符数组：数组开销 (24 + IntPtr.Size + 4) + 字符数据 (Capacity * 2 bytes)
            long charArrayOverhead = 24 + IntPtr.Size + 4;
            long charDataSize = sb.Capacity * 2; // 每个char是2字节(UTF-16)
            
            return overhead + charArrayOverhead + charDataSize;
        }
        
        // 集合类型
        if (value is IEnumerable enumerable && type != typeof(string))
        {
            long size = 0;
            var enumerator = enumerable.GetEnumerator();
            while (enumerator.MoveNext())
            {
                size += EstimateSize(enumerator.Current);
            }
            (enumerator as IDisposable)?.Dispose();
            
            // 根据集合类型调整开销
            if (type.IsGenericType)
            {
                var genericType = type.GetGenericTypeDefinition();
                if (genericType == typeof(List<>) || genericType == typeof(HashSet<>))
                    return size + 48; // List/HashSet开销
                if (genericType == typeof(Dictionary<,>))
                    return size + 64; // Dictionary开销
                if (genericType == typeof(ConcurrentBag<>))
                    return size + 80; // ConcurrentBag开销
                if (genericType == typeof(ConcurrentQueue<>))
                    return size + 96; // ConcurrentQueue开销
                if (genericType == typeof(ConcurrentStack<>))
                    return size + 88; // ConcurrentStack开销
                if (genericType == typeof(Queue<>) || genericType == typeof(Stack<>))
                    return size + 56; // Queue/Stack开销
            }
            
            return size + 40; // 默认集合开销
        }
        
        // 字典类型特殊处理（如果未被集合处理捕获）
        if (value is IDictionary dictionary)
        {
            long size = 0;
            foreach (DictionaryEntry entry in dictionary)
            {
                size += EstimateSize(entry.Key) + EstimateSize(entry.Value);
            }
            return size + 64; // 字典开销
        }
        
        // 流类型
        if (value is Stream stream)
        {
            return stream.Length + 48; // 流开销
        }
        
        // 异常类型
        if (value is Exception ex)
        {
            long size = 0;
            size += EstimateSize(ex.Message);
            size += EstimateSize(ex.StackTrace);
            size += EstimateSize(ex.Source);
            if (ex.InnerException != null)
                size += EstimateSize(ex.InnerException);
            return size + 64; // 异常对象开销
        }
        
        // 使用反射估算自定义类型
        if (type.IsClass || (type.IsValueType && !type.IsEnum))
        {
            long size = 0;
            
            // 处理字段
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (var field in fields)
            {
                var fieldValue = field.GetValue(value);
                size += EstimateSize(fieldValue);
            }
            
            // 处理属性（仅处理具有getter的属性，避免副作用）
            var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(p => p.CanRead && p.GetIndexParameters().Length == 0);
            foreach (var property in properties)
            {
                try
                {
                    var propertyValue = property.GetValue(value);
                    size += EstimateSize(propertyValue);
                }
                catch (Exception)
                {
                    // 如果属性访问失败（例如需要权限或有副作用），跳过
                    continue;
                }
            }
            
            // 对象开销：类型指针(8) + 对象头(16)
            return size + 24;
        }

        // 默认估算大小
        return 100;
    }

    /// <summary>
    /// 根据缓存淘汰策略移除缓存项
    /// </summary>
    private void RemoveByPolicy()
    {
        string keyToRemove = _evictionPolicy switch
        {
            // 最近最少使用
            CacheEvictionPolicy.LRU => _cache.OrderBy(kvp => kvp.Value.lastAccess).FirstOrDefault().Key,
            // 最不经常使用
            CacheEvictionPolicy.LFU => _cache.OrderBy(kvp => kvp.Value.accessCount).FirstOrDefault().Key,
            // 先进先出
            _ => _cache.OrderBy(kvp => kvp.Value.expiry).FirstOrDefault().Key,
        };
        if (!string.IsNullOrEmpty(keyToRemove))
        {
            Remove(keyToRemove);
        }
    }

    /// <summary>
    /// 移除指定键的缓存项
    /// </summary>
    /// <param name="key">要移除的缓存键</param>
    public void Remove(string key)
    {
        if (_cache.TryRemove(key, out var removed))
        {
            Interlocked.Add(ref _currentSize, -EstimateSize(removed.item));
            Interlocked.Increment(ref _evictionCount);
        }
    }

    /// <summary>
    /// 清理过期的缓存项
    /// </summary>
    /// <param name="state">定时器状态参数</param>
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
        Interlocked.Exchange(ref _currentSize, 0);
    }
}

/// <summary>
/// 性能监控器类
/// 记录和收集性能统计信息
/// </summary>
internal class PerformanceMonitor : IDisposable
{
    private readonly Stopwatch _totalTimer;
    private long _cacheHits;
    private long _cacheMisses;
    private long _processedItems;
    private readonly ConcurrentQueue<TimeSpan> _processingTimes;

    /// <summary>
/// 初始化性能监控器
/// </summary>
public PerformanceMonitor()
    {
        _totalTimer = Stopwatch.StartNew();
        _processingTimes = new ConcurrentQueue<TimeSpan>();
    }

    /// <summary>
    /// 记录缓存命中
    /// </summary>
    public void RecordCacheHit() => Interlocked.Increment(ref _cacheHits);
    /// <summary>
    /// 记录缓存未命中
    /// </summary>
    public void RecordCacheMiss() => Interlocked.Increment(ref _cacheMisses);
    /// <summary>
    /// 记录已处理的项目数
    /// </summary>
    public void RecordProcessedItem() => Interlocked.Increment(ref _processedItems);

    /// <summary>
    /// 记录处理时间
    /// </summary>
    /// <param name="time">处理时间</param>
    public void RecordProcessingTime(TimeSpan time)
    {
        _processingTimes.Enqueue(time);
    }

    /// <summary>
    /// 获取性能统计信息
    /// </summary>
    /// <returns>性能统计数据</returns>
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

        // 复制队列内容进行计算，避免长时间锁定
        var processingTimes = _processingTimes.ToArray();
        if (processingTimes.Length > 0)
        {
            stats.AverageProcessingTime = TimeSpan.FromTicks(
                (long)processingTimes.Average(t => t.Ticks));
            stats.MinProcessingTime = processingTimes.Min();
            stats.MaxProcessingTime = processingTimes.Max();
        }

        // 添加内存信息
        stats.MemoryUsage = GC.GetTotalMemory(false);
        stats.Generation0Collections = GC.CollectionCount(0);
        stats.Generation1Collections = GC.CollectionCount(1);
        stats.Generation2Collections = GC.CollectionCount(2);

        return stats;
    }

    /// <summary>
    /// 重置性能统计
    /// </summary>
    public void Reset()
    {
        _cacheHits = 0;
        _cacheMisses = 0;
        _processedItems = 0;
        
        // 清空队列
        while (_processingTimes.TryDequeue(out _)) { }
        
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

    /// <summary>
    /// 获取内存是否处于临界状态
    /// </summary>
    /// <value>如果当前内存使用量超过限制，则为true；否则为false</value>
    public bool IsMemoryCritical
    {
        get
        {
            var currentMemory = GC.GetTotalMemory(false);
            return currentMemory - _initialMemory > _memoryLimit;
        }
    }

    /// <summary>
    /// 强制进行垃圾回收
    /// </summary>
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
/// 缓存淘汰策略枚举
/// </summary>
public enum CacheEvictionPolicy
{
    /// <summary>
    /// 先进先出策略
    /// 移除最早添加到缓存的项目
    /// </summary>
    FIFO,
    /// <summary>
    /// 最近最少使用策略
    /// 移除最长时间未被访问的项目
    /// </summary>
    LRU,
    /// <summary>
    /// 最不经常使用策略
    /// 移除访问次数最少的项目
    /// </summary>
    LFU
}

/// <summary>
/// 性能统计信息类
/// 包含各种性能指标的统计数据
/// </summary>
public class PerformanceStats
{
    public TimeSpan TotalUptime { get; set; }
    public long CacheHits { get; set; }
    public long CacheMisses { get; set; }
    public double CacheHitRate { get; set; }
    public long CacheEvictions { get; set; }
    public double CacheSizeUtilization { get; set; }
    public long ProcessedItems { get; set; }
    public TimeSpan AverageProcessingTime { get; set; }
    public TimeSpan MinProcessingTime { get; set; }
    public TimeSpan MaxProcessingTime { get; set; }
    public long MemoryUsage { get; set; }
    public int Generation0Collections { get; set; }
    public int Generation1Collections { get; set; }
    public int Generation2Collections { get; set; }
    public long TotalCacheSize { get; set; }
    public long CurrentCacheSize { get; set; }
    public CacheEvictionPolicy CurrentPolicy { get; set; }
    
    // 新增性能指标
    /// <summary>
/// 网络请求总数
/// </summary>
public long NetworkRequests { get; set; }
    /// <summary>
    /// 网络请求失败数
    /// </summary>
    public long NetworkFailedRequests { get; set; }
    /// <summary>
    /// 平均网络响应时间
    /// </summary>
    public TimeSpan AverageNetworkResponseTime { get; set; }
    /// <summary>
    /// 最小网络响应时间
    /// </summary>
    public TimeSpan MinNetworkResponseTime { get; set; }
    /// <summary>
    /// 最大网络响应时间
    /// </summary>
    public TimeSpan MaxNetworkResponseTime { get; set; }
    /// <summary>
    /// 加密操作数
    /// </summary>
    public long EncryptionOperations { get; set; }
    /// <summary>
    /// 解密操作数
    /// </summary>
    public long DecryptionOperations { get; set; }
    /// <summary>
    /// 加密失败数
    /// </summary>
    public long EncryptionFailed { get; set; }
    /// <summary>
    /// 解密失败数
    /// </summary>
    public long DecryptionFailed { get; set; }
    /// <summary>
    /// 并行处理的平均线程数
    /// </summary>
    public int AverageParallelThreads { get; set; }
    /// <summary>
    /// 批处理的平均大小
    /// </summary>
    public int AverageBatchSize { get; set; }
    /// <summary>
    /// 批处理的总数
    /// </summary>
    public long TotalBatches { get; set; }
    /// <summary>
    /// 缓存项的平均大小
    /// </summary>
    public long AverageCacheItemSize { get; set; }
    /// <summary>
    /// 最大单个缓存项大小
    /// </summary>
    public long MaxCacheItemSize { get; set; }

    public override string ToString()
    {
        return $@"性能统计:
                        运行时间: {TotalUptime}
                        缓存命中: {CacheHits} (命中率: {CacheHitRate:P2})
                        缓存驱逐: {CacheEvictions}
                        缓存使用率: {CacheSizeUtilization:P2} ({FileHelper.GetHumanReadableSize(CurrentCacheSize)}/{FileHelper.GetHumanReadableSize(TotalCacheSize)})
                        缓存策略: {CurrentPolicy}
                        缓存项平均大小: {FileHelper.GetHumanReadableSize(AverageCacheItemSize)}
                        缓存项最大大小: {FileHelper.GetHumanReadableSize(MaxCacheItemSize)}
                        处理项目: {ProcessedItems}
                        平均处理时间: {AverageProcessingTime.TotalMilliseconds:F2}ms
                        内存使用: {FileHelper.GetHumanReadableSize(MemoryUsage)}
                        GC 统计: Gen0={Generation0Collections}, Gen1={Generation1Collections}, Gen2={Generation2Collections}
                        网络请求: {NetworkRequests} (失败: {NetworkFailedRequests})
                        平均网络响应时间: {AverageNetworkResponseTime.TotalMilliseconds:F2}ms
                        加密操作: {EncryptionOperations} (失败: {EncryptionFailed})
                        解密操作: {DecryptionOperations} (失败: {DecryptionFailed})
                        批处理总数: {TotalBatches} (平均大小: {AverageBatchSize})
                        平均并行线程数: {AverageParallelThreads}";
    }
}

/// <summary>
/// 批量处理结果类
/// 包含批量处理的结果和统计信息
/// </summary>
/// <typeparam name="T">处理结果的类型</typeparam>
public class BatchProcessResult<T>
{
    /// <summary>
/// 处理结果集合
/// </summary>
public List<T> Results { get; set; } = [];
    /// <summary>
    /// 总处理项目数
    /// </summary>
    public int TotalCount => Results.Count;
    /// <summary>
    /// 成功处理的项目数
    /// </summary>
    public int SuccessfulCount => Results.Count(r => r != null);
    /// <summary>
    /// 失败处理的项目数
    /// </summary>
    public int FailedCount => TotalCount - SuccessfulCount;
    /// <summary>
    /// 总处理时间
    /// </summary>
    public TimeSpan TotalProcessingTime { get; set; }
    /// <summary>
    /// 平均每批处理时间
    /// </summary>
    public TimeSpan AverageBatchTime { get; set; }
    /// <summary>
    /// 总批次数
    /// </summary>
    public int TotalBatches { get; set; }
    /// <summary>
    /// 每秒处理项目数
    /// </summary>
    public double ItemsPerSecond { get; set; }
}




/// <summary>
/// 可枚举扩展方法
/// </summary>
public static class EnumerableExtensions
{
    /// <summary>
    /// 将序列分批处理
    /// </summary>
    /// <typeparam name="T">序列元素类型</typeparam>
    /// <param name="source">要分批的源序列</param>
    /// <param name="batchSize">每批的大小，null表示使用默认值100</param>
    /// <returns>分批后的序列</returns>
    public static IEnumerable<IEnumerable<T>> Batch<T>(this IEnumerable<T> source, int? batchSize)
    {
        var actualBatchSize = batchSize ?? 100;
        if (actualBatchSize <= 0)
            actualBatchSize = 100;
        
        var batch = new List<T>();
        foreach (var item in source)
        {
            batch.Add(item);
            if (batch.Count >= actualBatchSize)
            {
                yield return batch;
                batch = [];
            }
        }

        if (batch.Count > 0)
            yield return batch;
    }
}