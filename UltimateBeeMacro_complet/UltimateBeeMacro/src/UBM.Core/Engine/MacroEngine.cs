using UBM.Core.Input;
using UBM.Core.Logging;
using UBM.Core.Vision;

namespace UBM.Core.Engine;

public enum EngineState { Idle, Running, Paused, Stopped, Recovering, Error }

public sealed class ModuleStatus
{
    public string Name { get; init; } = "";
    public ModuleState State { get; set; } = ModuleState.Idle;
    public int ConsecutiveErrors { get; set; }
    public int TotalErrors { get; set; }
    public long Ticks { get; set; }
    public string? LastError { get; set; }
}

/// <summary>
/// Moteur central : machine à états IDLE/RUNNING/PAUSED/STOPPED/RECOVERING/ERROR, une boucle isolée par module,
/// isolation des erreurs (un module qui plante est mis en Faulted sans affecter les autres), arrêt d'urgence.
/// </summary>
public sealed class MacroEngine
{
    private static readonly Dictionary<EngineState, EngineState[]> Allowed = new()
    {
        [EngineState.Idle] = new[] { EngineState.Running, EngineState.Stopped },
        [EngineState.Running] = new[] { EngineState.Paused, EngineState.Stopped, EngineState.Recovering, EngineState.Error },
        [EngineState.Paused] = new[] { EngineState.Running, EngineState.Stopped },
        [EngineState.Recovering] = new[] { EngineState.Running, EngineState.Stopped, EngineState.Error },
        [EngineState.Stopped] = new[] { EngineState.Running, EngineState.Idle },
        [EngineState.Error] = new[] { EngineState.Stopped, EngineState.Idle, EngineState.Running },
    };

    private readonly List<IMacroModule> _modules = new();
    private readonly Dictionary<string, ModuleStatus> _status = new();
    private readonly object _lock = new();
    private readonly ModuleContext _ctx;
    private readonly Logger _log;
    private readonly IInputSimulator _input;
    private CancellationTokenSource? _cts;
    private List<Task> _tasks = new();
    private volatile EngineState _state = EngineState.Idle;

    public int MaxConsecutiveErrors { get; set; } = 5;
    public EngineState State => _state;
    public DateTime? StartedUtc { get; private set; }
    public event Action<EngineState, EngineState>? StateChanged;

    public MacroEngine(IInputSimulator input, Logger log, ActionArbiter? arbiter = null, IWorldView? world = null, Action<string, string>? notify = null)
    {
        _input = input; _log = log;
        _ctx = new ModuleContext { Input = input, Log = log, Arbiter = arbiter ?? new ActionArbiter(), World = world ?? new NullWorldView(), Notify = notify };
        _ctx.BeginRecovery = BeginRecovery; _ctx.EndRecovery = EndRecovery;
    }

    public ActionArbiter Arbiter => _ctx.Arbiter;

    public void Register(IMacroModule m)
    {
        lock (_lock)
        {
            if (_state == EngineState.Running) throw new InvalidOperationException("Enregistrer les modules avant Start.");
            _modules.Add(m);
            _status[m.Name] = new ModuleStatus { Name = m.Name };
        }
    }

    public IReadOnlyList<ModuleStatus> Status() { lock (_lock) return _status.Values.Select(s => new ModuleStatus
    { Name = s.Name, State = s.State, ConsecutiveErrors = s.ConsecutiveErrors, TotalErrors = s.TotalErrors, Ticks = s.Ticks, LastError = s.LastError }).ToList(); }

    private bool TryTransition(EngineState next)
    {
        lock (_lock)
        {
            var prev = _state;
            if (prev == next) return true;
            if (!Allowed[prev].Contains(next)) { _log.Warn("Engine", $"Transition refusée {prev} -> {next}"); return false; }
            _state = next; _ctx.EngineState = next;
            _log.Info("Engine", $"{prev} -> {next}");
            StateChanged?.Invoke(prev, next);
            return true;
        }
    }

    public bool Start()
    {
        lock (_lock)
        {
            if (!TryTransition(EngineState.Running)) return false;
            StartedUtc ??= DateTime.UtcNow;
            foreach (var st in _status.Values) { st.State = ModuleState.Idle; st.ConsecutiveErrors = 0; }   // un redémarrage donne une nouvelle chance aux modules en panne
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _tasks = _modules.Select(m => Task.Run(() => RunModuleAsync(m, ct))).ToList();
            return true;
        }
    }

    public bool Pause()
    {
        if (!TryTransition(EngineState.Paused)) return false;
        _input.ReleaseAll();
        return true;
    }

    public bool Resume() => TryTransition(EngineState.Running);

    public bool BeginRecovery() => TryTransition(EngineState.Recovering);
    public bool EndRecovery() => TryTransition(EngineState.Running);

    /// <summary>Arrêt normal : annule les boucles, attend leur fin, relâche les entrées.</summary>
    public async Task<bool> StopAsync()
    {
        if (!TryTransition(EngineState.Stopped)) return false;
        await ShutdownAsync();
        return true;
    }

    /// <summary>Arrêt d'urgence : synchrone, relâche immédiatement les entrées AVANT d'attendre les modules.</summary>
    public void EmergencyStop()
    {
        _log.Warn("Engine", "ARRÊT D'URGENCE");
        _cts?.Cancel();
        _ctx.Arbiter.RevokeAll();
        _input.ReleaseAll();
        lock (_lock) { if (_state != EngineState.Stopped && Allowed[_state].Contains(EngineState.Stopped)) TryTransition(EngineState.Stopped); }
        try { Task.WaitAll(_tasks.ToArray(), TimeSpan.FromSeconds(2)); } catch (AggregateException) { }
        _input.ReleaseAll();
    }

    public bool Reset() { var ok = TryTransition(EngineState.Idle); if (ok) StartedUtc = null; return ok; }
    public IReadOnlyList<IMacroModule> Modules { get { lock (_lock) return _modules.ToList(); } }

    private async Task ShutdownAsync()
    {
        _cts?.Cancel();
        try { await Task.WhenAll(_tasks).WaitAsync(TimeSpan.FromSeconds(5)); } catch { /* annulation/timeout attendus */ }
        _ctx.Arbiter.RevokeAll();
        foreach (var m in _modules) { try { m.OnStopped(_ctx); } catch (Exception e) { _log.Error(m.Name, "OnStopped: " + e.Message); } }
        _input.ReleaseAll();
    }

    private async Task RunModuleAsync(IMacroModule m, CancellationToken ct)
    {
        var st = _status[m.Name];
        st.State = ModuleState.Running;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (_state == EngineState.Paused || !m.Enabled) { st.State = m.Enabled ? ModuleState.Running : ModuleState.Disabled; await Task.Delay(50, ct); continue; }
                if (st.State == ModuleState.Faulted) { await Task.Delay(250, ct); continue; }
                st.State = ModuleState.Running;
                await m.TickAsync(_ctx, ct);
                st.Ticks++; st.ConsecutiveErrors = 0;
                await Task.Delay(m.TickInterval, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception e)
            {
                st.ConsecutiveErrors++; st.TotalErrors++; st.LastError = e.Message;
                _log.Error(m.Name, $"Erreur ({st.ConsecutiveErrors}/{MaxConsecutiveErrors}) : {e.Message}");
                if (st.ConsecutiveErrors >= MaxConsecutiveErrors)
                {
                    st.State = ModuleState.Faulted;
                    _log.Error(m.Name, "Module désactivé après erreurs répétées ; les autres modules continuent.");
                }
                else { try { await Task.Delay(TimeSpan.FromMilliseconds(100 * st.ConsecutiveErrors), ct); } catch (OperationCanceledException) { break; } }
            }
        }
    }
}
