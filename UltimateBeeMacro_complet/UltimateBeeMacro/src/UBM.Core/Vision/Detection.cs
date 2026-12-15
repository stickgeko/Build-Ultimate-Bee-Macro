namespace UBM.Core.Vision;

public readonly record struct PointD(double X, double Y)
{
    public double DistanceTo(PointD o) => Math.Sqrt((X - o.X) * (X - o.X) + (Y - o.Y) * (Y - o.Y));
}

public enum DetectionKind { Token, Enemy, Field, UiElement, Anomaly }

public sealed record Detection(string Id, DetectionKind Kind, string Label, PointD Position, double Confidence, DateTime SeenUtc);

/// <summary>Image brute BGRA (sans dépendance OpenCV dans Core ; les adaptateurs OpenCV/ONNX vivent dans UBM.Vision).</summary>
public sealed record Frame(int Width, int Height, byte[] Bgra, DateTime CapturedUtc);

public interface IFrameSource { Frame? Capture(); }

/// <summary>Détecteur pluggable : template matching OpenCV, modèle ONNX, etc. Chaque détecteur est remplaçable sans toucher au moteur.</summary>
public interface IDetector
{
    string Name { get; }
    IReadOnlyList<Detection> Detect(Frame frame);
}

/// <summary>Agrège plusieurs détecteurs, filtre par confiance minimale, et isole les pannes d'un détecteur.</summary>
public sealed class VisionPipeline
{
    private readonly List<IDetector> _detectors = new();
    public double MinConfidence { get; set; } = 0.6;
    public List<(string Detector, string Error)> LastErrors { get; } = new();
    public void Add(IDetector d) => _detectors.Add(d);

    public IReadOnlyList<Detection> Analyze(Frame frame)
    {
        var all = new List<Detection>(); LastErrors.Clear();
        foreach (var d in _detectors)
        {
            try { all.AddRange(d.Detect(frame).Where(x => x.Confidence >= MinConfidence)); }
            catch (Exception e) { LastErrors.Add((d.Name, e.Message)); }
        }
        return all;
    }
}
