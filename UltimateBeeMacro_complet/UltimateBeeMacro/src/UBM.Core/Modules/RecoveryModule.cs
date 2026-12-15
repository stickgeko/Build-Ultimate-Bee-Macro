using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Recovery;
using UBM.Core.Vision;

namespace UBM.Core.Modules;

/// <summary>Smart Recovery : détecte blocage/rotation en rond/sortie de champ et exécute une routine de récupération prioritaire.</summary>
public sealed class RecoveryModule : IMacroModule
{
    private readonly Func<Profile> _profile; private readonly SharedState _shared; private readonly StuckDetector _det; private readonly MovementController _move;
    private int _consecutive; private DateTime _lastRecovery = DateTime.MinValue;
    public int MaxConsecutiveRecoveries { get; set; } = 5;
    public Anomaly LastAnomaly { get; private set; }

    public RecoveryModule(Func<Profile> profile, SharedState shared, Input.IInputSimulator input, StuckDetector? detector = null)
    { _profile = profile; _shared = shared; _det = detector ?? new StuckDetector(); _move = new MovementController(input); }

    public string Name => "Recovery";
    public int Priority => 100;
    public TimeSpan TickInterval => TimeSpan.FromMilliseconds(250);
    public bool Enabled { get; set; } = true;

    public async Task TickAsync(ModuleContext ctx, CancellationToken ct)
    {
        var p = _profile(); var pos = ctx.World.PlayerPosition;
        if (pos == null) return;
        _det.Window = TimeSpan.FromSeconds(Math.Max(2, p.Farm.MaxStuckSeconds));
        FieldBounds? fb = null;
        var field = ctx.World.CurrentField ?? _shared.TargetField ?? p.Farm.PreferredField;
        if (p.Fields.TryGetValue(field, out var b)) { fb = b; _det.FieldBounds = (b.MinX, b.MinY, b.MaxX, b.MaxY); } else _det.FieldBounds = null;
        _det.AddSample(ctx.World.NowUtc, pos.Value);
        var a = _det.Evaluate(_shared.MovementCommanded);
        if (a == Anomaly.None) { if ((DateTime.UtcNow - _lastRecovery).TotalSeconds > 30) _consecutive = 0; return; }

        LastAnomaly = a;
        if (_consecutive >= MaxConsecutiveRecoveries)
        {
            ctx.Notify?.Invoke("Recovery", $"{_consecutive} récupérations d'affilée sans succès : farm désactivé, intervention requise.");
            ctx.Log.Error(Name, "Échec de la récupération automatique.");
            Enabled = false; return;
        }
        ctx.Log.Warn(Name, $"Anomalie : {a}");
        var lease = ctx.Arbiter.TryAcquire(Name, Priority, Resource.Movement | Resource.Keyboard | Resource.Mouse | Resource.Camera);
        if (lease == null) return;
        ctx.BeginRecovery();
        try
        {
            ctx.Input.ReleaseAll();
            await Task.Delay(150, ct);
            _move.SpeedPxPerSec = p.Farm.PlayerSpeedPxPerSec;
            if (a == Anomaly.Stuck) { ctx.Input.KeyDown("space"); await Task.Delay(120, ct); ctx.Input.KeyUp("space"); await _move.HoldAsync(new[] { "s" }, TimeSpan.FromSeconds(0.4), lease, ct); }
            if (fb != null)
            {
                var cur = ctx.World.PlayerPosition ?? pos.Value;
                var keys = Direction.KeysToward(cur, fb.Center, 15);
                if (keys.Count > 0) await _move.HoldAsync(keys, _move.TimeFor(cur.DistanceTo(fb.Center)), lease, ct);
            }
            _shared.Recoveries++; _consecutive++; _lastRecovery = DateTime.UtcNow;
            _det.Reset();
        }
        finally { ctx.Arbiter.Release(lease); ctx.EndRecovery(); }
    }
}
