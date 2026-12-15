using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Input;
using UBM.Core.Logging;
using UBM.Core.Recovery;
using UBM.Core.Stats;
using UBM.Core.Tokens;
using UBM.Core.Vision;

int pass = 0, fail = 0;
void Check(string name, bool ok) { if (ok) { pass++; Console.WriteLine("  OK   " + name); } else { fail++; Console.WriteLine("  FAIL " + name); } }

Console.WriteLine("Engine");
{
    var e = new MacroEngine(new RecordingInputSimulator(), new Logger());
    Check("état initial IDLE", e.State == EngineState.Idle);
    Check("Pause refusée depuis IDLE", !e.Pause());
    Check("Start -> RUNNING", e.Start() && e.State == EngineState.Running);
    Check("Pause -> PAUSED", e.Pause() && e.State == EngineState.Paused);
    Check("Resume -> RUNNING", e.Resume() && e.State == EngineState.Running);
    Check("Recovery -> RECOVERING -> RUNNING", e.BeginRecovery() && e.State == EngineState.Recovering && e.EndRecovery());
    Check("Stop -> STOPPED", await e.StopAsync() && e.State == EngineState.Stopped);
}
{
    var input = new RecordingInputSimulator();
    var e = new MacroEngine(input, new Logger()) { MaxConsecutiveErrors = 3 };
    var good = new CountModule(); var bad = new CrashModule();
    e.Register(good); e.Register(bad); e.Start();
    await Task.Delay(800);
    var st = e.Status();
    Check("module en erreur passe Faulted", st.First(s => s.Name == "Crash").State == ModuleState.Faulted);
    Check("autre module continue de tourner", good.Count > 20 && st.First(s => s.Name == "Count").State == ModuleState.Running);
    Check("moteur reste RUNNING malgré l'erreur", e.State == EngineState.Running);
    await e.StopAsync();
}
{
    var input = new RecordingInputSimulator();
    var e = new MacroEngine(input, new Logger());
    e.Register(new HoldKeyModule()); e.Start(); await Task.Delay(100);
    Check("touche enfoncée pendant le run", input.CurrentlyDown.Contains("k:w"));
    var sw = System.Diagnostics.Stopwatch.StartNew(); e.EmergencyStop(); sw.Stop();
    Check("arrêt d'urgence relâche toutes les entrées", input.CurrentlyDown.Count == 0);
    Check("arrêt d'urgence -> STOPPED rapidement (<1s)", e.State == EngineState.Stopped && sw.ElapsedMilliseconds < 1000);
}
{
    var input = new RecordingInputSimulator();
    var e = new MacroEngine(input, new Logger());
    var m = new CountModule(); e.Register(m); e.Start(); await Task.Delay(100);
    e.Pause(); await Task.Delay(100); var c1 = m.Count; await Task.Delay(150);
    Check("module suspendu pendant PAUSED", m.Count == c1);
    await e.StopAsync();
}

Console.WriteLine("ActionArbiter");
{
    var a = new ActionArbiter();
    var farm = a.TryAcquire("Farm", 10, Resource.Movement | Resource.Keyboard);
    Check("bail initial accordé", farm != null);
    Check("priorité inférieure refusée", a.TryAcquire("Idle", 5, Resource.Movement) == null);
    Check("priorité égale refusée", a.TryAcquire("Other", 10, Resource.Movement) == null);
    Check("ressource disjointe simultanée OK", a.TryAcquire("Cam", 1, Resource.Camera) != null);
    var tok = a.TryAcquire("Tokens", 30, Resource.Movement);
    Check("priorité supérieure préempte", tok != null && farm!.IsRevoked);
    a.Release(tok);
    Check("après libération, bail inférieur possible", a.TryAcquire("Farm", 10, Resource.Movement) != null);
}

Console.WriteLine("Profiles");
{
    var dir = Path.Combine(Path.GetTempPath(), "ubm_test_" + Guid.NewGuid().ToString("N"));
    var pm = new ProfileManager(dir);
    var p = pm.Create("Pine"); p.Farm.PreferredField = "Pine Tree"; p.Tokens.Weights["Haste"] = 33; pm.Save(p);
    Check("création + liste", pm.List().SequenceEqual(new[] { "Pine" }));
    Check("rechargement fidèle", pm.Load("Pine").Tokens.Weights["Haste"] == 33);
    pm.Duplicate("Pine", "Pine2");
    Check("duplication", pm.List().Count == 2 && pm.Load("Pine2").Farm.PreferredField == "Pine Tree");
    var exp = Path.Combine(dir, "export.txt"); pm.Export("Pine", exp);
    pm.Delete("Pine");
    Check("suppression", !pm.Exists("Pine"));
    var imp = pm.Import(exp);
    Check("import restaure le profil", imp.Name == "Pine" && pm.Exists("Pine"));
    var imp2 = pm.Import(exp);
    Check("import sans écrasement renomme", imp2.Name == "Pine_2");
    bool threw = false; try { pm.Create("Pine"); } catch (InvalidOperationException) { threw = true; }
    Check("création doublon refusée", threw);
    Directory.Delete(dir, true);
}

Console.WriteLine("TokenPrioritizer");
{
    var s = new TokenSettings { MaxAttemptsPerToken = 2 };
    var tp = new TokenPrioritizer(s); var now = DateTime.UtcNow; var me = new PointD(0, 0);
    var near = new Detection("a", DetectionKind.Token, "HoneyToken", new PointD(50, 0), 0.9, now);
    var link = new Detection("b", DetectionKind.Token, "TokenLink", new PointD(200, 0), 0.9, now);
    var ignored = new Detection("c", DetectionKind.Token, "Unknown", new PointD(10, 0), 0.9, now);
    var far = new Detection("d", DetectionKind.Token, "TokenLink", new PointD(5000, 0), 0.9, now);
    var old = new Detection("e", DetectionKind.Token, "TokenLink", new PointD(20, 0), 0.9, now.AddSeconds(-60));
    Check("priorité au poids malgré la distance", tp.PickNext(new[] { near, link, ignored, far, old }, me, now)?.Id == "b");
    tp.RecordAttempt("b"); tp.RecordAttempt("b");
    Check("token tenté trop souvent abandonné (anti-boucle)", tp.PickNext(new[] { near, link }, me, now)?.Id == "a");
    Check("rien d'éligible -> null", tp.PickNext(new[] { ignored, far, old }, me, now) == null);
}

Console.WriteLine("StuckDetector");
{
    var t0 = DateTime.UtcNow;
    var sd = new StuckDetector { Window = TimeSpan.FromSeconds(8) };
    for (int i = 0; i <= 16; i++) sd.AddSample(t0.AddSeconds(i * 0.5), new PointD(100 + (i % 2), 100));
    Check("immobile + déplacement commandé = Stuck", sd.Evaluate(true) == Anomaly.Stuck);
    Check("immobile sans commande = rien", sd.Evaluate(false) == Anomaly.None);
    var sd2 = new StuckDetector { Window = TimeSpan.FromSeconds(8) };
    for (int i = 0; i <= 32; i++) { var ang = i * Math.PI / 4; sd2.AddSample(t0.AddSeconds(i * 0.25), new PointD(300 + 120 * Math.Cos(ang), 300 + 120 * Math.Sin(ang))); }
    Check("mouvement circulaire détecté", sd2.Evaluate(true) == Anomaly.Circling);
    var sd3 = new StuckDetector { Window = TimeSpan.FromSeconds(8), FieldBounds = (0, 0, 500, 500) };
    for (int i = 0; i <= 5; i++) sd3.AddSample(t0.AddSeconds(i), new PointD(100 * i + 200, 100));
    Check("sortie du champ détectée", sd3.Evaluate(true) == Anomaly.LeftField);
    var sd4 = new StuckDetector { Window = TimeSpan.FromSeconds(8) };
    for (int i = 0; i <= 16; i++) sd4.AddSample(t0.AddSeconds(i * 0.5), new PointD(i * 30, 50));
    Check("déplacement linéaire normal = rien", sd4.Evaluate(true) == Anomaly.None);
}

Console.WriteLine("Vision + Stats");
{
    var vp = new VisionPipeline { MinConfidence = 0.6 };
    vp.Add(new FakeDetector("ok", 0.9)); vp.Add(new FakeDetector("low", 0.3)); vp.Add(new FakeDetector("crash", 0.9, true));
    var res = vp.Analyze(new Frame(1, 1, new byte[4], DateTime.UtcNow));
    Check("filtre confiance + isole détecteur en panne", res.Count == 1 && vp.LastErrors.Count == 1);
    var store = new StatsStore(); var s = store.Begin(); s.TokensCollected = 7; store.End(s);
    Check("export CSV", store.ExportCsv().Contains(",7,0,0"));
    Check("export JSON", store.ExportJson().Contains("\"TokensCollected\": 7"));
}

var (p2, f2) = await ModuleTests.RunAsync(); pass += p2; fail += f2;
Console.WriteLine($"\nRésultat : {pass} réussis, {fail} échoués");
return fail == 0 ? 0 : 1;

