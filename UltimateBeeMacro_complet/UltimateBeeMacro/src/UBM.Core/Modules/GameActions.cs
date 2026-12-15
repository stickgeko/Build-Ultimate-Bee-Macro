namespace UBM.Core.Modules;

/// <summary>Actions de haut niveau dépendant du jeu (marche vers un champ, planters, récolte). Implémentées après calibration vision.</summary>
public interface IGameActions
{
    bool IsConfigured { get; }
    Task<bool> WalkToFieldAsync(string field, CancellationToken ct);
    Task<bool> PlacePlanterAsync(string planter, string field, CancellationToken ct);
    Task<bool> HarvestPlanterAsync(string planter, string field, CancellationToken ct);
}

/// <summary>Par défaut : rien n'est configuré, l'UI affiche « non configuré » au lieu de faire semblant.</summary>
public sealed class NotConfiguredGameActions : IGameActions
{
    public bool IsConfigured => false;
    public Task<bool> WalkToFieldAsync(string f, CancellationToken ct) => Task.FromResult(false);
    public Task<bool> PlacePlanterAsync(string p, string f, CancellationToken ct) => Task.FromResult(false);
    public Task<bool> HarvestPlanterAsync(string p, string f, CancellationToken ct) => Task.FromResult(false);
}

/// <summary>État partagé entre modules (champ cible, déplacement en cours).</summary>
public sealed class SharedState
{
    private volatile string? _target;
    public string? TargetField { get => _target; set => _target = value; }
    public volatile bool MovementCommanded;
    public int TokensCollected; public int SprinklersPlaced; public int FailedSprinklerPlacements; public int Recoveries; public int FightsWon;
    public DateTime? LastSprinklerUtc;
}
