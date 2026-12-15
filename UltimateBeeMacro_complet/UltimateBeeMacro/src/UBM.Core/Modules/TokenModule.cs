using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Tokens;
using UBM.Core.Vision;

namespace UBM.Core.Modules;

/// <summary>Ramasse les tokens prioritaires puis rend la main au farm. Durée maximale par token + limite de tentatives = pas de boucle infinie.</summary>
public sealed class TokenModule : IMacroModule
{
    private readonly Func<Profile> _profile; private readonly SharedState _shared; private readonly MovementController _move;
    private TokenPrioritizer? _prio; private TokenSettings? _forSettings;
    public double MaxWalkSeconds { get; set; } = 3;
    public TokenModule(Func<Profile> profile, SharedState shared, Input.IInputSimulator input) { _profile = profile; _shared = shared; _move = new MovementController(input); }
    public string Name => "Tokens"; public int Priority => 30; public TimeSpan TickInterval => TimeSpan.FromMilliseconds(100);
    public bool Enabled { get; set; } = true;

    public async Task TickAsync(ModuleContext ctx, CancellationToken ct)
    {
        var p = _profile(); if (!p.Tokens.Enabled || ctx.World.PlayerPosition is not { } me) return;
        if (_prio == null || !ReferenceEquals(_forSettings, p.Tokens)) { _prio = new TokenPrioritizer(p.Tokens); _forSettings = p.Tokens; }
        var pick = _prio.PickNext(ctx.World.Detections, me, ctx.World.NowUtc);
        if (pick == null) return;
        var lease = ctx.Arbiter.TryAcquire(Name, Priority, Resource.Movement | Resource.Keyboard);
        if (lease == null) return;
        try
        {
            _move.SpeedPxPerSec = p.Farm.PlayerSpeedPxPerSec;
            _prio.RecordAttempt(pick.Id);
            var keys = Direction.KeysToward(me, pick.Position, 10);
            if (keys.Count == 0) return;
            var dur = TimeSpan.FromSeconds(Math.Min(MaxWalkSeconds, _move.TimeFor(me.DistanceTo(pick.Position)).TotalSeconds));
            await _move.HoldAsync(keys, dur, lease, ct);
            await Task.Delay(60, ct);
            if (!ctx.World.Detections.Any(d => d.Id == pick.Id)) { _shared.TokensCollected++; _prio.Forget(pick.Id); }
        }
        finally { ctx.Arbiter.Release(lease); }
    }
}
