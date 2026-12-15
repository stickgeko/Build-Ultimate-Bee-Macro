using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using UBM.Core.Vision;

namespace UBM.Vision.Onnx;

/// <summary>
/// Détecteur ONNX local (format YOLOv8 : entrée [1,3,S,S], sortie [1,4+nc,N]). Remplaçable par n'importe quel modèle compatible.
/// NON COMPILÉ NI TESTÉ ICI (NuGet inaccessible) : sera compilé par la CI GitHub. Aucun modèle n'est fourni : à entraîner/charger par l'utilisateur.
/// </summary>
public sealed class OnnxDetector : IDetector, IDisposable
{
    private readonly InferenceSession _session; private readonly string[] _labels; private readonly int _size; private int _id;
    public string Name => "Onnx";
    public double NmsIou { get; set; } = 0.45;
    public DetectionKind Kind { get; set; } = DetectionKind.Token;

    public OnnxDetector(string modelPath, string[] labels, int inputSize = 640)
    {
        var opt = new SessionOptions();
        try { opt.AppendExecutionProvider_DML(0); } catch { /* repli CPU */ }
        _session = new InferenceSession(modelPath, opt); _labels = labels; _size = inputSize;
    }

    public IReadOnlyList<Detection> Detect(Frame f)
    {
        var input = new DenseTensor<float>(new[] { 1, 3, _size, _size });
        for (int y = 0; y < _size; y++) for (int x = 0; x < _size; x++)
        {
            int sx = x * f.Width / _size, sy = y * f.Height / _size, i = (sy * f.Width + sx) * 4;
            input[0, 0, y, x] = f.Bgra[i + 2] / 255f; input[0, 1, y, x] = f.Bgra[i + 1] / 255f; input[0, 2, y, x] = f.Bgra[i] / 255f;
        }
        using var res = _session.Run(new[] { NamedOnnxValue.CreateFromTensor(_session.InputMetadata.Keys.First(), input) });
        var o = res.First().AsTensor<float>(); int n = o.Dimensions[2]; var cands = new List<(double conf, int cls, double cx, double cy, double w, double h)>();
        for (int k = 0; k < n; k++)
        {
            int best = 0; float bc = 0; for (int c = 0; c < _labels.Length; c++) { var v = o[0, 4 + c, k]; if (v > bc) { bc = v; best = c; } }
            if (bc >= 0.25) cands.Add((bc, best, o[0, 0, k] * f.Width / _size, o[0, 1, k] * f.Height / _size, o[0, 2, k] * f.Width / _size, o[0, 3, k] * f.Height / _size));
        }
        var keep = new List<(double conf, int cls, double cx, double cy, double w, double h)>();
        foreach (var c in cands.OrderByDescending(c => c.conf))
            if (!keep.Any(k => k.cls == c.cls && Iou(k, c) > NmsIou)) keep.Add(c);
        return keep.Select(c => new Detection($"{_labels[c.cls]}#{++_id}", Kind, _labels[c.cls], new PointD(c.cx, c.cy), c.conf, f.CapturedUtc)).ToList();
    }

    private static double Iou((double conf, int cls, double cx, double cy, double w, double h) a, (double conf, int cls, double cx, double cy, double w, double h) b)
    {
        double ix = Math.Max(0, Math.Min(a.cx + a.w / 2, b.cx + b.w / 2) - Math.Max(a.cx - a.w / 2, b.cx - b.w / 2));
        double iy = Math.Max(0, Math.Min(a.cy + a.h / 2, b.cy + b.h / 2) - Math.Max(a.cy - a.h / 2, b.cy - b.h / 2));
        double inter = ix * iy; return inter / (a.w * a.h + b.w * b.h - inter + 1e-9);
    }
    public void Dispose() => _session.Dispose();
}
