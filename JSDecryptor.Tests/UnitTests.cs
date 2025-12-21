using JSDecryptor.Utils;
using System.Text;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Xunit;
using System.Collections.Generic;
using System.Collections.Concurrent;

namespace JSDecryptor.Tests;

public class UnitTests
{
    [Fact]
    public async Task PerformanceOptimizer_ProcessWithCacheAsync_ShouldCacheResults()
    {
        // Arrange
        using var optimizer = new PerformanceOptimizer();
        var cacheKey = "test-key";
        var expectedResult = "test-result";
        var callCount = 0;

        // Act
        // First call - should execute the processor
        var result1 = await optimizer.ProcessWithCacheAsync(cacheKey, async () => {
            callCount++;
            await Task.Delay(1);
            return expectedResult;
        }, TimeSpan.FromMinutes(5));

        // Second call - should return cached result
        var result2 = await optimizer.ProcessWithCacheAsync(cacheKey, async () => {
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
    public void EstimateSize_String_ShouldReturnReasonableSize()
    {
        // Arrange
        var testString = "Hello, World!";
        var utf8Size = Encoding.UTF8.GetByteCount(testString);

        // Act
        var actualSize = PerformanceOptimizer.EstimateSize(testString);

        // Assert
        // 字符串对象的内存大小应该大于UTF-8字节数（因为包含对象头、长度字段等）
        Assert.True(actualSize > utf8Size, "字符串对象内存大小应该大于UTF-8字节数");
        Assert.True(actualSize < 100, "字符串对象内存大小应该在合理范围内");
    }

    [Fact]
    public void EstimateSize_Integer_ShouldReturnCorrectSize()
    {
        // Arrange
        var testInt = 42;
        var expectedSize = sizeof(int);

        // Act
        var actualSize = PerformanceOptimizer.EstimateSize(testInt);

        // Assert
        Assert.Equal(expectedSize, actualSize);
    }

    [Fact]
    public void EstimateSize_Dictionary_ShouldReturnCorrectSize()
    {
        // Arrange
        var testDict = new Dictionary<string, int>
        {
            { "key1", 1 },
            { "key2", 2 },
            { "key3", 3 }
        };

        // Act
        var actualSize = PerformanceOptimizer.EstimateSize(testDict);

        // Assert
        Assert.True(actualSize > 0); // Just verify it returns a positive size
    }

    [Fact]
    public async Task ProcessInParallel_ShouldProcessAllItems()
    {
        // Arrange
        var items = new List<string> { "item1", "item2", "item3", "item4", "item5" };
        var results = new ConcurrentBag<string>();

        // Act
        await PerformanceOptimizer.ProcessInParallel(items, async (item) => {
            await Task.Delay(1);
            var result = item.ToUpper();
            results.Add(result);
            return result;
        });

        // Assert
        Assert.Equal(items.Count, results.Count);
        foreach (var item in items)
        {
            Assert.Contains(item.ToUpper(), results);
        }
    }

    [Fact]
    public void SecurityHelper_EncryptAes_ShouldDecryptCorrectly()
    {
        // Arrange
        var original = "Hello, Secure World!";
        var key = SecurityHelper.GenerateRandomKey(32); // 256-bit key
        var iv = SecurityHelper.GenerateRandomKey(16); // 128-bit IV

        // Act
        var encrypted = SecurityHelper.EncryptAes(original, key, iv);
        var decrypted = SecurityHelper.DecryptAes(encrypted, key, iv);

        // Assert
        Assert.NotEmpty(encrypted);
        Assert.Equal(original, decrypted);
    }

    [Fact]
    public async Task ProcessBatchOptimized_ShouldProcessAllBatches()
    {
        // Arrange
        var items = new List<string>();
        for (int i = 0; i < 100; i++)
        {
            items.Add($"item-{i}");
        }

        // Act
        var result = await PerformanceOptimizer.ProcessBatchOptimized(items, async (item) => {
            await Task.Delay(1);
            return item.ToUpper();
        }, 10);

        // Assert
        Assert.Equal(items.Count, result.TotalCount);
        Assert.Equal(items.Count, result.Results.Count);
        Assert.Equal(10, result.TotalBatches); // 100 items / 10 batch size = 10 batches
        Assert.True(result.ItemsPerSecond > 0);
    }
}