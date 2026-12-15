using UBM.Core.Vision;

namespace UBM.Core.Recovery;

public enum Anomaly { None, Stuck, Circling, LeftField }

/// <summary>
/// Smart Recovery (base) : à partir de positions échantillonnées, détecte (1) immobilité alors qu'un déplacement est commandé,
/// (2) déplacements circulaires (longue distance parcourue pour un déplacement net faible), (3) sortie des limites du champ.
/// </summary>
public sealed class StuckDetector
{
    private readonly Queue<(DateTime t, PointD p)> _samples = new();
    public TimeSpan Window { get; set; } = TimeSpan.FromSeconds(8);
    public double StuckRadiusPx { get; set; } = 12;
    public double CircleRatio { get; set; } = 6.0;   // chemin parcouru / déplacement net
    public double MinPathForCircle { get; set; } = 300;
    public (double minX, double minY, double maxX, double maxY)? FieldBounds { get; set; }

    public void AddSample(DateTime t, PointD p)
    {
        _samples.Enqueue((t, p));
        while (_samples.Count > 1 && t - _samples.Peek().t > Window) _samples.Dequeue();
    }

    public void Reset() => _samples.Clear();

    public Anomaly Evaluate(bool movementCommanded)
    {
        if (_samples.Count < 3) return Anomaly.None;
        var arr = _samples.ToArray();
        if (FieldBounds is { } b)
        {
            var last = arr[^1].p;
            if (last.X < b.minX || last.X > b.maxX || last.Y < b.minY || last.Y > b.maxY) return Anomaly.LeftField;
        }
        var span = arr[^1].t - arr[0].t;
        if (span < Window * 0.9) return Anomaly.None;           // fenêtre pas encore remplie
        double path = 0;
        for (int i = 1; i < arr.Length; i++) path += arr[i - 1].p.DistanceTo(arr[i].p);
        var net = arr[0].p.DistanceTo(arr[^1].p);
        var maxFromStart = arr.Max(s => s.p.DistanceTo(arr[0].p));
        if (movementCommanded && maxFromStart < StuckRadiusPx) return Anomaly.Stuck;
        if (path >= MinPathForCircle && path / Math.Max(net, 1) >= CircleRatio) return Anomaly.Circling;
        return Anomaly.None;
    }
}
