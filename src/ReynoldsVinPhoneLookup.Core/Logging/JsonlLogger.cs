using System.Text.Json;

namespace ReynoldsVinPhoneLookup.Core.Logging;

/// <summary>
/// Appends one JSON line per event to a local log file. Diagnostic screenshots are a separate,
/// opt-in concern (see the Windows automation project) and are never written by this logger.
/// </summary>
public sealed class JsonlLogger : IRunLogger
{
    private readonly string _path;
    private readonly object _lock = new();

    public JsonlLogger(string path)
    {
        _path = path;
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    public void Log(LogEvent logEvent)
    {
        var line = JsonSerializer.Serialize(logEvent);
        lock (_lock)
        {
            File.AppendAllText(_path, line + Environment.NewLine);
        }
    }
}
