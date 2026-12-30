namespace Sunflower.Engine.Diagnostics;

public enum LogLevel { Debug, Info, Warning, Error }

/// <summary>Process-wide log. Can be called from any thread.</summary>
public static class Log
{
    public static LogLevel MinimumLevel { get; set; } = LogLevel.Info;

    /// <summary>Receives each message. Writes to the console by default.</summary>
    public static Action<LogLevel, string> Sink { get; set; } = WriteToConsole;

    public static void Debug(string message) => Write(LogLevel.Debug, message);
    public static void Info(string message) => Write(LogLevel.Info, message);
    public static void Warning(string message) => Write(LogLevel.Warning, message);
    public static void Error(string message) => Write(LogLevel.Error, message);

    private static void Write(LogLevel level, string message)
    {
        if (level >= MinimumLevel) Sink(level, message);
    }

    private static void WriteToConsole(LogLevel level, string message)
    {
        if (level >= LogLevel.Warning)
        {
            Console.Error.WriteLine($"{level}: {message}");
        }
        else
        {
            Console.WriteLine(message);
        }
    }
}
