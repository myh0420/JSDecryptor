using JSDecryptor.Core;
using JSDecryptor.Deobfuscation;

namespace JSDecryptor.Tests;

/// <summary>
/// 单文件级取消：取消必须原样抛 OperationCanceledException，
/// 不能被 catch (Exception) 吞成 Success=false，否则批量调度无法停止。
/// </summary>
public class CancellationTests
{
    [Fact]
    public async Task ProcessScriptAsync_CanceledToken_Throws()
    {
        using var core = new ApplicationCore();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => core.ProcessScriptAsync("var a=1;console.log(a);", "取消测试", cancellationToken: cts.Token));
    }

    [Fact]
    public async Task ProcessScriptAsync_NotCanceled_StillSucceeds()
    {
        using var core = new ApplicationCore();
        using var cts = new CancellationTokenSource();

        var result = await core.ProcessScriptAsync(
            "var a=1;console.log(a);", "正常路径", cancellationToken: cts.Token);

        Assert.True(result.Success);
        Assert.Contains("console.log", result.FinalContent);
    }

    [Fact]
    public void AdvancedDeobfuscate_CanceledToken_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(
            () => new AdvancedDeobfuscator().Deobfuscate(
                "var a=1;console.log(a);", cancellationToken: cts.Token));
    }

    [Fact]
    public void JsDeobfuscate_CanceledToken_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(
            () => new JsDeobfuscator().Deobfuscate("var a=1;", cts.Token));
    }

    [Fact]
    public async Task EnhancedProcessContent_CanceledToken_Throws()
    {
        using var core = new EnhancedApplicationCore();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => core.ProcessContentAsync("var a=1;", cancellationToken: cts.Token));
    }

    [Fact]
    public async Task ProcessDirectoryOptimized_CanceledToken_Throws()
    {
        using var core = new EnhancedApplicationCore();
        var dir = Path.Combine(Path.GetTempPath(), "jsd_cancel_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dir, "a.js"), "var a=1;");
            await File.WriteAllTextAsync(Path.Combine(dir, "b.js"), "var b=2;");

            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => core.ProcessDirectoryOptimizedAsync(dir, cancellationToken: cts.Token));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
