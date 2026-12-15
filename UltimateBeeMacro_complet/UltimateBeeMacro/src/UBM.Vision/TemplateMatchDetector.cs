using UBM.Core.Vision;

namespace UBM.Vision;

public sealed record Template(string Label, Gray Image, double Threshold = 0.8);

/// <summary>
/// Détection par corrélation croisée normalisée (NCC) : robuste aux changements de luminosité, 100 % managé et local.
/// Multi-échelles (Scales) pour retrouver une icône de taille différente de celle de l'image de référence, masque de transparence supporté.
/// </summary>
public sealed class TemplateMatchDetector : IDetector
{
    private readonly List<Template> _templates = new(); private int _idCounter;
    public string Name => "TemplateMatch";
    /// <summary>Réduction de l'image (et des templates) : 2 = ~4x plus rapide, un peu moins précis.</summary>
    public int Downscale { get; set; } = 1;
    public int Step { get; set; } = 1;
    /// <summary>Facteurs d'échelle appliqués aux templates (ex. 0.75, 1, 1.25).</summary>
    public double[] Scales { get; set; } = { 1.0 };
    public DetectionKind Kind { get; set; } = DetectionKind.Token;
    public void Add(Template t) => _templates.Add(t);
    public void Clear() => _templates.Clear();
    public int Count => _templates.Count;

    public IReadOnlyList<Detection> Detect(Frame frame)
    {
        var img = Gray.FromFrame(frame, Downscale); var result = new List<Detection>();
        foreach (var t in _templates)
        {
            var hits = new List<(int x, int y, double s, int tw, int th)>();
            foreach (var sc in Scales)
            {
                var tpl = t.Image.Resize(sc / Downscale);
                if (tpl.W > img.W || tpl.H > img.H) continue;
                // pixels valides du template (tous, ou ceux non transparents)
                var valid = new List<int>(); for (int i = 0; i < tpl.Data.Length; i++) if (tpl.Mask == null || tpl.Mask[i]) valid.Add(i);
                int n = valid.Count; if (n < 9) continue;
                var tv = new double[n]; var off = new int[n]; double tMean = 0;
                for (int k = 0; k < n; k++) { tv[k] = tpl.Data[valid[k]]; tMean += tv[k]; off[k] = (valid[k] / tpl.W) * img.W + valid[k] % tpl.W; }
                tMean /= n; double tVar = 0; for (int k = 0; k < n; k++) { tv[k] -= tMean; tVar += tv[k] * tv[k]; }
                if (tVar < 1e-6) continue;                    // template uniforme : corrélation indéfinie
                for (int y = 0; y <= img.H - tpl.H; y += Step)
                    for (int x = 0; x <= img.W - tpl.W; x += Step)
                    {
                        int b = y * img.W + x; double sum = 0, sumSq = 0, cross = 0;
                        for (int k = 0; k < n; k++) { double v = img.Data[b + off[k]]; sum += v; sumSq += v * v; cross += v * tv[k]; }
                        double iVar = sumSq - sum * sum / n; if (iVar < 1e-6) continue;
                        double score = cross / Math.Sqrt(iVar * tVar);
                        if (score >= t.Threshold) hits.Add((x, y, score, tpl.W, tpl.H));
                    }
            }
            // suppression des non-maxima : un seul résultat par voisinage (toutes échelles confondues)
            foreach (var h in hits.OrderByDescending(h => h.s))
            {
                double cx = (h.x + h.tw / 2.0) * Downscale, cy = (h.y + h.th / 2.0) * Downscale;
                if (result.Any(r => r.Label == t.Label && Math.Abs(r.Position.X - cx) < h.tw * Downscale * 0.6 && Math.Abs(r.Position.Y - cy) < h.th * Downscale * 0.6)) continue;
                result.Add(new Detection($"{t.Label}#{++_idCounter}", Kind, t.Label, new PointD(cx, cy), Math.Min(1, h.s), frame.CapturedUtc));
            }
        }
        return result;
    }
}
