using UBM.Core.Vision;

namespace UBM.Vision;

public sealed record ColorRule(string Label, byte MinR, byte MaxR, byte MinG, byte MaxG, byte MinB, byte MaxB, int MinArea, int MaxArea = int.MaxValue);

/// <summary>Détecte des taches de couleur (composantes connexes) : rapide, adapté aux tokens et sprinklers distinctifs.</summary>
public sealed class ColorBlobDetector : IDetector
{
    private readonly List<ColorRule> _rules = new(); private int _id;
    public string Name => "ColorBlob";
    public DetectionKind Kind { get; set; } = DetectionKind.Token;
    public void Add(ColorRule r) => _rules.Add(r);

    public IReadOnlyList<Detection> Detect(Frame f)
    {
        var res = new List<Detection>();
        foreach (var r in _rules)
        {
            var seen = new bool[f.Width * f.Height]; var stack = new Stack<int>();
            bool Match(int p) { int i = p * 4; byte b = f.Bgra[i], g = f.Bgra[i + 1], rr = f.Bgra[i + 2]; return rr >= r.MinR && rr <= r.MaxR && g >= r.MinG && g <= r.MaxG && b >= r.MinB && b <= r.MaxB; }
            for (int p0 = 0; p0 < seen.Length; p0++)
            {
                if (seen[p0] || !Match(p0)) continue;
                long sx = 0, sy = 0; int area = 0; stack.Push(p0); seen[p0] = true;
                while (stack.Count > 0)
                {
                    int p = stack.Pop(); int x = p % f.Width, y = p / f.Width; area++; sx += x; sy += y;
                    if (x > 0 && !seen[p - 1] && Match(p - 1)) { seen[p - 1] = true; stack.Push(p - 1); }
                    if (x < f.Width - 1 && !seen[p + 1] && Match(p + 1)) { seen[p + 1] = true; stack.Push(p + 1); }
                    if (y > 0 && !seen[p - f.Width] && Match(p - f.Width)) { seen[p - f.Width] = true; stack.Push(p - f.Width); }
                    if (y < f.Height - 1 && !seen[p + f.Width] && Match(p + f.Width)) { seen[p + f.Width] = true; stack.Push(p + f.Width); }
                }
                if (area >= r.MinArea && area <= r.MaxArea)
                    res.Add(new Detection($"{r.Label}#{++_id}", Kind, r.Label, new PointD(sx / (double)area, sy / (double)area), Math.Min(1, area / (double)(r.MinArea * 2)), f.CapturedUtc));
            }
        }
        return res;
    }
}
