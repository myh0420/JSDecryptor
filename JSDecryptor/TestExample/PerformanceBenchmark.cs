using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;
using JSDecryptor.Utils;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace JSDecryptor.TestExample;

public class PerformanceBenchmark
{
    private PerformanceOptimizer _optimizer = null!;
    private List<string> _testData = null!;
    private const int TestDataSize = 10000;
    
    [GlobalSetup]
    public void Setup()
    {
        // Initialize the PerformanceOptimizer
        _optimizer = new PerformanceOptimizer();
        
        // Generate test data
        _testData = [];
        var random = new Random();
        for (int i = 0; i < TestDataSize; i++)
        {
            _testData.Add(Guid.NewGuid().ToString() + "-" + random.Next(1000000));
        }
    }
    
    [Benchmark]
    public async Task CachePerformanceTest()
    {
        // Test cache set and get operations
        
        // Set cache items
        for (int i = 0; i < 1000; i++)
        {
            await _optimizer.ProcessWithCacheAsync($"key-{i}", async () => {
                await Task.Delay(1); // Simulate processing
                return _testData[i % TestDataSize];
            }, TimeSpan.FromMinutes(5));
        }
        
        // Get cache items with some misses
        for (int i = 0; i < 1200; i++)
        {
            await _optimizer.ProcessWithCacheAsync($"key-{i}", async () => {
                await Task.Delay(1); // Simulate processing
                return _testData[i % TestDataSize];
            }, TimeSpan.FromMinutes(5));
        }
    }
    
    [Benchmark]
    public async Task MemoryEstimationTest()
    {
        // Test EstimateSize indirectly through cache operations
        foreach (var item in _testData.Take(1000))
        {
            // When we set items in cache, EstimateSize is called internally
            await _optimizer.ProcessWithCacheAsync($"memory-test-{item.GetHashCode()}", async () => {
                await Task.Delay(1); // Simulate processing
                return item;
            }, TimeSpan.FromMinutes(1));
        }
        
        // Test with complex object
        var complexObject = new {
            Id = 1,
            Name = "Test Object",
            Description = "This is a test description for memory estimation",
            Items = _testData.Take(10).ToList(),
            Numbers = Enumerable.Range(1, 100).ToArray(),
            Active = true,
            Value = 3.14159
        };
        
        await _optimizer.ProcessWithCacheAsync("complex-object-test", async () => {
            await Task.Delay(1); // Simulate processing
            return complexObject;
        }, TimeSpan.FromMinutes(1));
    }
    
    [Benchmark]
    public async Task ParallelProcessingTest()
    {
        // Test parallel processing capability
        var largeList = _testData.Take(5000).ToList();
        await PerformanceOptimizer.ProcessInParallel(largeList, async (item) =>
        {
            // Simulate some processing
            await Task.Delay(1);
            return item.ToUpperInvariant();
        });
    }
    
    [Benchmark]
    public void EncryptionDecryptionTest()
    {
        // Test AES encryption and decryption using SecurityHelper directly
        var testString = "This is a test string for encryption and decryption performance testing.";
        var key = new byte[32]; // 256-bit key
        var iv = new byte[16];  // 128-bit IV
        
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(key);
            rng.GetBytes(iv);
        }
        
        for (int i = 0; i < 100; i++)
        {
            var encrypted = SecurityHelper.EncryptAes(testString, key, iv);
            var decrypted = SecurityHelper.DecryptAes(encrypted, key, iv);
        }
    }
    
    [Benchmark]
    public async Task BatchProcessingTest()
    {
        // Test batch processing
        var items = _testData.Take(2000).ToList();
        await PerformanceOptimizer.ProcessBatchOptimized(items, async (item) =>
        {
            // Simulate processing
            await Task.Delay(5);
            return item.Length;
        }, 100);
    }
    
    [GlobalCleanup]
    public void Cleanup()
    {
        _optimizer.Dispose();
    }
    
    public static void RunBenchmarks()
    {
        Console.WriteLine("Running performance benchmarks...");
        Console.WriteLine("This may take several minutes to complete.");
        Console.WriteLine();
        
        // 固定写到程序目录，避免从系统盘启动时把基准产物写进 C 盘。
        var config = DefaultConfig.Instance.WithArtifactsPath(
            Path.Combine(AppContext.BaseDirectory, "BenchmarkDotNet.Artifacts"));

        var summary = BenchmarkRunner.Run<PerformanceBenchmark>(config);

        Console.WriteLine();
        Console.WriteLine("Benchmark completed.");
        Console.WriteLine($"Results saved in {config.ArtifactsPath}.");
    }
}