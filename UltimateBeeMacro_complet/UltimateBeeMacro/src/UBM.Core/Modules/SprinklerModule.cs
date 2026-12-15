using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Vision;

namespace UBM.Core.Modules;

public static class SprinklerPlanner
{
    /// <summary>Points de placement répartis dans le champ (1 = centre, 2 = deux tiers, 3 = triangle, 4 = quarts, au-delà = grille).</summary>
    public static IReadOnlyList<PointD> Layout(FieldBounds b, int count)
    {
        count = Math.Clamp(count, 0, 9);
        double X(double f) => b.MinX + b.Width * f; double Y(double f) => b.MinY + b.Height * f;
        return count switch
        {
            0 => Array.Empty<PointD>(),
            1 => new[] { new PointD(X(.5), Y(.5)) },
            2 => new[] { new PointD(X(1 / 3.0), Y(.5)), new PointD(X(2 / 3.0), Y(.5)) },
            3 => new[] { new PointD(X(.5), Y(.25)), new PointD(X(.25), Y(.75)), new PointD(X(.75), Y(.75)) },
            4 => new[] { new PointD(X(.25), Y(.25)), new PointD(X(.75), Y(.25)), new PointD(X(.25), Y(.75)), new PointD(X(.75), Y(.75)) },
            _ => Grid(b, count)
        };
    }
    private static IReadOnlyList<PointD> Grid(FieldBounds b, int n)
    {
        var cols = (int)Math.Ceiling(Math.Sqrt(n)); var rows = (int)Math.Ceiling(n / (double)cols); var l = new List<PointD>();
        for (int i = 0; i < n; i++) l.Add(new PointD(b.MinX + b.Width * ((i % cols) + .5) / cols, b.MinY + b.Height * ((i / cols) + .5) / rows));
        return l;
    }
}

/// <summary>Place les sprinklers aux points calculés, vérifie visuellement chaque placement, réessaie, ne gaspille pas de ressources.</summary>
public sealed class SprinklerModule : IMacroModule
{
    private readonly Func<Profile> _profile; private readonly SharedState _shared; private readonly MovementController _move;
    private string? _doneForField; private readonly HashSet<int> _placed = new();
    public SprinklerModule(Func<Profile> profile, SharedState shared, Input.IInputSimulator input) { _profile = profile; _shared = shared; _move = new MovementController(input); }

    public string Name => "Sprinklers"; public int Priority => 20; public TimeSpan TickInterval => TimeSpan.FromMilliseconds(250);
    public bool Enabled { get; set; } = true;
    public Availability Availability => _profile().Fields.ContainsKey(_profile().Farm.PreferredField) ? Availability.Ready : Availability.NeedsCalibration;

    public async Task TickAsync(ModuleContext ctx, CancellationToken ct)
    {
        var p = _profile(); var s = p.Sprinklers;
        if (!s.Enabled || s.Count <= 0) return;
        var field = _shared.TargetField ?? p.Farm.PreferredField;
        if (!p.Fields.TryGetValue(field, out var bounds)) return;
        if (ctx.World.CurrentField != null && ctx.World.CurrentField != field) return;
        if (_doneForField != field) { _placed.Clear(); _doneForField = null; }
        if (_doneForField == field) return;
        if (_shared.LastSprinklerUtc is { } last && (DateTime.UtcNow - last).TotalSeconds < s.MinSecondsBetweenPlacements) return;
        if (ctx.World.PlayerPosition == null) return;

        var targets = SprinklerPlanner.Layout(bounds, s.Count);
        // Évite le gaspillage : si des sprinklers sont déjà visibles, ne les repose pas.
        var existing = ctx.World.Detections.Where(d => d.Label.Contains("Sprinkler", StringComparison.OrdinalIgnoreCase)).ToList();
        if (existing.Count >= s.Count) { _doneForField = field; return; }

        var lease = ctx.Arbiter.TryAcquire(Name, Priority, Resource.Movement | Resource.Keyboard);
        if (lease == null) return;
        try
        {
            _move.SpeedPxPerSec = p.Farm.PlayerSpeedPxPerSec;
            for (int i = 0; i < targets.Count; i++)
            {
                if (_placed.Contains(i)) continue;
                if (existing.Any(d => d.Position.DistanceTo(targets[i]) <= s.VerifyTolerancePx)) { _placed.Add(i); continue; }
                bool ok = false;
                for (int attempt = 0; attempt <= s.MaxRetries && !ok; attempt++)
                {
                    var from = ctx.World.PlayerPosition ?? targets[i];
                    var keys = Direction.KeysToward(from, targets[i], 10);
                    if (keys.Count > 0 && !await _move.HoldAsync(keys, _move.TimeFor(from.DistanceTo(targets[i])), lease, ct)) return;
                    ctx.Input.KeyDown("space"); await Task.Delay(60, ct); ctx.Input.KeyUp("space");
                    ctx.Input.KeyDown(s.HotbarKey); await Task.Delay(50, ct); ctx.Input.KeyUp(s.HotbarKey);
                    await Task.Delay(350, ct);
                    ok = ctx.World.Detections.Any(d => d.Label.Contains("Sprinkler", StringComparison.OrdinalIgnoreCase) && d.Position.DistanceTo(targets[i]) <= s.VerifyTolerancePx * 1.5);
                    if (!ok) { _shared.FailedSprinklerPlacements++; ctx.Log.Warn(Name, $"Placement {i + 1} non confirmé (essai {attempt + 1})"); }
                }
                if (ok) { _placed.Add(i); _shared.SprinklersPlaced++; _shared.LastSprinklerUtc = DateTime.UtcNow; }
            }
            if (_placed.Count >= targets.Count) _doneForField = field;
        }
        finally { ctx.Arbiter.Release(lease); }
    }
}
