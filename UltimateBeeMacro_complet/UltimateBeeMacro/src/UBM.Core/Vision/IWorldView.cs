namespace UBM.Core.Vision;

/// <summary>Ce que les modules savent du jeu à l'instant T (alimenté par la vision ou, en test, par un faux).</summary>
public interface IWorldView
{
    PointD? PlayerPosition { get; }
    string? CurrentField { get; }
    IReadOnlyList<Detection> Detections { get; }
    DateTime NowUtc { get; }
}

public sealed class NullWorldView : IWorldView
{
    public PointD? PlayerPosition => null;
    public string? CurrentField => null;
    public IReadOnlyList<Detection> Detections => Array.Empty<Detection>();
    public DateTime NowUtc => DateTime.UtcNow;
}

/// <summary>Vue mutable thread-safe, mise à jour par la boucle de vision.</summary>
public sealed class LiveWorldView : IWorldView
{
    private readonly object _l = new();
    private PointD? _pos; private string? _field; private IReadOnlyList<Detection> _det = Array.Empty<Detection>();
    public PointD? PlayerPosition { get { lock (_l) return _pos; } }
    public string? CurrentField { get { lock (_l) return _field; } }
    public IReadOnlyList<Detection> Detections { get { lock (_l) return _det; } }
    public DateTime NowUtc => DateTime.UtcNow;
    public void Update(PointD? pos, string? field, IReadOnlyList<Detection> det) { lock (_l) { _pos = pos; _field = field; _det = det; } }
}
