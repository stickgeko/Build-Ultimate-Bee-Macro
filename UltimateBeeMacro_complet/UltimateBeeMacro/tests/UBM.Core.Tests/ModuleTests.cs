using System.Diagnostics;
using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Extras;
using UBM.Core.Input;
using UBM.Core.Logging;
using UBM.Core.Modules;
using UBM.Core.Stats;
using UBM.Core.Vision;
using UBM.Vision;

public sealed class FakeWorld : IWorldView
{
    public PointD? PlayerPosition { get; set; } = new PointD(100, 100);
    public string? CurrentField { get; set; }
    public List<Detection> List { get; } = new();
    public IReadOnlyList<Detection> Detections => List.ToList();
    public DateTime Now { get; set; } = DateTime.UtcNow;
    public DateTime NowUtc => Now;
}
public sealed class HookInput : RecordingInputSimulatorBase { }
public class RecordingInputSimulatorBase : IInputSimulator
{
    public readonly RecordingInputSimulator Rec = new();
    public Action<string>? OnKeyDown, OnKeyUp; public Action<MouseButton>? OnMouseUp;
    public void KeyDown(string k) { Rec.KeyDown(k); OnKeyDown?.Invoke(k); }
    public void KeyUp(string k) { Rec.KeyUp(k); OnKeyUp?.Invoke(k); }
    public void MouseDown(MouseButton b) => Rec.MouseDown(b);
    public void MouseUp(MouseButton b) { Rec.MouseUp(b); OnMouseUp?.Invoke(b); }
    public void MouseMoveRelative(int dx, int dy) => Rec.MouseMoveRelative(dx, dy);
    public void ReleaseAll() => Rec.ReleaseAll();
}
public sealed class TestPlugin : IPlugin { public string Name => "T"; public IEnumerable<IMacroModule> CreateModules() { yield return new CountModule { Name = "FromPlugin" }; } }

public static class ModuleTests
{
    static int pass, fail;
    static void Check(string n, bool ok) { if (ok) { pass++; Console.WriteLine("  OK   " + n); } else { fail++; Console.WriteLine("  FAIL " + n); } }
    static ModuleContext Ctx(IInputSimulator i, IWorldView w, ActionArbiter? a = null) => new() { Input = i, Arbiter = a ?? new ActionArbiter(), Log = new Logger(), World = w };
    static Frame Blank(int w, int h, int seed = 1)
    {
        var d = new byte[w * h * 4]; var r = new Random(seed);
        for (int i = 0; i < w * h; i++) { var v = (byte)(90 + r.Next(30)); d[i * 4] = v; d[i * 4 + 1] = v; d[i * 4 + 2] = v; d[i * 4 + 3] = 255; }
        return new Frame(w, h, d, DateTime.UtcNow);
    }
    static void Paint(Frame f, int x0, int y0, int w, int h, Func<int, int, (byte r, byte g, byte b)> px)
    { for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var (r, g, b) = px(x, y); int i = ((y0 + y) * f.Width + x0 + x) * 4; f.Bgra[i] = b; f.Bgra[i + 1] = g; f.Bgra[i + 2] = r; } }
    static (byte, byte, byte) Pat(int x, int y) { var v = (byte)(((x * 37 + y * 91) ^ (x * y)) % 2 == 0 ? 250 : 10); return (v, (byte)(v / 2), v); }

    static byte Smooth(double x, double y, double size) => (byte)Math.Clamp(128 + 100 * Math.Sin(2 * Math.PI * 1.5 * x / size + 0.5) * Math.Cos(2 * Math.PI * 1.2 * y / size) + 20 * (x / size), 0, 255);
    static Frame Patch(int size, Func<int, int, bool>? opaque = null)
    {
        var f = new Frame(size, size, new byte[size * size * 4], DateTime.UtcNow);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { int i = (y * size + x) * 4; var v = Smooth(x, y, size); f.Bgra[i] = v; f.Bgra[i + 1] = v; f.Bgra[i + 2] = v; f.Bgra[i + 3] = (byte)((opaque?.Invoke(x, y) ?? true) ? 255 : 0); }
        return f;
    }
    static void PasteScaled(Frame dst, Frame patch, int x0, int y0, Func<int, int, bool>? opaque = null)
    { for (int y = 0; y < patch.Height; y++) for (int x = 0; x < patch.Width; x++) if (opaque?.Invoke(x, y) ?? true) { int i = ((y0 + y) * dst.Width + x0 + x) * 4, j = (y * patch.Width + x) * 4; dst.Bgra[i] = patch.Bgra[j]; dst.Bgra[i + 1] = patch.Bgra[j + 1]; dst.Bgra[i + 2] = patch.Bgra[j + 2]; } }

    static void VisionAdvanced()
    {
        Console.WriteLine("Vision avancée (import, échelles, transparence)");
        var tplFrame = Patch(16); var tplGray = Gray.FromFrame(tplFrame);
        var big = Blank(320, 180, 3); PasteScaled(big, Patch(24), 150, 70);              // même motif, 1,5x plus grand
        var multi = new TemplateMatchDetector { Scales = new[] { 0.75, 1.0, 1.25, 1.5 } }; multi.Add(new Template("Tok", tplGray, 0.85));
        var r = multi.Detect(big);
        Check("multi-échelles : icône 1,5x plus grande retrouvée", r.Count == 1 && Math.Abs(r[0].Position.X - 162) <= 3 && Math.Abs(r[0].Position.Y - 82) <= 3);
        var single = new TemplateMatchDetector(); single.Add(new Template("Tok", tplGray, 0.85));
        Console.WriteLine($"       (échelle unique : {single.Detect(big).Count} détection(s), attendu 0 ou faible confiance)");

        var ds = new TemplateMatchDetector { Downscale = 2, Scales = new[] { 1.0 } }; ds.Add(new Template("Tok", Gray.FromFrame(Patch(24)), 0.85));
        var f2 = Blank(320, 180, 4); PasteScaled(f2, Patch(24), 100, 40); var rd = ds.Detect(f2);
        Check("downscale x2 : template ajusté, position en pleine résolution", rd.Count >= 1 && Math.Abs(rd[0].Position.X - 112) <= 4 && Math.Abs(rd[0].Position.Y - 52) <= 4);

        Func<int, int, bool> disc = (x, y) => (x - 10) * (x - 10) + (y - 10) * (y - 10) <= 81;
        var icon = Patch(20, disc); var masked = Gray.FromBgraWithAlpha(icon.Bgra, 20, 20);
        var scene = Blank(320, 180, 5); PasteScaled(scene, icon, 200, 100, disc);          // fond bruité autour du disque
        var dm = new TemplateMatchDetector(); dm.Add(new Template("Icon", masked, 0.9)); var rm = dm.Detect(scene);
        Check("transparence : icône PNG détectée malgré un fond différent", masked.Mask != null && rm.Count == 1 && Math.Abs(rm[0].Position.X - 210) <= 2 && Math.Abs(rm[0].Position.Y - 110) <= 2);
        var nomask = new TemplateMatchDetector(); nomask.Add(new Template("Icon", new Gray(20, 20, masked.Data, null), 0.9));
        Console.WriteLine($"       (sans masque : {nomask.Detect(scene).Count} détection(s) — le masque est ce qui rend l'import d'icônes fiable)");

        var cal = new Calibration(); cal.ImportImage("Imported", icon.Bgra, 20, 20, 0.9);
        var path = Path.Combine(Path.GetTempPath(), "imp_" + Guid.NewGuid().ToString("N") + ".json"); cal.Save(path); var cal2 = new Calibration(); cal2.Load(path); File.Delete(path);
        var d3 = new TemplateMatchDetector(); cal2.LoadTemplatesInto(d3); var r3 = d3.Detect(scene);
        Check("import : masque conservé après sauvegarde/chargement et détection OK", cal2.TemplateLabels().SequenceEqual(new[] { "Imported" }) && r3.Count == 1 && r3[0].Label == "Imported");
        var cal3 = new Calibration(); cal3.ImportImage("Small", icon.Bgra, 20, 20, 0.9, 10); Check("import : redimensionné à la taille cible", cal3.Data.Templates[0].W == 10 && cal3.Data.Templates[0].Mask != null && cal3.Data.Templates[0].Mask!.Length == 100);
        cal2.RemoveTemplates("Imported"); Check("import : suppression par libellé", cal2.TemplateLabels().Count == 0);
        var resized = masked.Resize(2.0); Check("redimensionnement : taille et masque cohérents", resized.W == 40 && resized.Mask != null && resized.Mask!.Length == 1600);
    }

    public static async Task<(int, int)> RunAsync()
    {
        Console.WriteLine("Direction & motifs");
        Check("KeysToward diagonale", Direction.KeysToward(new(0, 0), new(100, -100)).SequenceEqual(new[] { "d", "w" }));
        Check("KeysToward zone morte", Direction.KeysToward(new(0, 0), new(3, 3)).Count == 0);
        Check("tous les motifs génèrent des pas", FarmPatterns.Names.All(n => FarmPatterns.Generate(n, 3, 0.3).Any()));
        double x = 0, y = 0, maxd = 0;
        foreach (var s in FarmPatterns.Generate("Random", 3, 1, 42)) { foreach (var k in s.Keys) { if (k == "d") x++; if (k == "a") x--; if (k == "s") y++; if (k == "w") y--; } maxd = Math.Max(maxd, Math.Max(Math.Abs(x), Math.Abs(y))); }
        Check("motif Random reste borné", maxd <= 4);
        bool thr = false; try { FarmPatterns.Generate("Nope", 1, 1).ToList(); } catch (ArgumentException) { thr = true; }
        Check("motif inconnu refusé", thr);

        Console.WriteLine("FarmModule (moteur complet)");
        {
            var inp = new HookInput(); var prof = new Profile(); prof.Farm.SecondsPerUnit = 0.02;
            var e = new MacroEngine(inp, new Logger()); var shared = new SharedState();
            e.Register(new FarmModule(() => prof, shared, inp)); e.Start(); await Task.Delay(500);
            var ev = inp.Rec.Events.ToList();
            Check("farm: marche (touches wasd) et clic outil maintenu", ev.Any(v => v.StartsWith("kd:d")) && ev.Contains("md:Left"));
            Check("farm: touches relâchées en fin de pas", ev.Count(v => v.StartsWith("kd:")) - ev.Count(v => v.StartsWith("ku:")) <= 1);
            e.EmergencyStop();
            Check("farm: arrêt d'urgence relâche tout (clic compris)", inp.Rec.CurrentlyDown.Count == 0);
        }

        Console.WriteLine("Sprinklers");
        for (int n = 0; n <= 9; n++) { var pts = SprinklerPlanner.Layout(new FieldBounds(0, 0, 400, 300), n); if (pts.Count != n || pts.Any(p => p.X < 0 || p.X > 400 || p.Y < 0 || p.Y > 300)) { Check($"layout {n}", false); } }
        Check("layout 0..9 : bon nombre, dans le champ", true);
        {
            var world = new FakeWorld { CurrentField = "Pine Tree" }; var inp = new HookInput();
            var prof = new Profile(); prof.Farm.PreferredField = "Pine Tree"; prof.Fields["Pine Tree"] = new FieldBounds(0, 0, 200, 200); prof.Sprinklers.Count = 1;
            world.PlayerPosition = new PointD(100, 100);
            inp.OnKeyDown = k => { if (k == "1") world.List.Add(new Detection("s1", DetectionKind.Token, "Sprinkler", new PointD(100, 100), 0.9, DateTime.UtcNow)); };
            var shared = new SharedState(); var m = new SprinklerModule(() => prof, shared, inp); var ctx = Ctx(inp, world);
            await m.TickAsync(ctx, default); await m.TickAsync(ctx, default);
            Check("sprinkler placé et confirmé, pas de doublon", shared.SprinklersPlaced == 1 && inp.Rec.Events.Count(v => v == "kd:1") == 1);

            var world2 = new FakeWorld { CurrentField = "Pine Tree" }; var inp2 = new HookInput(); var sh2 = new SharedState();
            var m2 = new SprinklerModule(() => prof, sh2, inp2);
            await m2.TickAsync(Ctx(inp2, world2), default);
            Check("placement raté détecté (3 essais) sans compter de succès", sh2.SprinklersPlaced == 0 && sh2.FailedSprinklerPlacements == 3);

            var world3 = new FakeWorld { CurrentField = "Pine Tree" }; world3.List.Add(new Detection("s", DetectionKind.Token, "Sprinkler", new PointD(100, 100), 0.9, DateTime.UtcNow));
            var inp3 = new HookInput(); await new SprinklerModule(() => prof, new SharedState(), inp3).TickAsync(Ctx(inp3, world3), default);
            Check("sprinkler déjà présent : aucune ressource gaspillée", !inp3.Rec.Events.Contains("kd:1"));
            var profNo = new Profile(); var inp4 = new HookInput();
            Check("champ non calibré -> NeedsCalibration", new SprinklerModule(() => profNo, new SharedState(), inp4).Availability == Availability.NeedsCalibration);
        }

        Console.WriteLine("Planters");
        {
            var pm = new PlanterManager(); var slot = new PlanterSlot("Plastic", "Clover", 1); pm.Configure(new[] { slot });
            var t0 = DateTime.UtcNow; var st = pm.NextToPlant()!; int ready = 0; pm.BecameReady += _ => ready++;
            Check("plantation", pm.Plant(st, t0)); Check("double plantation refusée", !pm.Plant(st, t0));
            Check("pas prêt avant l'heure", pm.Ready(t0.AddMinutes(30)).Count == 0 && !pm.Harvest(st, t0.AddMinutes(30)));
            Check("prêt après 1 h + notification unique", pm.Ready(t0.AddMinutes(61)).Count == 1 && pm.Ready(t0.AddMinutes(62)).Count == 1 && ready == 1);
            Check("récolte puis replantation possible", pm.Harvest(st, t0.AddMinutes(61)) && pm.NextToPlant() == st && pm.History.Count == 2);
            var prof = new Profile(); prof.Planters.Enabled = true; prof.Planters.Slots.Add(slot);
            Check("planters sans actions -> NeedsCalibration", new PlanterModule(() => prof).Availability == Availability.NeedsCalibration);
        }

        Console.WriteLine("Tokens & Combat");
        {
            var world = new FakeWorld(); var inp = new HookInput(); var shared = new SharedState(); var prof = new Profile();
            world.List.Add(new Detection("t1", DetectionKind.Token, "TokenLink", new PointD(160, 100), 0.9, DateTime.UtcNow));
            inp.OnKeyUp = k => { if (k == "d") world.List.RemoveAll(d => d.Id == "t1"); };
            var tm = new TokenModule(() => prof, shared, inp) { MaxWalkSeconds = 1 };
            await tm.TickAsync(Ctx(inp, world), default);
            Check("token ramassé et compté", shared.TokensCollected == 1 && inp.Rec.CurrentlyDown.Count == 0);
            var w2 = new FakeWorld(); w2.List.Add(new Detection("far", DetectionKind.Token, "TokenLink", new PointD(160, 100), 0.9, DateTime.UtcNow));
            var sh2 = new SharedState(); var tm2 = new TokenModule(() => prof, sh2, new HookInput()) { MaxWalkSeconds = 0.05 }; var i2 = new HookInput();
            var c2 = Ctx(i2, w2);
            for (int k = 0; k < 6; k++) await new TokenModule(() => prof, sh2, i2) { MaxWalkSeconds = 0.05 }.TickAsync(c2, default);
            await tm2.TickAsync(c2, default);
            var tmLoop = new TokenModule(() => prof, sh2, i2) { MaxWalkSeconds = 0.05 };
            int walks = 0; i2.OnKeyDown = _ => walks++; for (int k = 0; k < 8; k++) await tmLoop.TickAsync(c2, default);
            Check("token inatteignable : abandon après N tentatives (pas de boucle)", walks <= 2 && sh2.TokensCollected == 0);

            var w3 = new FakeWorld(); var i3 = new HookInput(); var sh3 = new SharedState(); var pc = new Profile(); pc.Combat.Enabled = true;
            w3.List.Add(new Detection("e1", DetectionKind.Enemy, "Ladybug", new PointD(300, 100), 0.9, DateTime.UtcNow));
            int clicks = 0; i3.OnMouseUp = _ => { if (++clicks >= 3) w3.List.Clear(); };
            await new CombatModule(() => pc, sh3, i3) { MaxFightSeconds = 5 }.TickAsync(Ctx(i3, w3), default);
            Check("combat : ennemi vaincu, entrées relâchées", sh3.FightsWon == 1 && i3.Rec.CurrentlyDown.Count == 0 && clicks >= 3);
            var i4 = new HookInput(); var pOff = new Profile(); await new CombatModule(() => pOff, new SharedState(), i4).TickAsync(Ctx(i4, w3), default);
            Check("combat désactivé : aucune action", i4.Rec.Events.Count == 0);
            // priorités : le combat préempte le farm
            var arb = new ActionArbiter(); var farmLease = arb.TryAcquire("Farm", 10, Resource.Movement | Resource.Keyboard | Resource.Mouse);
            var w5 = new FakeWorld(); w5.List.Add(new Detection("e", DetectionKind.Enemy, "Ant", new PointD(110, 100), 0.9, DateTime.UtcNow)); var i5 = new HookInput(); int c5 = 0; i5.OnMouseUp = _ => { if (++c5 >= 1) w5.List.Clear(); };
            await new CombatModule(() => pc, new SharedState(), i5).TickAsync(Ctx(i5, w5, arb), default);
            Check("le combat préempte le farm (bail révoqué)", farmLease!.IsRevoked && c5 >= 1);
        }

        Console.WriteLine("Quêtes");
        {
            var qm = new QuestManager(); var p = new Profile(); p.QuestPriority.AddRange(new[] { "Black Bear", "Brown Bear" }); p.QuestFieldMap["Pollen:Blue"] = new() { "Pine Tree", "Bamboo" };
            qm.Upsert(new Quest { Id = "a", Giver = "Brown Bear", Kind = QuestKind.CollectResource, Resource = "Pollen:Blue", Target = 100 });
            qm.Upsert(new Quest { Id = "b", Giver = "Black Bear", Kind = QuestKind.CollectResource, Resource = "Pollen:Blue", Target = 500 });
            Check("priorité par donneur", qm.Next(p.QuestPriority)?.Id == "b");
            qm.SetProgress("b", 500); Check("quête terminée ignorée, suivante reprise", qm.Next(p.QuestPriority)?.Id == "a");
            p.Farm.PreferredField = "Bamboo"; Check("champ choisi parmi les candidats (préféré si valide)", qm.FieldFor(qm.Next(p.QuestPriority)!, p) == "Bamboo");
            var sh = new SharedState(); var qmod = new QuestModule(() => p, sh); qmod.Manager.Upsert(new Quest { Id = "z", Giver = "Brown Bear", Kind = QuestKind.CollectResource, Resource = "Pollen:Blue", Target = 10 });
            await qmod.TickAsync(Ctx(new HookInput(), new FakeWorld()), default);
            Check("QuestModule règle le champ cible", sh.TargetField == "Bamboo");
        }

        Console.WriteLine("Recovery");
        {
            var w = new FakeWorld { CurrentField = "Pine Tree" }; var inp = new HookInput(); var sh = new SharedState { MovementCommanded = true }; var prof = new Profile(); prof.Farm.MaxStuckSeconds = 2; prof.Farm.PreferredField = "Pine Tree"; prof.Fields["Pine Tree"] = new FieldBounds(0, 0, 300, 300);
            var rm = new RecoveryModule(() => prof, sh, inp); var t0 = DateTime.UtcNow; var ctx = Ctx(inp, w);
            for (int i = 0; i < 30; i++) { w.Now = t0.AddSeconds(i * 0.1); await rm.TickAsync(ctx, default); }
            Check("blocage détecté -> récupération exécutée", sh.Recoveries >= 1 && rm.LastAnomaly == UBM.Core.Recovery.Anomaly.Stuck);
            Check("saut de récupération envoyé", inp.Rec.Events.Contains("kd:space"));
            var w2 = new FakeWorld(); var i2 = new HookInput(); var sh2 = new SharedState { MovementCommanded = true }; var rm2 = new RecoveryModule(() => prof, sh2, i2) { MaxConsecutiveRecoveries = 1 };
            var c2 = Ctx(i2, w2); for (int i = 0; i < 80; i++) { w2.Now = t0.AddSeconds(i * 0.1); await rm2.TickAsync(c2, default); }
            Check("trop de récupérations : abandon + désactivation (pas de boucle)", !rm2.Enabled && sh2.Recoveries == 1);
        }

        Console.WriteLine("Vision");
        {
            var f = Blank(320, 180); Paint(f, 200, 90, 14, 14, Pat);
            var tpl = Gray.FromFrame(Blank(14, 14)); var pf = new Frame(14, 14, new byte[14 * 14 * 4], DateTime.UtcNow); Paint(pf, 0, 0, 14, 14, Pat); var tplImg = Gray.FromFrame(pf);
            var det = new TemplateMatchDetector(); det.Add(new Template("Honey", tplImg, 0.9));
            var r = det.Detect(f);
            Check("template matching : trouve la cible à ±2 px", r.Count == 1 && Math.Abs(r[0].Position.X - 207) <= 2 && Math.Abs(r[0].Position.Y - 97) <= 2);
            Check("template matching : aucun faux positif sur fond sans cible", det.Detect(Blank(320, 180, 7)).Count == 0);
            var f2 = Blank(320, 180); foreach (var (ox, oy) in new[] { (30, 30), (150, 120) }) Paint(f2, ox, oy, 14, 14, Pat);
            Check("template matching : deux occurrences", det.Detect(f2).Count == 2);
            var big = Blank(640, 360); Paint(big, 400, 200, 14, 14, Pat); var sw = Stopwatch.StartNew(); det.Detect(big); sw.Stop();
            Console.WriteLine($"       (perf : template 14x14 sur 640x360 plein pas = {sw.ElapsedMilliseconds} ms)");
            Check("performance raisonnable (<3 s sur 640x360)", sw.ElapsedMilliseconds < 3000);
            var cb = new ColorBlobDetector(); cb.Add(new ColorRule("Red", 200, 255, 0, 60, 0, 60, 50));
            var f3 = Blank(200, 100); Paint(f3, 50, 40, 10, 10, (_, _) => (230, 20, 20)); Paint(f3, 150, 10, 3, 3, (_, _) => (230, 20, 20));
            var cr = cb.Detect(f3); Check("blobs : une tache valide, petite tache ignorée", cr.Count == 1 && Math.Abs(cr[0].Position.X - 54.5) < 1);

            var cal = new Calibration(); cal.LearnTemplate("Learned", f, 200, 90, 14, 14, 0.9);
            var d2 = new TemplateMatchDetector(); cal.LoadTemplatesInto(d2); var lr = d2.Detect(f);
            Check("calibration : template appris depuis une capture", lr.Count == 1 && lr[0].Label == "Learned");
            cal.MarkFalsePositive(lr[0]); Check("calibration : faux positif ignoré", cal.Apply(lr).Count == 0);
            var path = Path.Combine(Path.GetTempPath(), "cal_" + Guid.NewGuid().ToString("N") + ".json"); cal.SetThreshold("X", 0.5); cal.Save(path);
            var cal2 = new Calibration(); cal2.Load(path); File.Delete(path);
            Check("calibration : sauvegarde/chargement", cal2.Data.Templates.Count == 1 && cal2.Data.IgnoreRegions.Count == 1 && cal2.Data.Thresholds["X"] == 0.5);

            var pipe = new VisionPipeline(); pipe.Add(det); var lw = new LiveWorldView(); var loop = new VisionLoop(new StaticSource(f), pipe, lw, new Logger());
            Check("VisionLoop alimente la vue du monde", loop.Step() && lw.Detections.Count == 1 && lw.PlayerPosition == new PointD(160, 90));
        }

        VisionAdvanced();

        Console.WriteLine("Extras");
        {
            var sc = new Scheduler(); sc.Tasks.Add(new ScheduledTask { Name = "nuit", Profile = "Night", Start = TimeSpan.FromHours(23), Duration = TimeSpan.FromHours(3) });
            var mon2330 = new DateTime(2026, 12, 14, 23, 30, 0); var tue0100 = new DateTime(2026, 12, 15, 1, 0, 0); var tue1200 = new DateTime(2026, 12, 15, 12, 0, 0);
            Check("scheduler : actif avant minuit", sc.ActiveAt(mon2330)?.Name == "nuit");
            Check("scheduler : actif après minuit (plage chevauchante)", sc.ActiveAt(tue0100)?.Name == "nuit");
            Check("scheduler : inactif en journée", sc.ActiveAt(tue1200) == null);
            Check("scheduler : décisions Start/Stop/Switch", sc.Decide(mon2330, false, null).Action == ScheduleAction.Start && sc.Decide(tue1200, true, "Night").Action == ScheduleAction.Stop && sc.Decide(mon2330, true, "Default").Action == ScheduleAction.SwitchProfile && sc.Decide(mon2330, true, "Night").Action == ScheduleAction.None);

            var inner = new RecordingInputSimulator(); var rec = new RecordingDecorator(inner); rec.Start(); rec.KeyDown("w"); await Task.Delay(60); rec.KeyUp("w"); rec.MouseDown(MouseButton.Left); rec.MouseUp(MouseButton.Left); rec.Stop();
            var json = MacroPlayer.Serialize(rec.Events); var back = MacroPlayer.Deserialize(json); var outp = new RecordingInputSimulator();
            await MacroPlayer.PlayAsync(back, outp, 2.0, 1, default);
            Check("macro recorder : enregistre, sérialise, rejoue à l'identique", back.Count == 4 && outp.Events.Take(4).SequenceEqual(new[] { "kd:w", "ku:w", "md:Left", "mu:Left" }));
            var cts = new CancellationTokenSource(); var o2 = new RecordingInputSimulator(); var t = MacroPlayer.PlayAsync(new[] { new RecordedEvent(0, "kd", "w", 0, 0), new RecordedEvent(5, "ku", "w", 0, 0) }, o2, 1, 1, cts.Token);
            await Task.Delay(100); cts.Cancel(); await t;
            Check("macro recorder : annulation relâche les touches", o2.CurrentlyDown.Count == 0);

            var root = Path.Combine(Path.GetTempPath(), "ubm_bk_" + Guid.NewGuid().ToString("N")); var data = Path.Combine(root, "data"); Directory.CreateDirectory(data); File.WriteAllText(Path.Combine(data, "a.json"), "v1");
            var bm = new BackupManager(data, Path.Combine(root, "bk")) { Keep = 3 }; var z = bm.Create(); File.WriteAllText(Path.Combine(data, "a.json"), "v2"); File.WriteAllText(Path.Combine(data, "new.json"), "x");
            bm.Restore(z);
            Check("backup : restauration exacte (fichier modifié restauré, ajout supprimé)", File.ReadAllText(Path.Combine(data, "a.json")) == "v1" && !File.Exists(Path.Combine(data, "new.json")));
            await Task.Delay(5); bm.Create(); await Task.Delay(5); bm.Create(); await Task.Delay(5); bm.Create();
            Check("backup : rotation (garde N)", bm.List().Count == 3); Directory.Delete(root, true);

            var plugins = PluginLoader.FromAssembly(typeof(TestPlugin).Assembly);
            Check("plugins : détection + modules fournis", plugins.Count == 1 && plugins[0].CreateModules().First().Name == "FromPlugin");
            var pb = new Profile(); var ac = AutoConfig.Suggest(pb, FarmGoal.Safe);
            Check("auto-config : suggestion sans modifier le profil d'origine", ac.Profile.Farm.MovementPattern == "Square" && pb.Farm.MovementPattern == "Snake" && ac.Explanations.Count > 0);
            var nc = new NotificationCenter(); int shown = 0; nc.AddSink(new Sink(() => shown++)); nc.Notify("Planters", "prêt"); nc.MutedSources.Add("Planters"); nc.Notify("Planters", "muet"); nc.Notify("Autre", "ok");
            Check("notifications : sinks, historique, sources muettes", shown == 2 && nc.History.Count == 2);
            Check("optimiseur : baisse FPS si CPU haut, monte si bas, stable sinon", PerformanceOptimizer.AdjustFps(10, 30, 10) < 10 && PerformanceOptimizer.AdjustFps(10, 2, 10) > 10 && PerformanceOptimizer.AdjustFps(10, 10, 10) == 10 && PerformanceOptimizer.AdjustFps(2, 90, 10) == 2);
            Check("mises à jour : comparaison de versions", UpdateChecker.IsNewer("1.2.0", "1.10.0") && !UpdateChecker.IsNewer("1.2.0", "1.2.0") && UpdateChecker.IsNewer("v1.0", "1.0.1"));
            var up = await UpdateChecker.CheckAsync("0.1.0", () => Task.FromResult("{\"version\":\"0.2.0\",\"url\":\"u\",\"notes\":\"n\"}"));
            var bad = await UpdateChecker.CheckAsync("0.1.0", () => throw new HttpRequestException());
            Check("mises à jour : manifeste lu, hors-ligne toléré", up?.Version == "0.2.0" && bad == null);

            var st = new StatsStore(); var s1 = st.Begin(); s1.Profile = "A"; s1.TokensCollected = 120; s1.SecondsPerField["Pine"] = 100; s1.StartUtc = DateTime.UtcNow.AddHours(-1); st.End(s1);
            var sp = Path.Combine(Path.GetTempPath(), "st_" + Guid.NewGuid().ToString("N") + ".json"); st.Save(sp); var st2 = StatsStore.Load(sp); File.Delete(sp);
            Check("stats : persistance + agrégats par champ/profil", st2.Sessions.Count == 1 && st2.TotalSecondsByField()["Pine"] == 100 && Math.Abs(st2.TokensPerHourByProfile()["A"] - 120) < 1);
            var mon = new ProcessMonitor(); var (cpu, ram) = mon.Sample(); Check("moniteur CPU/RAM", cpu >= 0 && ram > 1);
        }
        return (pass, fail);
    }
}
sealed class Sink : INotificationSink { private readonly Action _a; public Sink(Action a) { _a = a; } public void Show(AppNotification n) => _a(); }
sealed class StaticSource : IFrameSource { private readonly Frame _f; public StaticSource(Frame f) { _f = f; } public Frame? Capture() => _f; }
