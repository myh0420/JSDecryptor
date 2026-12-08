using JSDecryptor.Utils;

namespace JSDecryptor.Tests;

public class LoggerTests
{
    [Fact]
    public void Logger_RotatesWhenDailyFileExceedsLimit()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, $"logs_{Guid.NewGuid():N}");

        try
        {
            var logger = new Logger(directory, LogLevel.Debug, enableConsoleOutput: false, maxLogFileBytes: 200);

            for (var i = 0; i < 10; i++)
            {
                logger.Info(new string('x', 60));
            }

            var files = Directory.GetFiles(directory, "*.txt");
            Assert.True(files.Length >= 2, $"日志未轮转，仅生成 {files.Length} 个文件");
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }
}
