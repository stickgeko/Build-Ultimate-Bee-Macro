namespace UBM.Core.Extras;

public sealed record AppNotification(DateTime Utc, string Source, string Message);

public interface INotificationSink { void Show(AppNotification n); }

/// <summary>Centre de notifications : historique, sources désactivables, sinks multiples (toast Windows, journal...).</summary>
public sealed class NotificationCenter
{
    private readonly List<AppNotification> _history = new(); private readonly List<INotificationSink> _sinks = new();
    public HashSet<string> MutedSources { get; } = new();
    public bool Enabled { get; set; } = true;
    public IReadOnlyList<AppNotification> History { get { lock (_history) return _history.ToList(); } }
    public void AddSink(INotificationSink s) => _sinks.Add(s);
    public void Notify(string source, string message)
    {
        if (!Enabled || MutedSources.Contains(source)) return;
        var n = new AppNotification(DateTime.UtcNow, source, message);
        lock (_history) { _history.Add(n); if (_history.Count > 500) _history.RemoveAt(0); }
        foreach (var s in _sinks) { try { s.Show(n); } catch { /* un sink défaillant ne bloque pas les autres */ } }
    }
}
