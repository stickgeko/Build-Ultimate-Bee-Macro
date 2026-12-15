using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Input;

namespace UBM.Core.Modules;

/// <summary>Farm : exécute le motif configuré en boucle, maintient le clic de l'outil, rejoint le champ cible si besoin.</summary>
public sealed class FarmModule : IMacroModule
{
    public const int PriorityValue = 10;
    private readonly Func<Profile> _profile; private readonly SharedState _shared; private readonly IGameActions _actions; private readonly MovementController _move;
    private IEnumerator<MoveStep>? _steps; private string _patternKey = "";
    private bool _clicking;

    public FarmModule(Func<Profile> profile, SharedState shared, IInputSimulator input, IGameActions? actions = null)
    { _profile = profile; _shared = shared; _actions = actions ?? new NotConfiguredGameActions(); _move = new MovementController(input); }

    public string Name => "Farm";
    public int Priority => PriorityValue;
    public TimeSpan TickInterval => TimeSpan.FromMilliseconds(5);
    public bool Enabled { get; set; } = true;

    public async Task TickAsync(ModuleContext ctx, CancellationToken ct)
    {
        var f = _profile().Farm;
        var lease = ctx.Arbiter.TryAcquire(Name, Priority, Resource.Movement | Resource.Keyboard | Resource.Mouse);
        if (lease == null) { _shared.MovementCommanded = false; _clicking = false; return; }   // un module plus prioritaire travaille
        try
        {
            var target = _shared.TargetField ?? f.PreferredField;
            if (_actions.IsConfigured && ctx.World.CurrentField != null && ctx.World.CurrentField != target)
            {
                ctx.Log.Info(Name, $"Déplacement vers {target} (actuellement {ctx.World.CurrentField})");
                _shared.MovementCommanded = true;
                if (!await _actions.WalkToFieldAsync(target, ct)) await Task.Delay(500, ct);
                return;
            }
            if (f.HoldClick && !_clicking) { ctx.Input.MouseDown(MouseButton.Left); _clicking = true; }
            _move.SpeedPxPerSec = f.PlayerSpeedPxPerSec;
            var key = $"{f.MovementPattern}|{f.PatternSize}|{f.SecondsPerUnit}";
            if (_steps == null || key != _patternKey)
            { _patternKey = key; _steps = FarmPatterns.Generate(f.MovementPattern, f.PatternSize, f.SecondsPerUnit).GetEnumerator(); }
            if (!_steps.MoveNext())
            { _steps = FarmPatterns.Generate(f.MovementPattern, f.PatternSize, f.SecondsPerUnit, Environment.TickCount).GetEnumerator(); if (!_steps.MoveNext()) return; }
            _shared.MovementCommanded = true;
            await _move.HoldAsync(_steps.Current.Keys, TimeSpan.FromSeconds(_steps.Current.Seconds), lease, ct);
        }
        finally
        {
            _shared.MovementCommanded = false;
            if (!lease.IsActive && _clicking) { ctx.Input.MouseUp(MouseButton.Left); _clicking = false; }
            ctx.Arbiter.Release(lease);
        }
    }

    public void OnStopped(ModuleContext ctx) { _clicking = false; _steps = null; _shared.MovementCommanded = false; }
}
