using System.Globalization;
using System.Text;

namespace LogHunter.Core;

/// <summary>Well-known file system locations used by the application.</summary>
public static class AppPaths
{
    private static string? _override;

    /// <summary>Override the data directory (used by tests and portable mode).</summary>
    public static void SetDataDirectory(string? directory) => _override = directory;

    public static string DataDirectory
    {
        get
        {
            var overridden = _override;
            if (!string.IsNullOrWhiteSpace(overridden)) return overridden;
            var env = Environment.GetEnvironmentVariable("LOGHUNTER_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(env)) return env;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LogHunter");
        }
    }

    public static string DatabasePath => Path.Combine(DataDirectory, "loghunter.db");
    public static string LicensePath => Path.Combine(DataDirectory, "license.dat");
    public static string CustomRulesPath => Path.Combine(DataDirectory, "custom-rules.json");
    public static string PricingCachePath => Path.Combine(DataDirectory, "pricing-cache.json");
    public static string UpdateCachePath => Path.Combine(DataDirectory, "update-cache.json");
    public static string ReportsDirectory => Path.Combine(DataDirectory, "reports");
    public static string ExportsDirectory => Path.Combine(DataDirectory, "exports");
    public static string LogDirectory => Path.Combine(DataDirectory, "logs");
    public static string LogFilePath => Path.Combine(LogDirectory, "loghunter.log");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(ReportsDirectory);
        Directory.CreateDirectory(ExportsDirectory);
        Directory.CreateDirectory(LogDirectory);
    }
}

/// <summary>Very small file logger. Never throws.</summary>
public static class Log
{
    private static readonly object Gate = new();
    private const long MaxBytes = 2 * 1024 * 1024;

    public static void Info(string message) => Write("INFO", message, null);
    public static void Warn(string message) => Write("WARN", message, null);
    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        try
        {
            var path = AppPaths.LogFilePath;
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            lock (Gate)
            {
                var info = new FileInfo(path);
                if (info.Exists && info.Length > MaxBytes)
                {
                    var old = path + ".old";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(path, old);
                }
                var line = new StringBuilder()
                    .Append(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
                    .Append(" [").Append(level).Append("] ").Append(message);
                if (ex != null)
                {
                    line.Append(" | ").Append(ex.GetType().Name).Append(": ").Append(ex.Message);
                    var trace = ex.StackTrace;
                    if (!string.IsNullOrEmpty(trace))
                    {
                        var lines = trace.Split((char)10).Take(6).Select(l => l.Trim());
                        line.Append(" || ").Append(string.Join(" <- ", lines));
                    }
                }
                File.AppendAllText(path, line.ToString() + Environment.NewLine);
            }
        }
        catch
        {
            // Logging must never crash the application.
        }
    }
}
