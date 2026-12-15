using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Input;
using UBM.Core.Vision;

namespace UBM.Core.Modules;

/// <summary>Combat : poursuit et attaque l'ennemi détecté le plus proche, puis relâche tout pour que le farm reprenne.</summary>
public sealed class CombatModule : IMacroModule
{
    private readonly Func<Profile> _profile; private readonly SharedState _shared; private readonly MovementController _move;
    public double EngageRangePx { get; set; } = 500; public double MeleeRangePx { get; set; } = 40; public double MaxFightSeconds { get; set; } = 20;
    public CombatModule(Func<Profile> profile, SharedState shared, IInputSimulator input) { _profile = profile; _shared = shared; _move = new MovementController(input); }
    public string Name => "Combat"; public int Priority => 50; public TimeSpan TickInterval => TimeSpan.FromMilliseconds(150);
    public bool Enabled { get; set; } = true;

    private Detection? Nearest(ModuleContext ctx, PointD me) => ctx.World.Detections.Where(d => d.Kind == DetectionKind.Enemy && me.DistanceTo(d.Position) <= EngageRangePx).OrderBy(d => me.DistanceTo(d.Position)).FirstOrDefault();

    public async Task TickAsync(ModuleContext ctx, CancellationToken ct)
    {
        if (!_profile().Combat.Enabled || ctx.World.PlayerPosition is not { } start || Nearest(ctx, start) == null) return;
        var lease = ctx.Arbiter.TryAcquire(Name, Priority, Resource.Movement | Resource.Keyboard | Resource.Mouse);
        if (lease == null) return;
        var end = DateTime.UtcNow.AddSeconds(MaxFightSeconds); bool engaged = false;
        try
        {
            while (DateTime.UtcNow < end && lease.IsActive && !ct.IsCancellationRequested)
            {
                var me = ctx.World.PlayerPosition; if (me == null) break;
                var e = Nearest(ctx, me.Value); if (e == null) { if (engaged) _shared.FightsWon++; break; }
                engaged = true;
                var d = me.Value.DistanceTo(e.Position);
                if (d > MeleeRangePx) await _move.HoldAsync(Direction.KeysToward(me.Value, e.Position, 8), TimeSpan.FromMilliseconds(150), lease, ct);
                ctx.Input.MouseDown(MouseButton.Left); await Task.Delay(40, ct); ctx.Input.MouseUp(MouseButton.Left);
            }
        }
        finally { ctx.Input.ReleaseAll(); ctx.Arbiter.Release(lease); }   // le farm reprend au tick suivant
    }
}
