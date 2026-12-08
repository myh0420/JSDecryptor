using JSDecryptor.Core;
using Xunit;

namespace JSDecryptor.Tests;

public class SecureApplicationCoreTests
{
    [Fact]
    public async Task ProcessContent_PlainScript_Succeeds()
    {
        using var core = new SecureApplicationCore();

        var result = await core.ProcessContentSecurelyAsync("var a=1;console.log(a);");

        Assert.True(result.Success, result.ErrorMessage);

        var outputFile = Path.Combine(result.OutputDirectory, "output.js");
        Assert.True(File.Exists(outputFile), "内容处理没有把结果写进安全工作空间");
        Assert.Contains("console.log", await File.ReadAllTextAsync(outputFile));
    }

    [Fact]
    public async Task ProcessFile_OnlyTouchesTargetFile()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"secure_test_{Guid.NewGuid():N}");
        var output = Path.Combine(root, "out");

        try
        {
            Directory.CreateDirectory(root);
            var target = Path.Combine(root, "target.js");
            await File.WriteAllTextAsync(target, "var target=1;");
            await File.WriteAllTextAsync(Path.Combine(root, "other.js"), "var other=2;");

            using var core = new SecureApplicationCore();
            var result = await core.ProcessFileSecurelyAsync(target, output);

            Assert.True(result.Success, result.ErrorMessage);
            Assert.True(File.Exists(Path.Combine(output, "target.js")));
            Assert.False(File.Exists(Path.Combine(output, "other.js")),
                "处理单个文件时不应把同目录的其它文件一起输出");
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ProcessFile_OutputPathPointsToFile_IsRejectedBeforeProcessing()
    {
        var root = Path.Combine(AppContext.BaseDirectory, $"secure_badout_{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(root);
            var target = Path.Combine(root, "target.js");
            var blocker = Path.Combine(root, "blocker.txt");
            await File.WriteAllTextAsync(target, "var target=1;");
            await File.WriteAllTextAsync(blocker, "not a directory");

            using var core = new SecureApplicationCore();
            var result = await core.ProcessFileSecurelyAsync(target, blocker);

            Assert.False(result.Success);
            Assert.Contains("输出目录验证失败", result.ErrorMessage);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }
}
