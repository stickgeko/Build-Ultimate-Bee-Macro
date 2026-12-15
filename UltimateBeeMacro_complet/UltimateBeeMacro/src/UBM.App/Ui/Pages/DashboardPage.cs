using System.Windows;
using System.Windows.Controls;
using UBM.Core.Engine;

namespace UBM.App.Ui.Pages;

public sealed class DashboardPage : PageBase
{
    public DashboardPage(AppHost h) : base(h) { }
    public override string Title => "Dashboard";
    private readonly TextBlock _state = UiK.Label("", 22, UiK.Text, true), _uptime = UiK.Label("", 14), _farm = UiK.Label("", 14), _field = UiK.Label("", 14), _tokens = UiK.Label("", 14),
        _spr = UiK.Label("", 14), _plant = UiK.Label("", 14), _fps = UiK.Label("", 14), _res = UiK.Label("", 14), _goal = UiK.Label("", 14), _hist = UiK.Label("", 12, UiK.Muted);
    private readonly Spark _cpu = new() { MaxValue = 50 }, _tok = new() { MaxValue = 10 };
    private readonly StackPanel _modules = new();
    private int _lastTokens; private double _farmSeconds;

    public override UIElement Build()
    {
        var root = new StackPanel();
        root.Children.Add(Header("Dashboard", Loc.L("Vue d'ensemble : ce que fait la macro en ce moment.", "Overview: what the macro is doing right now.")));
        root.Children.Add(UiK.Card(UiK.V(_state, UiK.Row(
            UiK.Btn(Loc.L("▶ Démarrer", "▶ Start"), () => { if (!H.Start()) H.Notifications.Notify("Engine", Loc.L("Démarrage impossible dans l'état actuel.", "Cannot start in the current state.")); }, UiK.Ok),
            UiK.Btn(Loc.L("⏸ Pause", "⏸ Pause"), () => H.Pause(), UiK.Warn),
            UiK.Btn(Loc.L("■ Arrêter", "■ Stop"), async () => await H.StopAsync(), UiK.Blue),
            UiK.Btn(Loc.L("⛔ ARRÊT D'URGENCE", "⛔ EMERGENCY STOP"), () => H.EmergencyStop(), UiK.Danger),
            UiK.Btn(Loc.L("↺ Paramètres par défaut", "↺ Default settings"), () => { H.ResetCurrentToDefaults(); }, UiK.Violet)))));
        var grid = new UniformGrid { Columns = 2 };
        foreach (var l in new[] { _uptime, _farm, _field, _goal, _tokens, _spr, _plant, _fps, _res }) { l.Margin = new Thickness(0, 3, 12, 3); grid.Children.Add(l); }
        root.Children.Add(UiK.Card(grid, Loc.L("Session en cours", "Current session")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Label("CPU %", 11, UiK.Muted), _cpu, new Border { Height = 8 }, UiK.Label(Loc.L("Tokens collectés / 2 s", "Tokens collected / 2 s"), 11, UiK.Muted), _tok), Loc.L("Temps réel", "Real time")));
        root.Children.Add(UiK.Card(_modules, Loc.L("État des modules", "Module status")));
        root.Children.Add(UiK.Card(_hist, Loc.L("Historique des sessions", "Session history")));
        return root;
    }

    private int _tick;
    public override void Refresh()
    {
        var st = H.Engine.State; _state.Text = st.ToString().ToUpperInvariant(); _state.Foreground = UiK.StatusBrush(st.ToString());
        var up = H.Engine.StartedUtc is { } s && st != EngineState.Idle && st != EngineState.Stopped ? DateTime.UtcNow - s : TimeSpan.Zero;
        _uptime.Text = Loc.L("Temps de fonctionnement : ", "Uptime: ") + up.ToString(@"hh\:mm\:ss");
        if (st == EngineState.Running) _farmSeconds += 0.5; else if (st == EngineState.Idle) _farmSeconds = 0;
        _farm.Text = Loc.L("Temps de farm : ", "Farm time: ") + TimeSpan.FromSeconds(_farmSeconds).ToString(@"hh\:mm\:ss");
        _field.Text = Loc.L("Champ : ", "Field: ") + (H.World.CurrentField ?? H.Shared.TargetField ?? H.Current.Farm.PreferredField);
        _goal.Text = Loc.L("Profil : ", "Profile: ") + H.Current.Name;
        _tokens.Text = Loc.L("Tokens collectés : ", "Tokens collected: ") + H.Shared.TokensCollected;
        _spr.Text = Loc.L("Sprinklers placés : ", "Sprinklers placed: ") + H.Shared.SprinklersPlaced + (H.Shared.FailedSprinklerPlacements > 0 ? $" ({H.Shared.FailedSprinklerPlacements} " + Loc.L("ratés)", "failed)") : "");
        _plant.Text = Loc.L("Planters actifs : ", "Active planters: ") + H.Planters.Manager.States.Count(x => x.IsGrowing);
        _fps.Text = Loc.L("Analyse visuelle : ", "Vision analysis: ") + (H.VisionRunning ? $"{H.CurrentFps} FPS ({H.Vision.LastAnalysisMs:0} ms)" : Loc.L("arrêtée", "stopped"));
        _res.Text = $"CPU {H.Cpu:0}%  ·  RAM {H.RamMb:0} Mo";
        if (++_tick % 4 == 0) { _cpu.Push(H.Cpu); _tok.Push(H.Shared.TokensCollected - _lastTokens); _lastTokens = H.Shared.TokensCollected; }
        _modules.Children.Clear();
        foreach (var m in H.Engine.Modules)
        {
            var s2 = H.Engine.Status().FirstOrDefault(x => x.Name == m.Name);
            var state = !m.Enabled ? "Disabled" : s2?.State.ToString() ?? "Idle";
            _modules.Children.Add(UiK.Row(UiK.Badge(state, UiK.StatusBrush(state)), m.Availability != Availability.Ready ? UiK.Badge(m.Availability == Availability.NeedsCalibration ? Loc.L("à calibrer", "needs calibration") : Loc.L("indisponible", "unavailable"), UiK.StatusBrush(m.Availability.ToString())) : new Border(),
                UiK.Label($"{m.Name}  ·  ticks {s2?.Ticks}  ·  " + Loc.L("erreurs ", "errors ") + s2?.TotalErrors + (s2?.LastError != null ? "  (" + s2.LastError + ")" : ""), 12.5, UiK.Muted)));
        }
        var recent = H.Stats.Sessions.OrderByDescending(x => x.StartUtc).Take(8).Select(x => $"{x.StartUtc.ToLocalTime():dd/MM HH:mm}  ·  {x.Profile}  ·  {x.Duration:hh\\:mm\\:ss}  ·  tokens {x.TokensCollected}  ·  sprinklers {x.SprinklersPlaced}  ·  err {x.Errors}");
        _hist.Text = H.Stats.Sessions.Count == 0 ? Loc.L("Aucune session.", "No sessions yet.") : string.Join("\n", recent);
    }
}
