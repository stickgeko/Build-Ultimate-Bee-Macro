namespace UBM.Core.Logging;

public enum LogLevel { Debug, Info, Warn, Error }

public sealed record LogEntry(DateTime Utc, LogLevel Level, string Source, string Message);

/// <summary>Journal thread-safe en mémoire (anneau) + sink fichier optionnel. Alimente la page Logs/Debug.</summary>
public sealed class Logger
{
    private readonly object _lock = new();
    private readonly Queue<LogEntry> _ring = new();
    private readonly int _capacity;
    private readonly string? _filePath;
    public event Action<LogEntry>? EntryAdded;

    public Logger(int capacity = 5000, string? filePath = null)
    {
        _capacity = capacity;
        _filePath = filePath;
        if (filePath != null) Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
    }

    public void Log(LogLevel level, string source, string message)
    {
        var e = new LogEntry(DateTime.UtcNow, level, source, message);
        lock (_lock)
        {
            _ring.Enqueue(e);
            while (_ring.Count > _capacity) _ring.Dequeue();
            if (_filePath != null)
            {
                try { File.AppendAllText(_filePath, $"{e.Utc:O} [{e.Level}] {e.Source}: {e.Message}{Environment.NewLine}"); }
                catch (IOException) { /* le journal ne doit jamais faire planter l'app */ }
            }
        }
        EntryAdded?.Invoke(e);
    }

    public void Debug(string s, string m) => Log(LogLevel.Debug, s, m);
    public void Info(string s, string m) => Log(LogLevel.Info, s, m);
    public void Warn(string s, string m) => Log(LogLevel.Warn, s, m);
    public void Error(string s, string m) => Log(LogLevel.Error, s, m);

    public IReadOnlyList<LogEntry> Snapshot() { lock (_lock) return _ring.ToList(); }
}
