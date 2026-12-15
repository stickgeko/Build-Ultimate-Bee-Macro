namespace UBM.Core.Engine;

[Flags]
public enum Resource { None = 0, Movement = 1, Camera = 2, Keyboard = 4, Mouse = 8, Inventory = 16 }

/// <summary>Bail sur des ressources d'entrée. Un bail révoqué doit être abandonné par son détenteur.</summary>
public sealed class Lease
{
    internal Lease(string owner, int priority, Resource res) { Owner = owner; Priority = priority; Resources = res; }
    public string Owner { get; }
    public int Priority { get; }
    public Resource Resources { get; }
    public bool IsRevoked { get; internal set; }
    public bool IsReleased { get; internal set; }
    public bool IsActive => !IsRevoked && !IsReleased;
}

/// <summary>
/// Gestionnaire de priorités : deux modules ne peuvent pas piloter la même ressource en même temps.
/// Un module de priorité strictement supérieure préempte (révoque) les baux en conflit ; à priorité égale ou
/// inférieure la demande est refusée. Les actions sur des ressources disjointes restent simultanées.
/// </summary>
public sealed class ActionArbiter
{
    private readonly object _lock = new();
    private readonly List<Lease> _active = new();

    public Lease? TryAcquire(string owner, int priority, Resource resources)
    {
        lock (_lock)
        {
            var conflicts = _active.Where(l => l.IsActive && (l.Resources & resources) != 0 && l.Owner != owner).ToList();
            if (conflicts.Any(c => c.Priority >= priority)) return null;
            foreach (var c in conflicts) { c.IsRevoked = true; _active.Remove(c); }
            // Un même propriétaire qui redemande remplace son ancien bail.
            foreach (var own in _active.Where(l => l.Owner == owner).ToList()) { own.IsReleased = true; _active.Remove(own); }
            var lease = new Lease(owner, priority, resources);
            _active.Add(lease);
            return lease;
        }
    }

    public void Release(Lease? lease)
    {
        if (lease == null) return;
        lock (_lock) { lease.IsReleased = true; _active.Remove(lease); }
    }

    public void RevokeAll()
    {
        lock (_lock) { foreach (var l in _active) l.IsRevoked = true; _active.Clear(); }
    }

    public IReadOnlyList<Lease> Active() { lock (_lock) return _active.ToList(); }
}
