using System.Windows;
using System.Windows.Controls;
using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Modules;
using UBM.Core.Vision;

namespace UBM.App.Ui.Pages;

public sealed class MacroPage : PageBase
{
    public MacroPage(AppHost h) : base(h) { }
    public override string Title => "Macro";
    private readonly TextBlock _recInfo = UiK.Label("", 12.5, UiK.Muted); private List<UBM.Core.Extras.RecordedEvent> _loaded = new(); private CancellationTokenSource? _play;
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Macro", Loc.L("Motif de farm, déplacements et enregistreur de macro.", "Farm pattern, movement and macro recorder.")));
        root.Children.Add(UiK.Card(PropertyPanel.Build(H.Current.Farm, "Farm", Changed, new() { ["Farm.MovementPattern"] = FarmPatterns.Names }, new[] { "MovementPattern", "PatternSize", "SecondsPerUnit", "PlayerSpeedPxPerSec", "HoldClick", "MaxStuckSeconds" }), Loc.L("Farm", "Farm")));
        root.Children.Add(UiK.Card(UiK.V(
            UiK.Label(Loc.L("Enregistre vos touches/clics réels puis les rejoue. Pendant l'enregistrement, tout ce que la macro (ou vous) envoyez est capturé.", "Records real key/clicks and replays them. While recording, everything sent is captured."), 12, UiK.Muted), new Border { Height = 8 },
            UiK.Row(UiK.Btn("● " + Loc.L("Enregistrer", "Record"), () => { H.Input.Start(); _recInfo.Text = Loc.L("Enregistrement…", "Recording…"); }, UiK.Danger),
                UiK.Btn("■ " + Loc.L("Stop enreg.", "Stop rec."), () => { H.Input.Stop(); _loaded = H.Input.Events.ToList(); _recInfo.Text = $"{_loaded.Count} " + Loc.L("événements", "events"); }, UiK.Blue),
                UiK.Btn("▶ " + Loc.L("Rejouer", "Play"), async () => { if (_loaded.Count == 0) return; _play?.Cancel(); _play = new(); await UBM.Core.Extras.MacroPlayer.PlayAsync(_loaded, H.Input, 1.0, 1, _play.Token); }, UiK.Ok),
                UiK.Btn("⏹ " + Loc.L("Stop lecture", "Stop playback"), () => _play?.Cancel(), UiK.Warn),
                UiK.Btn(Loc.L("Enregistrer fichier", "Save file"), SaveMacro, UiK.Violet), UiK.Btn(Loc.L("Charger fichier", "Load file"), LoadMacro, UiK.Violet)), _recInfo), Loc.L("Macro Recorder", "Macro Recorder")));
        return root;
    }
    private void SaveMacro() { var d = new Microsoft.Win32.SaveFileDialog { Filter = "Macro (*.json)|*.json" }; if (d.ShowDialog() == true) File.WriteAllText(d.FileName, UBM.Core.Extras.MacroPlayer.Serialize(_loaded)); }
    private void LoadMacro() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Macro (*.json)|*.json" }; if (d.ShowDialog() == true) { _loaded = UBM.Core.Extras.MacroPlayer.Deserialize(File.ReadAllText(d.FileName)); _recInfo.Text = $"{_loaded.Count} " + Loc.L("événements chargés", "events loaded"); } }
}

public sealed class FieldPage : PageBase
{
    public static readonly string[] Fields = { "Sunflower", "Dandelion", "Mushroom", "Blue Flower", "Clover", "Spider", "Strawberry", "Bamboo", "Pineapple", "Stump", "Cactus", "Pumpkin", "Pine Tree", "Rose", "Mountain Top", "Coconut", "Pepper" };
    public FieldPage(AppHost h) : base(h) { }
    public override string Title => "Field Manager";
    private readonly StackPanel _editor = new(); private string _sel = "";
    public override UIElement Build()
    {
        _sel = H.Current.Farm.PreferredField;
        var root = new StackPanel(); root.Children.Add(Header("Field Manager", Loc.L("Champ préféré et limites de chaque champ (calibration).", "Preferred field and per-field bounds (calibration).")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Choice(Fields, _sel, f => { H.Current.Farm.PreferredField = f; _sel = f; Changed(); RenderBounds(); }), new Border { Height = 6 }, UiK.Check(Loc.L("Sélection automatique (non implémentée)", "Auto select (not implemented)"), false, _ => { }), UiK.Label(Docs.Get("Farm.AutoSelectField"), 11.5, UiK.Muted)), Loc.L("Champ préféré", "Preferred field")));
        root.Children.Add(UiK.Card(_editor, Loc.L("Limites du champ sélectionné", "Selected field bounds"))); RenderBounds(); return root;
    }
    private void RenderBounds()
    {
        _editor.Children.Clear(); var has = H.Current.Fields.TryGetValue(_sel, out var b);
        _editor.Children.Add(UiK.Row(UiK.Badge(has ? Loc.L("calibré", "calibrated") : Loc.L("non calibré", "not calibrated"), has ? UiK.Ok : UiK.Warn), UiK.Label(_sel, 14, UiK.Text, true)));
        _editor.Children.Add(UiK.Label(Loc.L("Les limites sont dans le repère de l'image capturée (pixels). Placez votre personnage dans un coin du champ puis cliquez sur le bouton correspondant (la vision doit tourner et détecter la position du joueur), ou saisissez les valeurs.", "Bounds are in captured-image pixels. Put your character in a corner of the field and click the matching button (vision must be running), or type values."), 12, UiK.Muted));
        var cur = b ?? new FieldBounds(0, 0, 0, 0); double minX = cur.MinX, minY = cur.MinY, maxX = cur.MaxX, maxY = cur.MaxY;
        void Save() { if (maxX > minX && maxY > minY) { H.Current.Fields[_sel] = new FieldBounds(minX, minY, maxX, maxY); Changed(); } }
        double P(string s, double d) => double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
        _editor.Children.Add(UiK.Row(UiK.Label("MinX", 12), UiK.Input(minX.ToString(System.Globalization.CultureInfo.InvariantCulture), s => { minX = P(s, minX); Save(); }, 70), UiK.Label("  MinY", 12), UiK.Input(minY.ToString(System.Globalization.CultureInfo.InvariantCulture), s => { minY = P(s, minY); Save(); }, 70),
            UiK.Label("  MaxX", 12), UiK.Input(maxX.ToString(System.Globalization.CultureInfo.InvariantCulture), s => { maxX = P(s, maxX); Save(); }, 70), UiK.Label("  MaxY", 12), UiK.Input(maxY.ToString(System.Globalization.CultureInfo.InvariantCulture), s => { maxY = P(s, maxY); Save(); }, 70)));
        _editor.Children.Add(UiK.Row(
            UiK.Btn(Loc.L("Coin haut-gauche = position joueur", "Top-left = player position"), () => { if (H.World.PlayerPosition is { } p) { minX = p.X; minY = p.Y; Save(); RenderBounds(); } else H.Notifications.Notify("Fields", Loc.L("Position joueur inconnue : lancez la vision.", "Player position unknown: start vision.")); }, UiK.Violet),
            UiK.Btn(Loc.L("Coin bas-droit = position joueur", "Bottom-right = player position"), () => { if (H.World.PlayerPosition is { } p) { maxX = p.X; maxY = p.Y; Save(); RenderBounds(); } else H.Notifications.Notify("Fields", Loc.L("Position joueur inconnue : lancez la vision.", "Player position unknown: start vision.")); }, UiK.Violet),
            UiK.Btn(Loc.L("Effacer", "Clear"), () => { H.Current.Fields.Remove(_sel); Changed(); RenderBounds(); }, UiK.Danger)));
    }
}

public sealed class SprinklerPage : PageBase
{
    public SprinklerPage(AppHost h) : base(h) { }
    public override string Title => "Sprinklers";
    private readonly Canvas _preview = new() { Width = 320, Height = 220, Background = UiK.Panel2 };
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Sprinklers", Loc.L("Placement intelligent, vérifié visuellement.", "Smart placement, visually verified.")));
        root.Children.Add(UiK.Card(PropertyPanel.Build(H.Current.Sprinklers, "Sprinklers", () => { Changed(); Draw(); }), Loc.L("Comportement", "Behaviour")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Label(Loc.L("Aperçu des positions (champ proportionnel — nécessite un champ calibré pour agir).", "Position preview (proportional — needs a calibrated field to act)."), 12, UiK.Muted), new Border { Height = 6 }, _preview), Loc.L("Aperçu", "Preview")));
        Draw(); return root;
    }
    private void Draw()
    {
        _preview.Children.Clear(); var pts = SprinklerPlanner.Layout(new FieldBounds(0, 0, 320, 220), H.Current.Sprinklers.Count);
        foreach (var p in pts) { var e = new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = UiK.Blue }; Canvas.SetLeft(e, p.X - 7); Canvas.SetTop(e, p.Y - 7); _preview.Children.Add(e); }
    }
}

public sealed class PlanterPage : PageBase
{
    public PlanterPage(AppHost h) : base(h) { }
    public override string Title => "Planters";
    private readonly StackPanel _list = new(), _state = new(); private string _pl = "Plastic", _fl = "Clover"; private int _gh = 1;
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Planters", Loc.L("Plantation, croissance, récolte, historique.", "Planting, growth, harvest, history.")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Check(Loc.L("Activer les planters", "Enable planters"), H.Current.Planters.Enabled, v => { H.Current.Planters.Enabled = v; Changed(); }), UiK.Label(Docs.Get("Planters.Enabled"), 11.5, UiK.Muted),
            H.Planters.Availability == Availability.Ready ? new Border() : UiK.Row(UiK.Badge(Loc.L("actions de jeu non calibrées", "game actions not calibrated"), UiK.Warn), UiK.Label(Loc.L("Le suivi des temps fonctionne ; poser/récolter dans le jeu nécessite la calibration (non fournie dans cette version).", "Timers work; placing/harvesting in game needs calibration (not provided in this version)."), 12, UiK.Muted))), Loc.L("Général", "General"))); 
        root.Children.Add(UiK.Card(UiK.V(_list, UiK.Row(UiK.Input(_pl, s => _pl = s, 130), UiK.Input(_fl, s => _fl = s, 130), UiK.Input("1", s => int.TryParse(s, out _gh), 50), UiK.Label(Loc.L(" heures", " hours"), 12),
            UiK.Btn("+ " + Loc.L("Ajouter", "Add"), () => { H.Current.Planters.Slots.Add(new PlanterSlot(_pl, _fl, Math.Max(1, _gh))); Changed(); Render(); }, UiK.Ok))), Loc.L("Slots configurés (planter, champ, durée)", "Configured slots (planter, field, duration)")));
        root.Children.Add(UiK.Card(_state, Loc.L("Progression & historique", "Progress & history"))); Render(); return root;
    }
    private void Render()
    {
        _list.Children.Clear();
        foreach (var s in H.Current.Planters.Slots.ToList()) { var slot = s; _list.Children.Add(UiK.Row(UiK.Label($"{s.Planter}  →  {s.Field}  ({s.GrowHours} h)", 13), new Border { Width = 10 }, UiK.Btn("✕", () => { H.Current.Planters.Slots.Remove(slot); Changed(); Render(); }, UiK.Danger))); }
    }
    public override void Refresh()
    {
        _state.Children.Clear(); var now = DateTime.UtcNow;
        foreach (var s in H.Planters.Manager.States) _state.Children.Add(UiK.Label($"{s.Slot.Planter} ({s.Slot.Field}) : " + (s.IsGrowing ? (s.ReadyUtc <= now ? Loc.L("PRÊT", "READY") : Loc.L("prêt dans ", "ready in ") + (s.ReadyUtc!.Value - now).ToString(@"hh\:mm\:ss")) : Loc.L("vide", "empty")), 12.5, UiK.Muted));
        foreach (var e in H.Planters.Manager.History.TakeLast(10)) _state.Children.Add(UiK.Label($"{e.Utc.ToLocalTime():HH:mm}  {e.Kind}  {e.Planter}  {e.Field}", 11.5, UiK.Muted));
    }
}

public sealed class TokenPage : PageBase
{
    public TokenPage(AppHost h) : base(h) { }
    public override string Title => "Token Collection";
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Token Collection", Loc.L("Choisissez quels tokens ramasser et leur priorité.", "Choose which tokens to collect and their priority.")));
        root.Children.Add(UiK.Card(PropertyPanel.Build(H.Current.Tokens, "Tokens", Changed), Loc.L("Paramètres", "Settings")));
        root.Children.Add(UiK.Label(Loc.L("Les types de tokens correspondent aux libellés de vos templates (page AI Vision).", "Token types match your template labels (AI Vision page)."), 12, UiK.Muted)); return root;
    }
}

public sealed class CombatPage : PageBase
{
    public CombatPage(AppHost h) : base(h) { }
    public override string Title => "Combat";
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Combat", Loc.L("Combat contre les ennemis détectés (type de détection : Enemy).", "Fighting detected enemies (detection kind: Enemy).")));
        root.Children.Add(UiK.Card(PropertyPanel.Build(H.Current.Combat, "Combat", Changed), Loc.L("Paramètres", "Settings")));
        root.Children.Add(UiK.Label(Loc.L("Sans détecteur d'ennemis calibré, le module ne fait rien.", "Without a calibrated enemy detector, the module does nothing."), 12, UiK.Muted)); return root;
    }
}

public sealed class HivePage : PageBase
{
    public HivePage(AppHost h) : base(h) { }
    public override string Title => "Hive Manager";
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Hive Manager", Loc.L("Gestion de la ruche.", "Hive management.")));
        root.Children.Add(Unavailable(Loc.L("Non implémenté : le cahier des charges ne précisait pas ses fonctions et aucune ne peut être testée ici. Je préfère ne pas afficher de faux boutons.", "Not implemented: the spec did not define its functions and none can be tested here. No fake buttons are shown.")));
        return root;
    }
}
