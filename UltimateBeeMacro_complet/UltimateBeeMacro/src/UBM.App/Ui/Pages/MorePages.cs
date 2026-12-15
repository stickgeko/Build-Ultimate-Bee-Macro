using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using UBM.Core.Config;
using UBM.Core.Extras;
using UBM.Core.Logging;
using UBM.Core.Modules;
using UBM.Core.Vision;

namespace UBM.App.Ui.Pages;

public sealed class QuestPage : PageBase
{
    public QuestPage(AppHost h) : base(h) { }
    public override string Title => "Quests";
    private readonly StackPanel _list = new(); private string _id = "", _giver = "", _res = ""; private double _target = 100;
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Quests", Loc.L("Suivi des quêtes, priorités et champ adapté.", "Quest tracking, priorities and matching field.")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Label(Loc.L("La lecture visuelle automatique des quêtes n'est pas fournie : saisissez-les ici (nom, donneur, ressource, objectif).", "Automatic visual quest reading is not provided: enter them here (name, giver, resource, target)."), 12, UiK.Muted), new Border { Height = 6 },
            UiK.Row(UiK.Input("", s => _id = s, 120), UiK.Input("", s => _giver = s, 120), UiK.Input("", s => _res = s, 120), UiK.Input("100", s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out _target), 70),
                UiK.Btn("+", () => { if (_id.Length > 0) { H.Quests.Manager.Upsert(new Quest { Id = _id, Giver = _giver, Kind = QuestKind.CollectResource, Resource = _res, Target = _target }); Render(); } }, UiK.Ok)),
            UiK.Label(Loc.L("nom · donneur · ressource · objectif", "name · giver · resource · target"), 11, UiK.Muted), new Border { Height = 8 }, _list), Loc.L("Quêtes", "Quests")));
        string prio = string.Join(", ", H.Current.QuestPriority); string map = string.Join("\n", H.Current.QuestFieldMap.Select(kv => kv.Key + "=" + string.Join(",", kv.Value)));
        root.Children.Add(UiK.Card(UiK.V(UiK.Label(Loc.L("Priorité des donneurs (séparés par des virgules, du plus au moins prioritaire)", "Giver priority (comma separated, highest first)"), 12.5, UiK.Text, true),
            UiK.Input(prio, s => { H.Current.QuestPriority = s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(); Changed(); }, 420), new Border { Height = 10 },
            UiK.Label(Loc.L("Ressource → champs (une ligne par ressource : Ressource=Champ1,Champ2)", "Resource → fields (one line per resource: Resource=Field1,Field2)"), 12.5, UiK.Text, true),
            MultiLine(map, s => { var d = new Dictionary<string, List<string>>(); foreach (var line in s.Split('\n', StringSplitOptions.RemoveEmptyEntries)) { var p = line.Split('=', 2); if (p.Length == 2) d[p[0].Trim()] = p[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(); } H.Current.QuestFieldMap = d; Changed(); })), Loc.L("Priorités & champs", "Priorities & fields")));
        Render(); return root;
    }
    public static TextBox MultiLine(string text, Action<string> commit) { var t = new TextBox { Text = text, AcceptsReturn = true, Height = 90, Width = 420, Background = UiK.Panel2, Foreground = UiK.Text, CaretBrush = UiK.Text, BorderBrush = UiK.Border, HorizontalAlignment = HorizontalAlignment.Left, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; t.LostFocus += (_, _) => commit(t.Text); return t; }
    private void Render()
    {
        _list.Children.Clear();
        foreach (var q in H.Quests.Manager.All.ToList())
        {
            var quest = q; var qq = q; double np = q.Progress;
            _list.Children.Add(UiK.Row(UiK.Badge(q.Done ? "OK" : "…", q.Done ? UiK.Ok : UiK.Warn), UiK.Label($"{q.Id} ({q.Giver}) {q.Resource}: {q.Progress}/{q.Target}   ", 12.5),
                UiK.Input(q.Progress.ToString(CultureInfo.InvariantCulture), s => { if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) { H.Quests.Manager.SetProgress(qq.Id, v); } }, 70), new Border { Width = 8 },
                UiK.Btn("↻", Render, UiK.Violet), UiK.Btn("✕", () => { H.Quests.Manager.Remove(qq.Id); Render(); }, UiK.Danger)));
        }
        var next = H.Quests.Manager.Next(H.Current.QuestPriority); _list.Children.Add(UiK.Label(next == null ? Loc.L("Aucune quête active.", "No active quest.") : Loc.L("Objectif prioritaire : ", "Top objective: ") + next.Id + " → " + (H.Quests.Manager.FieldFor(next, H.Current) ?? Loc.L("champ préféré", "preferred field")), 12.5, UiK.Muted));
    }
}

public sealed class AutomationPage : PageBase
{
    public AutomationPage(AppHost h) : base(h) { }
    public override string Title => "Automation";
    private readonly StackPanel _mods = new(), _sched = new(); private string _tn = "Session", _tp = "Default"; private TimeSpan _ts = TimeSpan.FromHours(20), _td = TimeSpan.FromHours(2);
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Automation", Loc.L("Modules, priorités, planification et configuration automatique.", "Modules, priorities, scheduling and auto configuration.")));
        root.Children.Add(UiK.Card(_mods, Loc.L("Modules (activer/désactiver individuellement)", "Modules (toggle individually)")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Label(Loc.L("Propose des réglages selon l'objectif. Ce sont des suggestions, pas des valeurs garanties optimales. Elles remplacent le profil actif (utilisez Profils > Dupliquer avant si besoin).", "Suggests settings for a goal. They are suggestions, not guaranteed optimal. They overwrite the active profile (duplicate it first if needed)."), 12, UiK.Muted), new Border { Height = 6 },
            UiK.Row(UiK.Btn("Balanced", () => Apply(FarmGoal.Balanced)), UiK.Btn("Token focus", () => Apply(FarmGoal.TokenFocus)), UiK.Btn("Safe", () => Apply(FarmGoal.Safe)), UiK.Btn("Low resources", () => Apply(FarmGoal.LowResources)))), "Auto Configuration"));
        root.Children.Add(UiK.Card(UiK.V(UiK.Label(Loc.L("Démarre/arrête automatiquement la macro aux heures choisies (l'application doit rester ouverte).", "Automatically starts/stops the macro at chosen times (the app must stay open)."), 12, UiK.Muted), new Border { Height = 6 },
            UiK.Row(UiK.Input("Session", s => _tn = s, 110), UiK.Input("Default", s => _tp = s, 110), UiK.Input("20:00", s => TimeSpan.TryParse(s, out _ts), 60), UiK.Input("02:00", s => TimeSpan.TryParse(s, out _td), 60),
                UiK.Btn("+", () => { H.Scheduler.Tasks.Add(new ScheduledTask { Name = _tn, Profile = _tp, Start = _ts, Duration = _td }); RenderSched(); }, UiK.Ok)),
            UiK.Label(Loc.L("nom · profil · début (hh:mm) · durée (hh:mm)", "name · profile · start (hh:mm) · duration (hh:mm)"), 11, UiK.Muted), _sched), "Smart Scheduler"));
        RenderSched(); return root;
    }
    private void Apply(FarmGoal g) { var r = AutoConfig.Suggest(H.Current, g); H.Current.Farm = r.Profile.Farm; H.Current.Tokens = r.Profile.Tokens; H.Current.Combat = r.Profile.Combat; H.Current.Vision = r.Profile.Vision; Changed(); H.Notifications.Notify("AutoConfig", string.Join(" ", r.Explanations)); }
    private void RenderSched() { _sched.Children.Clear(); foreach (var t in H.Scheduler.Tasks.ToList()) { var task = t; _sched.Children.Add(UiK.Row(UiK.Label($"{t.Name} → {t.Profile}  {t.Start:hh\\:mm} +{t.Duration:hh\\:mm}", 12.5), UiK.Btn("✕", () => { H.Scheduler.Tasks.Remove(task); RenderSched(); }, UiK.Danger))); } }
    public override void Refresh()
    {
        _mods.Children.Clear(); var status = H.Engine.Status();
        foreach (var m in H.Engine.Modules)
        {
            var mod = m; var s = status.FirstOrDefault(x => x.Name == m.Name);
            _mods.Children.Add(UiK.Row(new CheckBox { IsChecked = m.Enabled, Foreground = UiK.Text, Margin = new Thickness(0, 6, 8, 0) }.With(c => { c.Checked += (_, _) => mod.Enabled = true; c.Unchecked += (_, _) => mod.Enabled = false; }),
                UiK.Label($"{m.Name}  (priorité {m.Priority})  ", 13, null, true), UiK.Badge(s?.State.ToString() ?? "Idle", UiK.StatusBrush(s?.State.ToString() ?? "Idle")),
                m.Availability != Availability.Ready ? UiK.Badge(m.Availability.ToString(), UiK.StatusBrush(m.Availability.ToString())) : new Border()));
        }
    }
}
static class Ext { public static T With<T>(this T t, Action<T> a) { a(t); return t; } }

public sealed class VisionPage : PageBase
{
    public VisionPage(AppHost h) : base(h) { }
    public override string Title => "AI Vision";
    private readonly Image _img = new() { Stretch = Stretch.None }; private readonly Canvas _overlay = new() { IsHitTestVisible = false }; private readonly TextBlock _info = UiK.Label("", 12, UiK.Muted), _sel = UiK.Label("", 12, UiK.Text), _tpls = UiK.Label("", 12, UiK.Muted); private readonly StackPanel _dets = new();
    private readonly System.Windows.Shapes.Rectangle _selRect = new() { Stroke = UiK.Warn, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 3, 2 }, Visibility = Visibility.Collapsed };
    private WriteableBitmap? _bmp; private string _label = "Token"; private double _thr = 0.8; private int _target = 40; private string _folder = "";
    private int _x, _y, _w, _h; private Point _start; private bool _drag; private Grid? _host;

    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("AI Vision", Loc.L("Moteur de vision local : détection, calibration et Visual Debugger.", "Local vision engine: detection, calibration and Visual Debugger.")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Row(UiK.Btn(Loc.L("▶ Lancer la vision", "▶ Start vision"), () => H.StartVision(), UiK.Ok), UiK.Btn(Loc.L("■ Arrêter la vision", "■ Stop vision"), () => H.StopVision(), UiK.Warn)), _info,
            PropertyPanel.Build(H.Current.Vision, "Vision", Changed, null, new[] { "AnalysisFps", "MinConfidence", "Downscale", "TemplateScales" }),
            UiK.Row(UiK.Badge("ONNX", UiK.Danger), UiK.Label(Loc.L("Non intégré dans cette build : un adaptateur ONNX (projet UBM.Vision.Onnx) est fourni dans le code source et compilé par la CI ; aucun modèle n'est inclus.", "Not wired into this build: an ONNX adapter (UBM.Vision.Onnx project) is in the source and built by CI; no model is included."), 12, UiK.Muted))), Loc.L("Moteur", "Engine")));

        _host = new Grid { Width = 640, Height = 360, Background = Brushes.Transparent, Cursor = Cursors.Cross }; _host.Children.Add(_img); _host.Children.Add(_overlay); _host.Children.Add(new Canvas { IsHitTestVisible = false, Children = { _selRect } });
        _host.MouseLeftButtonDown += (_, e) => { _start = e.GetPosition(_host); _drag = true; _host.CaptureMouse(); UpdateSel(_start); };
        _host.MouseMove += (_, e) => { if (_drag) UpdateSel(e.GetPosition(_host)); };
        _host.MouseLeftButtonUp += (_, e) => { if (_drag) { UpdateSel(e.GetPosition(_host)); _drag = false; _host.ReleaseMouseCapture(); } };
        root.Children.Add(UiK.Card(UiK.V(UiK.Label(Loc.L("Faites glisser la souris sur l'image pour sélectionner une zone (ex. un token) à apprendre.", "Drag on the image to select a region (e.g. a token) to learn."), 12, UiK.Muted),
            new Border { Background = UiK.Panel2, Child = new Viewbox { Child = _host, MaxHeight = 360 } }, new Border { Height = 8 }, _sel, _dets), "Visual Debugger"));

        root.Children.Add(UiK.Card(UiK.V(
            UiK.Label(Loc.L("A. Apprendre depuis votre jeu (recommandé : taille et rendu exacts). Libellé, seuil, puis sélectionnez la zone ci-dessus.", "A. Learn from your game (recommended: exact size and look). Label, threshold, then select the region above."), 12.5, UiK.Text, true),
            UiK.Row(UiK.Input("Token", s => _label = s, 140), UiK.Input("0.8", s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out _thr), 60), UiK.Btn(Loc.L("Apprendre la zone sélectionnée", "Learn selected region"), Learn, UiK.Violet)),
            UiK.Label(Loc.L("libellé · seuil (0–1)", "label · threshold (0–1)"), 11, UiK.Muted), new Border { Height = 10 },
            UiK.Label(Loc.L("B. Importer des images (PNG/JPG avec ou sans transparence) depuis un dossier, par ex. des icônes téléchargées depuis un wiki. Le nom du fichier = libellé (« HoneyToken__2.png » → HoneyToken). Les images sont redimensionnées à la taille cible.", "B. Import images (PNG/JPG, with or without transparency) from a folder, e.g. icons downloaded from a wiki. File name = label (\"HoneyToken__2.png\" → HoneyToken). Images are resized to the target size."), 12.5, UiK.Text, true),
            UiK.Row(UiK.Input("40", s => int.TryParse(s, out _target), 50), UiK.Label(Loc.L(" px (taille cible, plus grande dimension)  ", " px (target size, longest side)  "), 12, UiK.Muted),
                UiK.Btn(Loc.L("Choisir un dossier et importer…", "Pick a folder and import…"), ImportFolder, UiK.Violet)),
            UiK.Label(Loc.L("Les images de wiki ne sont pas à la taille/au rendu du jeu : si la détection est mauvaise, préférez A, ou ajustez la taille cible et les échelles. Respectez les droits des images que vous téléchargez ; elles restent sur votre PC.", "Wiki images differ from in-game size/look: if detection is poor, prefer A, or tune target size and scales. Respect the rights of images you download; they stay on your PC."), 11.5, UiK.Muted), new Border { Height = 10 },
            UiK.Row(UiK.Btn(Loc.L("Marquer la 1re détection comme fausse", "Mark 1st detection as false"), () => { var d = H.LastDetections.FirstOrDefault(); if (d != null) { H.Calibration.MarkFalsePositive(d); H.SaveCalibration(); } }, UiK.Warn),
                UiK.Btn(Loc.L("Supprimer les images du libellé saisi", "Delete images of typed label"), () => { H.Calibration.RemoveTemplates(_label); H.SaveCalibration(); RefreshTemplates(); }, UiK.Danger),
                UiK.Btn(Loc.L("Tout effacer", "Clear all"), () => { H.Calibration.Data.Templates.Clear(); H.Calibration.Data.IgnoreRegions.Clear(); H.SaveCalibration(); RefreshTemplates(); }, UiK.Danger)), _tpls), Loc.L("Calibration & images de référence", "Calibration & reference images")));
        RefreshTemplates(); return root;
    }

    private void UpdateSel(Point p)
    {
        var f = H.LastFrame; double maxX = f?.Width ?? 640, maxY = f?.Height ?? 360;
        double x0 = Math.Clamp(Math.Min(_start.X, p.X), 0, maxX), y0 = Math.Clamp(Math.Min(_start.Y, p.Y), 0, maxY), x1 = Math.Clamp(Math.Max(_start.X, p.X), 0, maxX), y1 = Math.Clamp(Math.Max(_start.Y, p.Y), 0, maxY);
        _x = (int)x0; _y = (int)y0; _w = (int)(x1 - x0); _h = (int)(y1 - y0);
        Canvas.SetLeft(_selRect, x0); Canvas.SetTop(_selRect, y0); _selRect.Width = Math.Max(0, x1 - x0); _selRect.Height = Math.Max(0, y1 - y0); _selRect.Visibility = Visibility.Visible;
        _sel.Text = Loc.L("Zone sélectionnée : ", "Selected region: ") + $"x={_x} y={_y} {_w}×{_h}";
    }
    private void RefreshTemplates() { var l = H.Calibration.TemplateLabels(); _tpls.Text = l.Count == 0 ? Loc.L("Aucune image de référence.", "No reference images.") : Loc.L("Libellés appris : ", "Learned labels: ") + string.Join(", ", l.Select(x => $"{x} ({H.Calibration.Data.Templates.Count(t => t.Label == x)})")); }
    private void Learn()
    {
        var f = H.LastFrame; if (f == null) { H.Notifications.Notify("Vision", Loc.L("Aucune image : lancez la vision.", "No frame: start vision.")); return; }
        if (string.IsNullOrWhiteSpace(_label)) { H.Notifications.Notify("Vision", Loc.L("Libellé vide.", "Empty label.")); return; }
        if (_w < 4 || _h < 4 || _x + _w > f.Width || _y + _h > f.Height) { H.Notifications.Notify("Vision", Loc.L("Sélectionnez d'abord une zone (min. 4×4 px) dans l'image.", "Select a region first (min 4×4 px).")); return; }
        H.Calibration.LearnTemplate(_label.Trim(), f, _x, _y, _w, _h, _thr); H.SaveCalibration(); RefreshTemplates(); H.Notifications.Notify("Vision", Loc.L("Image apprise : ", "Learned: ") + _label);
    }
    private void ImportFolder()
    {
        var d = new Microsoft.Win32.OpenFolderDialog(); if (d.ShowDialog() != true) return; _folder = d.FolderName;
        var (ok, bad) = H.ImportTemplatesFromFolder(_folder, _thr, _target); RefreshTemplates();
        H.Notifications.Notify("Vision", Loc.L($"{ok} image(s) importée(s), {bad} ignorée(s).", $"{ok} image(s) imported, {bad} skipped."));
    }

    public override void Refresh()
    {
        var f = H.LastFrame; _info.Text = H.VisionRunning ? $"{H.CurrentFps} FPS · {H.Vision.LastAnalysisMs:0} ms · " + H.LastDetections.Count + " " + Loc.L("détections", "detections") : Loc.L("Vision arrêtée.", "Vision stopped.");
        if (f == null) return;
        if (_bmp == null || _bmp.PixelWidth != f.Width || _bmp.PixelHeight != f.Height) { _bmp = new WriteableBitmap(f.Width, f.Height, 96, 96, PixelFormats.Bgra32, null); _img.Source = _bmp; _host!.Width = f.Width; _host.Height = f.Height; _img.Width = f.Width; _img.Height = f.Height; _overlay.Width = f.Width; _overlay.Height = f.Height; }
        _bmp.WritePixels(new Int32Rect(0, 0, f.Width, f.Height), f.Bgra, f.Width * 4, 0);
        _overlay.Children.Clear(); _dets.Children.Clear();
        foreach (var d in H.LastDetections.Take(60))
        {
            var r = new System.Windows.Shapes.Rectangle { Width = 22, Height = 22, Stroke = d.Kind == DetectionKind.Enemy ? UiK.Danger : UiK.Violet, StrokeThickness = 2 }; Canvas.SetLeft(r, d.Position.X - 11); Canvas.SetTop(r, d.Position.Y - 11); _overlay.Children.Add(r);
            var t = new TextBlock { Text = $"{d.Label} {d.Confidence:0.00}", Foreground = Brushes.White, FontSize = 11, Background = Brushes.Black }; Canvas.SetLeft(t, d.Position.X + 12); Canvas.SetTop(t, d.Position.Y - 12); _overlay.Children.Add(t);
        }
        foreach (var d in H.LastDetections.Take(8)) _dets.Children.Add(UiK.Label($"{d.Kind} · {d.Label} · ({d.Position.X:0},{d.Position.Y:0}) · {d.Confidence:0.00}", 11.5, UiK.Muted));
    }
}

public sealed class StatsPage : PageBase
{
    public StatsPage(AppHost h) : base(h) { }
    public override string Title => "Statistics";
    private readonly StackPanel _totals = new(); private readonly Canvas _bars = new() { Height = 170, Background = UiK.Panel2 }; private readonly StackPanel _sessions = new();
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Statistics", Loc.L("Sessions, durées, tokens, erreurs, efficacité.", "Sessions, durations, tokens, errors, efficiency.")));
        root.Children.Add(UiK.Card(UiK.V(_totals, UiK.Row(UiK.Btn("Export CSV", () => Export("csv"), UiK.Violet), UiK.Btn("Export JSON", () => Export("json"), UiK.Violet))), Loc.L("Totaux", "Totals")));
        root.Children.Add(UiK.Card(_bars, Loc.L("Temps de farm par champ (min)", "Farm time per field (min)")));
        root.Children.Add(UiK.Card(_sessions, Loc.L("Historique complet", "Full history"))); return root;
    }
    private void Export(string kind)
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = kind == "csv" ? "CSV|*.csv" : "JSON|*.json", FileName = "ubm_stats." + kind };
        if (d.ShowDialog() == true) File.WriteAllText(d.FileName, kind == "csv" ? H.Stats.ExportCsv() : H.Stats.ExportJson());
    }
    public override void Refresh()
    {
        var s = H.Stats; _totals.Children.Clear();
        _totals.Children.Add(UiK.Label($"{Loc.L("Temps total", "Total runtime")} : {s.TotalRuntime:hh\\:mm\\:ss}   ·   {Loc.L("Sessions", "Sessions")} : {s.Sessions.Count}   ·   Tokens : {s.Sessions.Sum(x => x.TokensCollected)}   ·   {Loc.L("Erreurs", "Errors")} : {s.Sessions.Sum(x => x.Errors)}", 13));
        foreach (var kv in s.TokensPerHourByProfile()) _totals.Children.Add(UiK.Label($"{Loc.L("Efficacité", "Efficiency")} {kv.Key} : {kv.Value:0.0} tokens/h", 12.5, UiK.Muted));
        _bars.Children.Clear(); var by = s.TotalSecondsByField().OrderByDescending(x => x.Value).Take(8).ToList(); double max = by.Select(x => x.Value).DefaultIfEmpty(1).Max(); int i = 0;
        foreach (var kv in by)
        {
            var h = Math.Max(2, kv.Value / max * 120); var r = new System.Windows.Shapes.Rectangle { Width = 36, Height = h, Fill = i % 2 == 0 ? UiK.Blue : UiK.Violet }; Canvas.SetLeft(r, 16 + i * 60); Canvas.SetTop(r, 140 - h); _bars.Children.Add(r);
            var l = new TextBlock { Text = kv.Key.Length > 9 ? kv.Key[..9] : kv.Key, Foreground = UiK.Muted, FontSize = 10 }; Canvas.SetLeft(l, 12 + i * 60); Canvas.SetTop(l, 146); _bars.Children.Add(l); i++;
        }
        _sessions.Children.Clear(); foreach (var x in s.Sessions.OrderByDescending(x => x.StartUtc).Take(50)) _sessions.Children.Add(UiK.Label($"{x.StartUtc.ToLocalTime():dd/MM/yyyy HH:mm} · {x.Profile} · {x.Duration:hh\\:mm\\:ss} · tokens {x.TokensCollected} · sprinklers {x.SprinklersPlaced} · récup. {x.Recoveries} · err {x.Errors}", 11.5, UiK.Muted));
    }
}

public sealed class ProfilePage : PageBase
{
    public ProfilePage(AppHost h) : base(h) { }
    public override string Title => "Profiles";
    private readonly StackPanel _list = new(); private string _name = "";
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Profiles", Loc.L("Profils illimités : créer, dupliquer, supprimer, importer, exporter.", "Unlimited profiles: create, duplicate, delete, import, export.")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Row(UiK.Input("", s => _name = s, 200), UiK.Btn(Loc.L("Créer", "Create"), () => Do(() => { H.Profiles.Create(_name); }), UiK.Ok), UiK.Btn(Loc.L("Dupliquer l'actif sous ce nom", "Duplicate active as this name"), () => Do(() => H.Profiles.Duplicate(H.Current.Name, _name)), UiK.Violet),
            UiK.Btn(Loc.L("Importer…", "Import…"), () => Do(() => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Profile|*.json" }; if (d.ShowDialog() == true) H.Profiles.Import(d.FileName); })), UiK.Btn(Loc.L("Exporter l'actif…", "Export active…"), () => Do(() => { var d = new Microsoft.Win32.SaveFileDialog { Filter = "Profile|*.json", FileName = H.Current.Name + ".json" }; if (d.ShowDialog() == true) H.Profiles.Export(H.Current.Name, d.FileName); }))), _list), Loc.L("Profils", "Profiles")));
        Render(); return root;
    }
    private void Do(Action a) { try { H.SaveCurrent(); a(); } catch (Exception e) when (e is InvalidOperationException or ArgumentException or IOException or InvalidDataException or System.Text.Json.JsonException) { H.Notifications.Notify("Profiles", e.Message); } Render(); }
    private void Render()
    {
        _list.Children.Clear();
        foreach (var n in H.Profiles.List()) { var name = n; var active = name == H.Current.Name;
            _list.Children.Add(UiK.Row(active ? UiK.Badge(Loc.L("actif", "active"), UiK.Ok) : new Border(), UiK.Label(name + "  ", 13, null, active),
                active ? new Border() : UiK.Btn(Loc.L("Activer", "Activate"), () => { if (H.Engine.State == UBM.Core.Engine.EngineState.Running) { H.Notifications.Notify("Profiles", Loc.L("Arrêtez la macro avant de changer de profil.", "Stop the macro before switching profile.")); return; } H.SaveCurrent(); H.SelectProfile(name); Render(); }, UiK.Blue),
                UiK.Btn("✕", () => { if (name == H.Current.Name) { H.Notifications.Notify("Profiles", Loc.L("Impossible de supprimer le profil actif.", "Cannot delete the active profile.")); return; } H.Profiles.Delete(name); Render(); }, UiK.Danger))); }
    }
}

public sealed class SettingsPage : PageBase
{
    public SettingsPage(AppHost h, Action rebuild, Action rehotkeys) : base(h) { _rebuild = rebuild; _rehotkeys = rehotkeys; }
    private readonly Action _rebuild, _rehotkeys;
    public override string Title => "Settings";
    private readonly StackPanel _backups = new(); private readonly TextBlock _upd = UiK.Label("", 12.5, UiK.Muted);
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Settings", Loc.L("Application, raccourcis, notifications, performances, sauvegardes.", "Application, hotkeys, notifications, performance, backups.")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Label(Loc.L("Langue", "Language"), 12.5, UiK.Text, true), UiK.Choice(new[] { "fr", "en" }, H.Settings.Language, l => { H.Settings.Language = l; Loc.Lang = l; H.Settings.Save(H.SettingsPath); _rebuild(); }),
            UiK.Label(Loc.L("Thème : sombre. Couleur d'accent", "Theme: dark. Accent colour"), 12.5, UiK.Text, true), UiK.Choice(new[] { "Blue", "Violet" }, H.Settings.Accent, a => { H.Settings.Accent = a; H.Settings.Save(H.SettingsPath); }),
            new Border { Height = 8 }, PropertyPanel.Build(H.Settings, "App", () => { H.Notifications.Enabled = H.Settings.NotificationsEnabled; H.Capture.WindowTitle = H.Settings.GameWindowTitle; H.Settings.Save(H.SettingsPath); _rehotkeys(); }, null,
                new[] { "NotificationsEnabled", "AutoAdaptFps", "TargetCpuPercent", "GameWindowTitle", "HotkeyStart", "HotkeyPause", "HotkeyStop", "HotkeyEmergency", "UpdateManifestUrl" })), Loc.L("Général", "General")));
        root.Children.Add(UiK.Card(UiK.V(UiK.Label(Loc.L("Sauvegarde = profils, calibration, statistiques, réglages.", "Backup = profiles, calibration, statistics, settings."), 12, UiK.Muted),
            UiK.Row(UiK.Btn(Loc.L("Sauvegarder maintenant", "Backup now"), () => { H.SaveAll(); H.Backups.Create(); RenderBackups(); }, UiK.Ok)), _backups), "Backup Manager"));
        root.Children.Add(UiK.Card(UiK.V(UiK.Label(Loc.L("Version ", "Version ") + AppVersion, 12.5), UiK.Row(UiK.Btn(Loc.L("Rechercher une mise à jour", "Check for updates"), CheckUpdate, UiK.Violet)), _upd), Loc.L("Mises à jour", "Updates")));
        RenderBackups(); return root;
    }
    public static string AppVersion => System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
    private void RenderBackups()
    {
        _backups.Children.Clear();
        foreach (var f in H.Backups.List().Take(10)) { var file = f; _backups.Children.Add(UiK.Row(UiK.Label(Path.GetFileName(f) + "  ", 12, UiK.Muted), UiK.Btn(Loc.L("Restaurer (redémarrer l'app ensuite)", "Restore (restart app afterwards)"), () => { H.Backups.Restore(file); H.Notifications.Notify("Backup", Loc.L("Restauré. Redémarrez l'application.", "Restored. Restart the app.")); RenderBackups(); }, UiK.Warn))); }
    }
    private async void CheckUpdate()
    {
        var url = H.Settings.UpdateManifestUrl; if (string.IsNullOrWhiteSpace(url)) { _upd.Text = Loc.L("Aucune URL de manifeste configurée.", "No manifest URL configured."); return; }
        _upd.Text = "…";
        var info = await UpdateChecker.CheckAsync(AppVersion, async () => { using var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) }; return await c.GetStringAsync(url); });
        _upd.Text = info == null ? Loc.L("À jour (ou manifeste inaccessible).", "Up to date (or manifest unreachable).") : Loc.L("Nouvelle version ", "New version ") + info.Version + " : " + info.Url + "  " + info.Notes;
    }
}

public sealed class LogPage : PageBase
{
    public LogPage(AppHost h) : base(h) { }
    public override string Title => "Logs";
    private readonly TextBox _box = new() { IsReadOnly = true, Background = UiK.Panel2, Foreground = UiK.Text, FontFamily = new FontFamily("Consolas"), FontSize = 12, Height = 480, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, BorderBrush = UiK.Border, TextWrapping = TextWrapping.NoWrap };
    private LogLevel _min = LogLevel.Info; private int _lastCount = -1;
    public override UIElement Build()
    {
        var root = new StackPanel(); root.Children.Add(Header("Logs & Debug", Loc.L("Journal détaillé de tous les modules.", "Detailed log of every module.")));
        root.Children.Add(UiK.Row(UiK.Choice(new[] { "Debug", "Info", "Warn", "Error" }, "Info", l => { _min = Enum.Parse<LogLevel>(l); _lastCount = -1; Refresh(); }),
            UiK.Btn(Loc.L("Exporter…", "Export…"), () => { var d = new Microsoft.Win32.SaveFileDialog { Filter = "Log|*.txt", FileName = "ubm_log.txt" }; if (d.ShowDialog() == true) File.WriteAllText(d.FileName, Text()); }, UiK.Violet)));
        root.Children.Add(_box); return root;
    }
    private string Text() => string.Join("\n", H.Log.Snapshot().Where(e => e.Level >= _min).TakeLast(1000).Select(e => $"{e.Utc.ToLocalTime():HH:mm:ss} [{e.Level,-5}] {e.Source,-10} {e.Message}"));
    public override void Refresh() { var c = H.Log.Snapshot().Count; if (c == _lastCount) return; _lastCount = c; _box.Text = Text(); _box.ScrollToEnd(); }
}
