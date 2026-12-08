using System.IO.Compression;
using System.Text;
using JSDecryptor.Core;
using JSDecryptor.Utils;
using Xunit;

namespace JSDecryptor.Tests;

/// <summary>
/// 批量处理对 .gz 输入的支持，以及共享输出路径规则。
/// </summary>
public class BatchGzipTests
{
    [Fact]
    public void BatchOutputPath_StripsGzSuffixAndDeduplicates()
    {
        var root = Path.GetFullPath(".");
        var output = Path.Combine(root, "out");
        var source = Path.Combine(root, "src");
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var plain = BatchOutputPath.Build(output, source, Path.Combine(source, "app.js"), 1, used);
        var fromGz = BatchOutputPath.Build(output, source, Path.Combine(source, "app.js.gz"), 2, used);

        Assert.Equal("app.js", Path.GetFileName(plain));
        Assert.Equal("app_2.js", Path.GetFileName(fromGz));
    }

    [Fact]
    public void BatchOutputPath_KeepsRelativeStructureAndStripsGz()
    {
        var root = Path.GetFullPath(".");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        var path = BatchOutputPath.Build(
            output,
            source,
            Path.Combine(source, "a", "b.js.gz"),
            1,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        Assert.Equal(Path.Combine(output, "a", "b.js"), path);
    }

    [Fact]
    public async Task ApplicationCore_GzipInput_WritesDecompressedJs()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"gz_app_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            await WriteGzipAsync(Path.Combine(source, "only", "app.js.gz"), "var a=1;console.log(a);");

            using var core = new ApplicationCore();
            var result = await core.ProcessDirectoryAsync(source, output);

            Assert.True(result.Success, result.ErrorMessage);
            var produced = Path.Combine(output, "only", "app.js");
            Assert.True(File.Exists(produced), "GZip 输入没有输出为 app.js");
            Assert.False(File.Exists(produced + ".gz"), "输出不应继续保留 .gz 后缀");
            Assert.Contains("var a=1", await File.ReadAllTextAsync(produced));
        }
        finally
        {
            DeleteIfExists(root);
        }
    }

    [Fact]
    public async Task ApplicationCore_GzipAndPlainWithSameName_DoNotOverwrite()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"gz_both_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            Directory.CreateDirectory(Path.Combine(source, "both"));
            await File.WriteAllTextAsync(Path.Combine(source, "both", "app.js"), "var plain=1;");
            await WriteGzipAsync(Path.Combine(source, "both", "app.js.gz"), "var gz=1;");

            using var core = new ApplicationCore();
            // retainContents=false 走并行即时落盘，顺便验证共享路径集合的并发去重。
            var result = await core.ProcessDirectoryAsync(source, output, retainContents: false);

            Assert.True(result.Success, result.ErrorMessage);

            var files = Directory.GetFiles(Path.Combine(output, "both"), "*.js");
            Assert.Equal(2, files.Length);

            var all = string.Join("\n", files.Select(File.ReadAllText));
            Assert.Contains("var plain=1", all);
            Assert.Contains("var gz=1", all);
        }
        finally
        {
            DeleteIfExists(root);
        }
    }

    [Fact]
    public async Task EnhancedBatch_GzipInput_WritesDecompressedJs()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"gz_enh_{Guid.NewGuid():N}");
        var source = Path.Combine(root, "src");
        var output = Path.Combine(root, "out");

        try
        {
            await WriteGzipAsync(Path.Combine(source, "only", "app.js.gz"), "var a=1;console.log(a);");

            using var core = new EnhancedApplicationCore();
            var result = await core.ProcessDirectoryOptimizedAsync(source, output);

            Assert.True(result.Success, result.ErrorMessage);
            var produced = Path.Combine(output, "only", "app.js");
            Assert.True(File.Exists(produced), "GZip 输入没有输出为 app.js");
            Assert.False(File.Exists(produced + ".gz"), "输出不应继续保留 .gz 后缀");
            Assert.Contains("var a=1", await File.ReadAllTextAsync(produced));
        }
        finally
        {
            DeleteIfExists(root);
        }
    }

    private static async Task WriteGzipAsync(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        await using var file = File.Create(path);
        await using var gzip = new GZipStream(file, CompressionLevel.Optimal);
        await gzip.WriteAsync(Encoding.UTF8.GetBytes(content));
    }

    private static void DeleteIfExists(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
        catch
        {
            // 测试清理失败不影响断言。
        }
    }
}
