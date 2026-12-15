using UBM.Core.Config;
using UBM.Core.Engine;

namespace UBM.Core.Modules;

public sealed class PlanterState
{
    public required PlanterSlot Slot { get; init; }
    public DateTime? PlantedUtc { get; set; }
    public DateTime? ReadyUtc => PlantedUtc?.AddHours(Slot.GrowHours);
    public bool IsGrowing => PlantedUtc != null;
}
public sealed record PlanterEvent(DateTime Utc, string Planter, string Field, string Kind);

/// <summary>Logique pure des planters : jamais deux plantations sur le même slot, récolte seulement quand prêt, historique, notifications.</summary>
public sealed class PlanterManager
{
    private readonly List<PlanterState> _states = new();
    public List<PlanterEvent> History { get; } = new();
    public event Action<PlanterState>? BecameReady;
    private readonly HashSet<PlanterState> _notified = new();

    public void Configure(IEnumerable<PlanterSlot> slots)
    {
        foreach (var s in slots) if (!_states.Any(x => x.Slot == s)) _states.Add(new PlanterState { Slot = s });
        _states.RemoveAll(st => !slots.Contains(st.Slot));
    }
    public IReadOnlyList<PlanterState> States => _states;

    public PlanterState? NextToPlant() => _states.FirstOrDefault(s => !s.IsGrowing);
    public bool Plant(PlanterState s, DateTime nowUtc)
    {
        if (s.IsGrowing) return false;    // évite les placements inutiles
        s.PlantedUtc = nowUtc; _notified.Remove(s); History.Add(new(nowUtc, s.Slot.Planter, s.Slot.Field, "plant")); return true;
    }
    public IReadOnlyList<PlanterState> Ready(DateTime nowUtc)
    {
        var r = _states.Where(s => s.ReadyUtc is { } t && t <= nowUtc).ToList();
        foreach (var s in r) if (_notified.Add(s)) BecameReady?.Invoke(s);
        return r;
    }
    public bool Harvest(PlanterState s, DateTime nowUtc)
    {
        if (s.ReadyUtc is not { } t || t > nowUtc) return false;   // jamais de récolte prématurée
        s.PlantedUtc = null; _notified.Remove(s); History.Add(new(nowUtc, s.Slot.Planter, s.Slot.Field, "harvest")); return true;
    }
    public DateTime? NextReadyUtc => _states.Where(s => s.ReadyUtc != null).Select(s => s.ReadyUtc!.Value).DefaultIfEmpty().Min() is var m && m == default ? null : m;
}

public sealed class PlanterModule : IMacroModule
{
    private readonly Func<Profile> _profile; private readonly IGameActions _actions; public PlanterManager Manager { get; } = new();
    public PlanterModule(Func<Profile> profile, IGameActions? actions = null) { _profile = profile; _actions = actions ?? new NotConfiguredGameActions(); }
    public string Name => "Planters"; public int Priority => 25; public TimeSpan TickInterval => TimeSpan.FromSeconds(1);
    public bool Enabled { get; set; } = true;
    public Availability Availability => !_actions.IsConfigured ? Availability.NeedsCalibration : Availability.Ready;

    public async Task TickAsync(ModuleContext ctx, CancellationToken ct)
    {
        var p = _profile().Planters; if (!p.Enabled) return;
        Manager.Configure(p.Slots);
        Manager.BecameReady -= OnReady; Manager.BecameReady += OnReady; _ctx = ctx;
        var now = DateTime.UtcNow;
        var ready = Manager.Ready(now);
        if (!_actions.IsConfigured) return;                       // visible comme « non configuré » dans l'UI
        var lease = ctx.Arbiter.TryAcquire(Name, Priority, Resource.Movement | Resource.Keyboard | Resource.Mouse);
        if (lease == null) return;
        try
        {
            foreach (var s in ready)
                if (await _actions.HarvestPlanterAsync(s.Slot.Planter, s.Slot.Field, ct) && Manager.Harvest(s, now)) ctx.Log.Info(Name, $"Récolté {s.Slot.Planter} ({s.Slot.Field})");
            var next = Manager.NextToPlant();
            if (next != null && await _actions.PlacePlanterAsync(next.Slot.Planter, next.Slot.Field, ct)) { Manager.Plant(next, DateTime.UtcNow); ctx.Log.Info(Name, $"Planté {next.Slot.Planter} ({next.Slot.Field})"); }
        }
        finally { ctx.Arbiter.Release(lease); }
    }
    private ModuleContext? _ctx;
    private void OnReady(PlanterState s) => _ctx?.Notify?.Invoke("Planters", $"{s.Slot.Planter} prêt à récolter ({s.Slot.Field})");
}
