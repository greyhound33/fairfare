using FairFare.Domain.Interfaces;

namespace FairFare.BLL.Logging;

public sealed class NullAppLogger : IAppLogger
{
    public static readonly NullAppLogger Instance = new();
    public void Info(string message) { }
    public void Warn(string message) { }
    public void Error(string message, Exception? exception = null) { }
}

public sealed class FileAppLogger : IAppLogger
{
    private readonly string _logDirectory;
    private readonly object _sync = new();

    public FileAppLogger(string? logDirectory = null)
    {
        _logDirectory = logDirectory ?? Path.Combine(AppContext.BaseDirectory, "logs");
        Directory.CreateDirectory(_logDirectory);
    }

    public void Info(string message) => Write("INFO", message, null);
    public void Warn(string message) => Write("WARN", message, null);
    public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        var filePath = Path.Combine(_logDirectory, $"fairfare-{DateTime.UtcNow:yyyy-MM-dd}.log");
        var line = $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        if (exception is not null)
        {
            line += $"{Environment.NewLine}  Exception: {exception.GetType().Name}: {exception.Message}{Environment.NewLine}{exception.StackTrace}";
        }

        lock (_sync)
        {
            File.AppendAllText(filePath, line + Environment.NewLine);
        }
    }
}