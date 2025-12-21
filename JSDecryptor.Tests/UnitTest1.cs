using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json;
using JSDecryptor.Utils;
using Xunit;

namespace JSDecryptor.Tests;

public class PerformanceOptimizerTests
{
    [Fact]
    public async Task ProcessInParallel_ShouldProcessAllItems()
    {
        // Arrange
        var items = Enumerable.Range(1, 100).Select(i => i.ToString()).ToList();
        var processedItems = new ConcurrentBag<string>();

        // Act
        var results = await PerformanceOptimizer.ProcessInParallel(items, async item =>
        {
            await Task.Delay(1);
            processedItems.Add(item);
            return item;
        });

        // Assert
        Assert.Equal(items.Count, results.Count);
        Assert.Equal(items.Count, processedItems.Count);
        Assert.Equal(items.OrderBy(i => i), results.OrderBy(i => i));
    }

    [Fact]
    public async Task ProcessInParallelWithStats_ShouldReturnCorrectStats()
    {
        // Arrange
        var items = Enumerable.Range(1, 50).Select(i => i.ToString()).ToList();

        // Act
        var result = await PerformanceOptimizer.ProcessInParallelWithStats(items, async item =>
        {
            await Task.Delay(1);
            return item;
        });

        // Assert
        Assert.Equal(items.Count, result.Results.Count);
        Assert.True(result.TotalProcessingTime.TotalMilliseconds > 0);
        Assert.True(result.ItemsPerSecond > 0);
        Assert.True(result.DegreeOfParallelism > 0);
    }

    [Fact]
    public async Task ProcessWithCacheAsync_ShouldCacheResults()
    {
        // Arrange
        using var optimizer = new PerformanceOptimizer();
        var cacheKey = "test-key";
        var expectedResult = "test-result";
        var callCount = 0;

        // Act
        // First call - should execute the processor
        var result1 = await optimizer.ProcessWithCacheAsync(cacheKey, async () =>
        {
            callCount++;
            await Task.Delay(1);
            return expectedResult;
        }, TimeSpan.FromMinutes(5));

        // Second call - should return cached result
        var result2 = await optimizer.ProcessWithCacheAsync(cacheKey, async () =>
        {
            callCount++;
            await Task.Delay(1);
            return "different-result";
        }, TimeSpan.FromMinutes(5));

        // Assert
        Assert.Equal(expectedResult, result1);
        Assert.Equal(expectedResult, result2);
        Assert.Equal(1, callCount); // Processor should only be called once
    }

    [Fact]
    public async Task ProcessWithCacheAsync_ShouldInvalidateExpiredCache()
    {
        // Arrange
        using var optimizer = new PerformanceOptimizer();
        var cacheKey = "expiring-key";
        var expectedResult1 = "result-1";
        var expectedResult2 = "result-2";
        var callCount = 0;

        // Act
        // First call - cache the result
        var result1 = await optimizer.ProcessWithCacheAsync(cacheKey, async () =>
        {
            callCount++;
            await Task.Delay(1);
            return expectedResult1;
        }, TimeSpan.FromMilliseconds(100));

        // Wait for cache to expire
        await Task.Delay(150);

        // Second call - should execute processor again
        var result2 = await optimizer.ProcessWithCacheAsync(cacheKey, async () =>
        {
            callCount++;
            await Task.Delay(1);
            return expectedResult2;
        }, TimeSpan.FromMinutes(5));

        // Assert
        Assert.Equal(expectedResult1, result1);
        Assert.Equal(expectedResult2, result2);
        Assert.Equal(2, callCount); // Processor should be called twice
    }

    [Fact]
    public async Task ProcessBatchOptimized_ShouldProcessAllBatches()
    {
        // Arrange
        var items = Enumerable.Range(1, 250).Select(i => i.ToString()).ToList();
        const int batchSize = 100;
        var processedItems = new ConcurrentBag<string>();

        // Act
        var result = await PerformanceOptimizer.ProcessBatchOptimized(items, async item =>
        {
            await Task.Delay(1);
            processedItems.Add(item);
            return item;
        }, batchSize);

        // Assert
        Assert.Equal(items.Count, result.Results.Count);
        Assert.Equal(items.Count, processedItems.Count);
        Assert.Equal(3, result.TotalBatches); // 250 items / 100 batch size = 3 batches
        Assert.True(result.TotalProcessingTime.TotalMilliseconds > 0);
        Assert.True(result.ItemsPerSecond > 0);
    }

    [Fact]
    public async Task ProcessMemoryOptimized_ShouldProcessStream()
    {
        // Arrange
        var largeContent = new string('a', 1024 * 1024); // 1MB content

        // Act
        var result = await PerformanceOptimizer.ProcessMemoryOptimized(largeContent, async stream =>
        {
            using var reader = new StreamReader(stream);
            var content = await reader.ReadToEndAsync();
            return content.Length;
        });

        // Assert
        Assert.Equal(largeContent.Length, result);
    }

    [Fact]
    public void ProcessMemoryOptimized_Sync_ShouldProcessStream()
    {
        // Arrange
        var largeContent = new string('b', 512 * 1024); // 512KB content

        // Act
        var result = PerformanceOptimizer.ProcessMemoryOptimized(largeContent, stream =>
        {
            using var reader = new StreamReader(stream);
            var content = reader.ReadToEnd();
            return content.Length;
        });

        // Assert
        Assert.Equal(largeContent.Length, result);
    }

    [Fact]
    public void EstimateSize_ShouldReturnCorrectSizes()
    {
        // Arrange
        string testString = "Hello, World!";
        int testInt = 42;
        double testDouble = 3.14159;
        bool testBool = true;
        var testList = new List<int> { 1, 2, 3, 4, 5 };
        var testDict = new Dictionary<string, int> { { "a", 1 }, { "b", 2 } };
        var testNullableInt = (int?)null;
        var testNullableIntWithValue = (int?)42;

        // Act
        var stringSize = PerformanceOptimizer.EstimateSize(testString);
        var intSize = PerformanceOptimizer.EstimateSize(testInt);
        var doubleSize = PerformanceOptimizer.EstimateSize(testDouble);
        var boolSize = PerformanceOptimizer.EstimateSize(testBool);
        var listSize = PerformanceOptimizer.EstimateSize(testList);
        var dictSize = PerformanceOptimizer.EstimateSize(testDict);
        var nullSize = PerformanceOptimizer.EstimateSize<string>(null);
        var nullableNullSize = PerformanceOptimizer.EstimateSize(testNullableInt);
        var nullableValueSize = PerformanceOptimizer.EstimateSize(testNullableIntWithValue);

        // Assert
        Assert.True(stringSize > 0);
        Assert.Equal(sizeof(int), intSize);
        Assert.Equal(sizeof(double), doubleSize);
        Assert.Equal(sizeof(bool), boolSize);
        Assert.True(listSize > 0);
        Assert.True(dictSize > 0);
        Assert.Equal(0, nullSize);
        Assert.Equal(0, nullableNullSize); // null value returns 0
        Assert.True(nullableValueSize > sizeof(bool)); // Value + flag bit
    }

    [Fact]
    public void EstimateSize_ShouldHandleComplexTypes()
    {
        // Arrange
        var complexObject = new TestComplexType
        {
            Id = 1,
            Name = "Test Object",
            Values = [1, 2, 3],
            Metadata = new Dictionary<string, string> { { "key1", "value1" } },
            CreatedAt = DateTime.Now,
            IsActive = true
        };

        // Act
        var size = PerformanceOptimizer.EstimateSize(complexObject);

        // Assert
        Assert.True(size > 0);
        Assert.True(size > PerformanceOptimizer.EstimateSize(complexObject.Name));
    }

    [Fact]
    public void PerformanceOptimizer_WithDifferentCachePolicies_ShouldWork()
    {
        // Arrange
        var policies = new[] { CacheEvictionPolicy.FIFO, CacheEvictionPolicy.LRU, CacheEvictionPolicy.LFU };

        foreach (var policy in policies)
        {
            // Act & Assert
            using var optimizer = new PerformanceOptimizer(1024 * 1024, policy);
            Assert.NotNull(optimizer);
        }
    }

    [Fact]
    public async Task PerformanceOptimizer_ProcessWithCache_ShouldUpdateStats()
    {
        // Arrange
        using var optimizer = new PerformanceOptimizer();
        var cacheKey = "stats-key";

        // Act
        // First call - cache miss
        await optimizer.ProcessWithCacheAsync(cacheKey, async () =>
        {
            await Task.Delay(1);
            return "result";
        });

        // Second call - cache hit
        await optimizer.ProcessWithCacheAsync(cacheKey, async () =>
        {
            await Task.Delay(1);
            return "different-result";
        });

        var stats = optimizer.GetPerformanceStats();

        // Assert
        Assert.Equal(1, stats.CacheHits);
        Assert.Equal(1, stats.CacheMisses);
        Assert.Equal(0.5, stats.CacheHitRate);
    }

    [Fact]
    public void ResetStats_ShouldResetAllStats()
    {
        // Arrange
        using var optimizer = new PerformanceOptimizer();
        var statsBeforeReset = optimizer.GetPerformanceStats();

        // Act
        optimizer.ResetStats();
        var statsAfterReset = optimizer.GetPerformanceStats();

        // Assert
        Assert.Equal(0, statsAfterReset.CacheHits);
        Assert.Equal(0, statsAfterReset.CacheMisses);
        Assert.Equal(0, statsAfterReset.ProcessedItems);
    }

    [Fact]
    public void GetPerformanceStats_ShouldReturnValidMemoryInfo()
    {
        // Arrange
        using var optimizer = new PerformanceOptimizer();

        // Act
        var stats = optimizer.GetPerformanceStats();

        // Assert
        Assert.True(stats.MemoryUsage > 0);
        Assert.True(stats.TotalCacheSize > 0);
        Assert.True(stats.CurrentCacheSize >= 0);
    }

    private class TestComplexType
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public List<int> Values { get; set; }
        public Dictionary<string, string> Metadata { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsActive { get; set; }

        public TestComplexType()
        {
            Name = string.Empty;
            Values = [];
            Metadata = [];
        }
    }
}
