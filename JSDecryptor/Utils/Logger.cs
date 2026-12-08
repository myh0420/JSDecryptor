using System.Text;

namespace JSDecryptor.Utils
{
    /// <summary>
    /// 日志级别枚举
    /// </summary>
    public enum LogLevel
    {
        Debug,
        Info,
        Warning,
        Error,
        Critical
    }

    public interface ILogger {
        public void Debug(string message, Exception? exception = null);
        public void Info(string message, Exception? exception = null);
        public void Warning(string message, Exception? exception = null);
        public void Error(string message, Exception? exception = null);
        public void Critical(string message, Exception? exception = null);


    }
    /// <summary>
    /// 日志记录器
    /// 提供多级别的日志记录功能，支持控制台和文件输出
    /// </summary>
    public class Logger : ILogger
    {
        private readonly string _logDirectory;
        private readonly LogLevel _minLogLevel;
        private readonly bool _enableConsoleOutput;
        private readonly bool _enableFileOutput;
        private readonly long _maxLogFileBytes;

        // File.AppendAllText 不是并发安全的；多线程同时写同一文件会抛 IOException，
        // 原实现直接吞掉异常，导致高并发下日志静默丢失。
        private readonly object _fileLock = new();

        /// <summary>
        /// 日志记录器构造函数
        /// </summary>
        /// <param name="logDirectory">日志目录</param>
        /// <param name="minLogLevel">最小日志级别</param>
        /// <param name="enableConsoleOutput">是否启用控制台输出</param>
        /// <param name="enableFileOutput">是否启用文件输出</param>
        /// <param name="maxLogFileBytes">单个日志文件的大小上限，超过后自动轮转</param>
        public Logger(string logDirectory = "Logs", LogLevel minLogLevel = LogLevel.Info, 
                     bool enableConsoleOutput = true, bool enableFileOutput = true,
                     long maxLogFileBytes = 10 * 1024 * 1024)
        {
            // 相对路径固定到程序目录，避免从系统盘启动时把日志写进 C 盘。
            _logDirectory = Path.IsPathRooted(logDirectory)
                ? logDirectory
                : Path.Combine(AppContext.BaseDirectory, logDirectory);
            _minLogLevel = minLogLevel;
            _enableConsoleOutput = enableConsoleOutput;
            _enableFileOutput = enableFileOutput;
            _maxLogFileBytes = maxLogFileBytes > 0 ? maxLogFileBytes : long.MaxValue;

            if (_enableFileOutput)
            {
                FileHelper.EnsureDirectoryExists(_logDirectory);
            }
        }

        /// <summary>
        /// 记录调试信息
        /// </summary>
        /// <param name="message">消息</param>
        /// <param name="exception">异常（可选）</param>
        public void Debug(string message, Exception? exception = null)
        {
            Log(LogLevel.Debug, message, exception);
        }

        /// <summary>
        /// 记录一般信息
        /// </summary>
        /// <param name="message">消息</param>
        /// <param name="exception">异常（可选）</param>
        public void Info(string message, Exception? exception = null)
        {
            Log(LogLevel.Info, message, exception);
        }

        /// <summary>
        /// 记录警告信息
        /// </summary>
        /// <param name="message">消息</param>
        /// <param name="exception">异常（可选）</param>
        public void Warning(string message, Exception? exception = null)
        {
            Log(LogLevel.Warning, message, exception);
        }

        /// <summary>
        /// 记录错误信息
        /// </summary>
        /// <param name="message">消息</param>
        /// <param name="exception">异常（可选）</param>
        public void Error(string message, Exception? exception = null)
        {
            Log(LogLevel.Error, message, exception);
        }

        /// <summary>
        /// 记录严重错误信息
        /// </summary>
        /// <param name="message">消息</param>
        /// <param name="exception">异常（可选）</param>
        public void Critical(string message, Exception? exception = null)
        {
            Log(LogLevel.Critical, message, exception);
        }

        /// <summary>
        /// 记录日志
        /// </summary>
        /// <param name="level">日志级别</param>
        /// <param name="message">消息</param>
        /// <param name="exception">异常</param>
        private void Log(LogLevel level, string message, Exception? exception = null)
        {
            if (level < _minLogLevel)
                return;

            var logEntry = CreateLogEntry(level, message, exception);
            
            if (_enableConsoleOutput)
            {
                WriteToConsole(logEntry);
            }

            if (_enableFileOutput)
            {
                WriteToFile(logEntry);
            }
        }

        /// <summary>
        /// 创建日志条目
        /// </summary>
        private static LogEntry CreateLogEntry(LogLevel level, string message, Exception? exception)
        {
            return new LogEntry
            {
                Timestamp = DateTime.Now,
                Level = level,
                Message = message,
                Exception = exception,
                ThreadId = Environment.CurrentManagedThreadId
            };
        }

        /// <summary>
        /// 写入控制台
        /// </summary>
        private static void WriteToConsole(LogEntry entry)
        {
            var originalColor = Console.ForegroundColor;
            
            try
            {
                Console.ForegroundColor = GetConsoleColor(entry.Level);
                Console.WriteLine(entry.ToString());
            }
            finally
            {
                Console.ForegroundColor = originalColor;
            }
        }

        /// <summary>
        /// 写入文件
        /// </summary>
        private void WriteToFile(LogEntry entry)
        {
            try
            {
                var logFile = Path.Combine(_logDirectory, $"log_{DateTime.Now:yyyyMMdd}.txt");
                var logLine = entry.ToString() + Environment.NewLine;

                lock (_fileLock)
                {
                    Directory.CreateDirectory(_logDirectory);
                    logFile = GetWritableLogFile(logFile);
                    File.AppendAllText(logFile, logLine, Encoding.UTF8);
                }
            }
            catch
            {
                // 忽略文件写入错误
            }
        }

        /// <summary>
        /// 当日日志超过大小上限时，返回下一个可写的轮转文件。
        /// </summary>
        private string GetWritableLogFile(string baseLogFile)
        {
            if (!File.Exists(baseLogFile) || new FileInfo(baseLogFile).Length < _maxLogFileBytes)
                return baseLogFile;

            var directory = Path.GetDirectoryName(baseLogFile) ?? _logDirectory;
            var name = Path.GetFileNameWithoutExtension(baseLogFile);

            for (var index = 1; index <= 999; index++)
            {
                var candidate = Path.Combine(directory, $"{name}_{index}.txt");
                if (!File.Exists(candidate) || new FileInfo(candidate).Length < _maxLogFileBytes)
                    return candidate;
            }

            // 轮转文件也用尽时继续写当天主文件，至少不丢日志。
            return baseLogFile;
        }

        /// <summary>
        /// 获取控制台颜色
        /// </summary>
        private static ConsoleColor GetConsoleColor(LogLevel level)
        {
            return level switch
            {
                LogLevel.Debug => ConsoleColor.Gray,
                LogLevel.Info => ConsoleColor.White,
                LogLevel.Warning => ConsoleColor.Yellow,
                LogLevel.Error => ConsoleColor.Red,
                LogLevel.Critical => ConsoleColor.DarkRed,
                _ => ConsoleColor.White
            };
        }

        /// <summary>
        /// 日志条目类
        /// </summary>
        private class LogEntry
        {
            public DateTime Timestamp { get; set; }
            public LogLevel Level { get; set; }
            public string Message { get; set; } = string.Empty;
            public Exception? Exception { get; set; }
            public int ThreadId { get; set; }

            public override string ToString()
            {
                var logString = $"{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level,-8}] [Thread-{ThreadId}] {Message}";
                
                if (Exception != null)
                {
                    logString += $"{Environment.NewLine}Exception: {Exception}";
                }

                return logString;
            }
        }
    }
}