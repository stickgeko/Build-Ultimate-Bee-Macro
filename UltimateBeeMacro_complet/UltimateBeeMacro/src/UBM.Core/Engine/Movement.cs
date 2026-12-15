using UBM.Core.Input;
using UBM.Core.Vision;

namespace UBM.Core.Engine;

public static class Direction
{
    /// <summary>Touches (parmi w/a/s/d) pour aller de from vers to (axes écran : Y vers le bas = "s"). Seuil mort pour éviter le tremblement.</summary>
    public static IReadOnlyList<string> KeysToward(PointD from, PointD to, double deadZone = 8)
    {
        var keys = new List<string>(2);
        var dx = to.X - from.X; var dy = to.Y - from.Y;
        if (dx > deadZone) keys.Add("d"); else if (dx < -deadZone) keys.Add("a");
        if (dy > deadZone) keys.Add("s"); else if (dy < -deadZone) keys.Add("w");
        return keys;
    }
}

/// <summary>Déplacements annulables : tient les touches, vérifie le bail à chaque pas, relâche TOUJOURS les touches.</summary>
public sealed class MovementController
{
    private readonly IInputSimulator _in;
    public double SpeedPxPerSec { get; set; } = 120;
    public MovementController(IInputSimulator input) { _in = input; }

    public async Task<bool> HoldAsync(IEnumerable<string> keys, TimeSpan duration, Lease lease, CancellationToken ct)
    {
        var list = keys.ToList();
        foreach (var k in list) _in.KeyDown(k);
        try
        {
            var end = DateTime.UtcNow + duration;
            while (DateTime.UtcNow < end)
            {
                if (!lease.IsActive || ct.IsCancellationRequested) return false;
                await Task.Delay(Math.Min(15, Math.Max(1, (int)(end - DateTime.UtcNow).TotalMilliseconds)), ct);
            }
            return true;
        }
        finally { foreach (var k in list) _in.KeyUp(k); }
    }

    public TimeSpan TimeFor(double distancePx) => TimeSpan.FromSeconds(distancePx / Math.Max(1, SpeedPxPerSec));
}
