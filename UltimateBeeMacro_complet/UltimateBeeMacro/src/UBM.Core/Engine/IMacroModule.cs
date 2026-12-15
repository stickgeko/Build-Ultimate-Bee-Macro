using UBM.Core.Input;
using UBM.Core.Logging;
using UBM.Core.Vision;

namespace UBM.Core.Engine;

public enum ModuleState { Idle, Running, Faulted, Disabled }

/// <summary>Contexte partagé fourni à chaque module à chaque tick.</summary>
public sealed class ModuleContext
{
    public required IInputSimulator Input { get; init; }
    public required ActionArbiter Arbiter { get; init; }
    public required Logger Log { get; init; }
    /// <summary>État courant du moteur (RUNNING, RECOVERING...). Les modules peuvent s'y adapter.</summary>
    public EngineState EngineState { get; internal set; }
    /// <summary>Vue du monde alimentée par la vision (position du joueur, champ courant, détections).</summary>
    public IWorldView World { get; init; } = new NullWorldView();
    /// <summary>Permet à un module de basculer le moteur en RECOVERING puis de revenir en RUNNING.</summary>
    public Func<bool> BeginRecovery { get; internal set; } = () => false;
    public Func<bool> EndRecovery { get; internal set; } = () => false;
    public Action<string, string>? Notify { get; init; }
}

public enum Availability { Ready, NeedsCalibration, NotImplemented }

/// <summary>Un module d'automatisation indépendant (Farm, Sprinklers, Planters, Tokens, Combat, Quêtes...).</summary>
public interface IMacroModule
{
    string Name { get; }
    /// <summary>Priorité d'arbitrage : plus grand = plus prioritaire (ex. Recovery 100, Combat 50, Tokens 30, Farm 10).</summary>
    int Priority { get; }
    TimeSpan TickInterval { get; }
    bool Enabled { get; set; }
    /// <summary>Indicateur pour l'UI : prêt, à calibrer ou indisponible (aucun bouton décoratif).</summary>
    Availability Availability => Availability.Ready;
    Task TickAsync(ModuleContext ctx, CancellationToken ct);
    /// <summary>Appelé à l'arrêt/pause pour relâcher proprement ses entrées.</summary>
    void OnStopped(ModuleContext ctx) { }
}
