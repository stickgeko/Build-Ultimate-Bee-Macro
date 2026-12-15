using UBM.Core.Logging;
using UBM.Core.Vision;

namespace UBM.Vision;

/// <summary>Boucle de vision : capture -> détecteurs -> calibration -> LiveWorldView. Alimente aussi le Visual Debugger via FrameAnalyzed.</summary>
public sealed class VisionLoop
{
    private readonly IFrameSource _src; private readonly VisionPipeline _pipe; private readonly LiveWorldView _world; private readonly Logger _log; private readonly Calibration? _cal;
    public Func<int> Fps { get; set; } = () => 10;
    public Func<Frame, PointD?> LocatePlayer { get; set; } = f => new PointD(f.Width / 2.0, f.Height / 2.0);   // par défaut : joueur au centre de l'écran
    public Func<Frame, IReadOnlyList<Detection>, string?> LocateField { get; set; } = (f, d) => d.Where(x => x.Kind == DetectionKind.Field).OrderByDescending(x => x.Confidence).FirstOrDefault()?.Label;
    public event Action<Frame, IReadOnlyList<Detection>>? FrameAnalyzed;
    public double LastAnalysisMs { get; private set; }

    public VisionLoop(IFrameSource src, VisionPipeline pipe, LiveWorldView world, Logger log, Calibration? cal = null) { _src = src; _pipe = pipe; _world = world; _log = log; _cal = cal; }

    public bool Step()
    {
        var frame = _src.Capture(); if (frame == null) return false;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var dets = _pipe.Analyze(frame); if (_cal != null) dets = _cal.Apply(dets);
        _world.Update(LocatePlayer(frame), LocateField(frame, dets), dets);
        LastAnalysisMs = sw.Elapsed.TotalMilliseconds;
        FrameAnalyzed?.Invoke(frame, dets);
        return true;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { Step(); } catch (Exception e) { _log.Error("Vision", e.Message); }
            try { await Task.Delay(1000 / Math.Clamp(Fps(), 1, 60), ct); } catch (OperationCanceledException) { break; }
        }
    }
}
