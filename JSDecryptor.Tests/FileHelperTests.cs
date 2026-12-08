using JSDecryptor.Utils;
using System.Text;

namespace JSDecryptor.Tests;

public class FileHelperTests
{
    [Fact]
    public async Task ReadScriptAsync_GbkBytes_FallsBackToGb18030()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var text = "var 变量=1;console.log(变量);";
        var bytes = Encoding.GetEncoding("GBK").GetBytes(text);
        var path = Path.Combine(AppContext.BaseDirectory, $"gbk_{Guid.NewGuid():N}.js");

        try
        {
            await File.WriteAllBytesAsync(path, bytes);

            Assert.Equal(text, await FileHelper.ReadScriptAsync(path));
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }
    [Fact]
    public async Task WriteAllTextSafeAsync_OverwritesReadOnlyFile()
    {
        var path = Path.Combine(AppContext.BaseDirectory, $"readonly_{Guid.NewGuid():N}.js");

        try
        {
            await File.WriteAllTextAsync(path, "old");
            File.SetAttributes(path, FileAttributes.ReadOnly);

            await FileHelper.WriteAllTextSafeAsync(path, "new");

            Assert.Equal("new", await File.ReadAllTextAsync(path));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }

            foreach (var sidecar in new[] { path + ".bak", path + ".tmp" })
            {
                if (File.Exists(sidecar))
                    File.Delete(sidecar);
            }
        }
    }

    [Fact]
    public async Task WriteAllTextSafeAsync_RemovesBackupAfterSuccess()
    {
        var path = Path.Combine(AppContext.BaseDirectory, $"backup_{Guid.NewGuid():N}.js");

        try
        {
            await File.WriteAllTextAsync(path, "old");
            await FileHelper.WriteAllTextSafeAsync(path, "new");

            Assert.Equal("new", await File.ReadAllTextAsync(path));
            Assert.False(File.Exists(path + ".bak"));
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            foreach (var sidecar in new[] { path, path + ".bak", path + ".tmp" })
            {
                if (File.Exists(sidecar))
                    File.Delete(sidecar);
            }
        }
    }

    [Fact]
    public async Task WriteAllTextSafeAsync_CleansTempFileOnFailure()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, $"fail_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);

        try
        {
            // 目标是目录，写入必然失败；失败路径也要清掉自己留下的 .tmp。
            await Assert.ThrowsAsync<Exception>(() => FileHelper.WriteAllTextSafeAsync(directory, "x"));

            Assert.False(File.Exists(directory + ".tmp"));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }
}
