using System.Text.Json;
using UBM.Core.Vision;

namespace UBM.Vision;

public sealed class CalibrationData
{
    public Dictionary<string, double> Thresholds { get; set; } = new();
    public List<IgnoreRegion> IgnoreRegions { get; set; } = new();
    public List<StoredTemplate> Templates { get; set; } = new();
}
public sealed record IgnoreRegion(double X, double Y, double Radius, string? Label);
public sealed class StoredTemplate { public string Label { get; set; } = ""; public int W { get; set; } public int H { get; set; } public float[] Data { get; set; } = Array.Empty<float>(); public bool[]? Mask { get; set; } public double Threshold { get; set; } = 0.8; }

/// <summary>Calibration par l'utilisateur : apprendre un template depuis une capture, ignorer une zone/faux positif, ajuster les seuils. Persistée en JSON.</summary>
public sealed class Calibration
{
    public CalibrationData Data { get; private set; } = new();

    public void LearnTemplate(string label, Frame frame, int x, int y, int w, int h, double threshold = 0.8)
    {
        var crop = Gray.FromFrame(frame).Crop(x, y, w, h);
        Data.Templates.Add(new StoredTemplate { Label = label, W = w, H = h, Data = crop.Data, Threshold = threshold });
    }
    /// <summary>Ajoute une image de référence importée (ex. icône PNG téléchargée par l'utilisateur) ; la transparence est conservée comme masque.</summary>
    /// <param name="targetMaxDim">Si &gt; 0, l'image est redimensionnée pour que sa plus grande dimension vaille cette taille (px) : adapte une grande icône à la taille réelle en jeu.</param>
    public void ImportImage(string label, byte[] bgra, int w, int h, double threshold = 0.8, int targetMaxDim = 0)
    {
        var g = Gray.FromBgraWithAlpha(bgra, w, h);
        if (targetMaxDim > 0 && Math.Max(w, h) != targetMaxDim) g = g.Resize(targetMaxDim / (double)Math.Max(w, h));
        Data.Templates.Add(new StoredTemplate { Label = label, W = g.W, H = g.H, Data = g.Data, Mask = g.Mask, Threshold = threshold });
    }
    public void RemoveTemplates(string label) => Data.Templates.RemoveAll(t => t.Label == label);
    public IReadOnlyList<string> TemplateLabels() => Data.Templates.Select(t => t.Label).Distinct().OrderBy(x => x).ToList();
    public void SetThreshold(string label, double v) => Data.Thresholds[label] = Math.Clamp(v, 0, 1);
    /// <summary>« Cette détection est fausse » : ignore la zone autour de la position pour ce label.</summary>
    public void MarkFalsePositive(Detection d, double radius = 30) => Data.IgnoreRegions.Add(new IgnoreRegion(d.Position.X, d.Position.Y, radius, d.Label));

    public IReadOnlyList<Detection> Apply(IEnumerable<Detection> dets) => dets.Where(d =>
        (!Data.Thresholds.TryGetValue(d.Label, out var th) || d.Confidence >= th) &&
        !Data.IgnoreRegions.Any(r => (r.Label == null || r.Label == d.Label) && d.Position.DistanceTo(new PointD(r.X, r.Y)) <= r.Radius)).ToList();

    public void LoadTemplatesInto(TemplateMatchDetector det, int downscale = 1)
    { foreach (var t in Data.Templates) det.Add(new Template(t.Label, new Gray(t.W, t.H, t.Data, t.Mask), t.Threshold)); }

    public void Save(string path) { var tmp = path + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(Data)); File.Move(tmp, path, true); }
    public void Load(string path) { if (File.Exists(path)) Data = JsonSerializer.Deserialize<CalibrationData>(File.ReadAllText(path)) ?? new(); }
}
