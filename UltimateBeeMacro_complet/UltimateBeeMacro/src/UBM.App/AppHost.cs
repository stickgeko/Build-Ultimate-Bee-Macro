using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Extras;
using UBM.Core.Input;
using UBM.Core.Logging;
using UBM.Core.Modules;
using UBM.Core.Stats;
using UBM.Core.Vision;
using UBM.Vision;
using UBM.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace UBM.App;

/// <summary>Composition racine : assemble moteur, modules, vision, profils, stats. Aucune donnée n'est envoyée sur le réseau.</summary>
public sealed class AppHost
{
    public static string DataDir { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UltimateBeeMacro");
    public string SettingsPath => Path.Combine(DataDir, "settings.json");
    public string StatsPath => Path.Combine(DataDir, "stats.json");
    public string CalibrationPath => Path.Combine(DataDir, "calibration.json");

    public Logger Log { get; }
    public AppSettings Settings { get; }
    public ProfileManager Profiles { get; }
    public Profile Current { get; private set; }
    public StatsStore Stats { get; }
    public SharedState Shared { get; } = new();
    public LiveWorldView World { get; } = new();
    public RecordingDecorator Input { get; }
    public MacroEngine Engine { get; }
    public Calibration Calibration { get; } = new();
    public TemplateMatchDetector Templates { get; } = new();
    public ColorBlobDetector Blobs { get; } = new();
    public VisionPipeline Pipeline { get; } = new();
    public VisionLoop Vision { get; }
    public ScreenCapture Capture { get; } = new();
    public NotificationCenter Notifications { get; } = new();
    public Scheduler Scheduler { get; } = new();
    public BackupManager Backups { get; }
    public ProcessMonitor Monitor { get; } = new();
    public PlanterModule Planters { get; }
    public QuestModule Quests { get; }
    public RecoveryModule Recovery { get; }
    public SessionRecord? Session { get; private set; }
    public Frame? LastFrame { get; private set; }
    public IReadOnlyList<Detection> LastDetections { get; private set; } = Array.Empty<Detection>();
    public event Action<string, string>? Notified;
    public int CurrentFps { get; private set; }
    public double Cpu { get; private set; }
    public double RamMb { get; private set; }

    private CancellationTokenSource? _visionCts;
    private System.Threading.Timer? _secondTimer;

    public AppHost()
    {
        Directory.CreateDirectory(DataDir);
        Log = new Logger(5000, Path.Combine(DataDir, "logs", $"{DateTime.Now:yyyyMMdd}.log"));
        Settings = AppSettings.Load(SettingsPath);
        Profiles = new ProfileManager(Path.Combine(DataDir, "profiles"));
        if (Profiles.List().Count == 0) Profiles.Create("Default");
        Current = Profiles.Exists(Settings.LastProfile) ? Profiles.Load(Settings.LastProfile) : Profiles.Load(Profiles.List()[0]);
        Stats = StatsStore.Load(StatsPath);
        Calibration.Load(CalibrationPath);
        Backups = new BackupManager(DataDir, Path.Combine(Path.GetDirectoryName(DataDir)!, "UltimateBeeMacro_backups"));

        Input = new RecordingDecorator(new SendInputSimulator());
        Notifications.Enabled = Settings.NotificationsEnabled;
        Notifications.AddSink(new ActionSink(n => Notified?.Invoke(n.Source, n.Message)));
        Engine = new MacroEngine(Input, Log, null, World, (s, m) => Notifications.Notify(s, m));

        Planters = new PlanterModule(() => Current); Quests = new QuestModule(() => Current, Shared);
        Recovery = new RecoveryModule(() => Current, Shared, Input);
        Engine.Register(Recovery);
        Engine.Register(new CombatModule(() => Current, Shared, Input));
        Engine.Register(new TokenModule(() => Current, Shared, Input));
        Engine.Register(Planters);
        Engine.Register(new SprinklerModule(() => Current, Shared, Input));
        Engine.Register(new FarmModule(() => Current, Shared, Input));
        Engine.Register(Quests);

        Calibration.LoadTemplatesInto(Templates);
        Pipeline.Add(Templates); Pipeline.Add(Blobs);
        Vision = new VisionLoop(Capture, Pipeline, World, Log, Calibration) { Fps = () => CurrentFps };
        Vision.FrameAnalyzed += (f, d) => { LastFrame = f; LastDetections = d; };
        CurrentFps = Current.Vision.AnalysisFps;
        Capture.WindowTitle = Settings.GameWindowTitle; ApplyVisionSettings();
        Engine.StateChanged += (_, _) => { };
    }

    public void SelectProfile(string name) { Current = Profiles.Load(name); Settings.LastProfile = name; Settings.Save(SettingsPath); CurrentFps = Current.Vision.AnalysisFps; ApplyVisionSettings(); Log.Info("App", $"Profil actif : {name}"); }
    public void SaveCurrent() { Profiles.Save(Current); CurrentFps = Current.Vision.AnalysisFps; ApplyVisionSettings(); }
    public void ResetCurrentToDefaults() { var n = Current.Name; Current = new Profile { Name = n }; Profiles.Save(Current); CurrentFps = Current.Vision.AnalysisFps; Log.Info("App", "Profil remis aux valeurs par défaut"); }
    /// <summary>Applique les réglages de vision du profil actif (confiance, réduction d'image, échelles des templates).</summary>
    public void ApplyVisionSettings()
    {
        var v = Current.Vision; Pipeline.MinConfidence = v.MinConfidence; Templates.Downscale = Math.Clamp(v.Downscale, 1, 4);
        var sc = (v.TemplateScales ?? "1").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => double.TryParse(x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0).Where(d => d >= 0.2 && d <= 4).ToArray();
        Templates.Scales = sc.Length > 0 ? sc : new[] { 1.0 };
    }

    /// <summary>Importe des images (PNG/JPG/BMP, transparence conservée) depuis un dossier. Libellé = nom de fichier (la partie avant « __ » permet plusieurs variantes d'un même libellé).</summary>
    public (int imported, int failed) ImportTemplatesFromFolder(string folder, double threshold, int targetMaxDim)
    {
        int ok = 0, bad = 0; var exts = new[] { ".png", ".jpg", ".jpeg", ".bmp" };
        foreach (var f in Directory.GetFiles(folder).Where(f => exts.Contains(Path.GetExtension(f).ToLowerInvariant())))
        {
            try
            {
                var dec = BitmapDecoder.Create(new Uri(f), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                var conv = new FormatConvertedBitmap(dec.Frames[0], PixelFormats.Bgra32, null, 0); int w = conv.PixelWidth, h = conv.PixelHeight; var buf = new byte[w * h * 4]; conv.CopyPixels(buf, w * 4, 0);
                Calibration.ImportImage(Path.GetFileNameWithoutExtension(f).Split("__")[0], buf, w, h, threshold, targetMaxDim); ok++;
            }
            catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException) { bad++; Log.Warn("Vision", $"Import impossible : {Path.GetFileName(f)} ({e.Message})"); }
        }
        SaveCalibration(); return (ok, bad);
    }

    public void SaveCalibration() { Calibration.Save(CalibrationPath); Templates.Clear(); Calibration.LoadTemplatesInto(Templates); }

    public void StartVision()
    {
        if (_visionCts != null) return;
        _visionCts = new CancellationTokenSource(); var ct = _visionCts.Token;
        ApplyVisionSettings();
        Task.Run(() => Vision.RunAsync(ct));
        _secondTimer ??= new System.Threading.Timer(_ => OnSecond(), null, 1000, 1000);
    }
    public void StopVision() { _visionCts?.Cancel(); _visionCts = null; }
    public bool VisionRunning => _visionCts != null;

    private void OnSecond()
    {
        try
        {
            var (cpu, ram) = Monitor.Sample(); Cpu = cpu; RamMb = ram;
            if (Settings.AutoAdaptFps) CurrentFps = PerformanceOptimizer.AdjustFps(CurrentFps, cpu, Settings.TargetCpuPercent, 2, Math.Max(2, Current.Vision.AnalysisFps * 2));
            if (Engine.State == EngineState.Running && Session != null)
            {
                var f = World.CurrentField ?? Shared.TargetField ?? Current.Farm.PreferredField;
                lock (Session) Session.SecondsPerField[f] = Session.SecondsPerField.GetValueOrDefault(f) + 1;
            }
            var d = Scheduler.Decide(DateTime.Now, Engine.State == EngineState.Running || Engine.State == EngineState.Paused, Current.Name);
            if (Scheduler.Tasks.Count > 0 && d.Action != ScheduleAction.None) ApplyScheduleAsync(d);
        }
        catch (Exception e) { Log.Error("App", e.Message); }
    }

    private async void ApplyScheduleAsync(ScheduleDecision d)
    {
        try
        {
            if (d.Action == ScheduleAction.Stop) await StopAsync();
            else if (d.Action == ScheduleAction.Start) { SelectProfile(d.Task!.Profile); Start(); }
            else if (d.Action == ScheduleAction.SwitchProfile) { SelectProfile(d.Task!.Profile); }
        }
        catch (Exception e) { Log.Error("Scheduler", e.Message); }
    }

    public bool Start()
    {
        if (Engine.State == EngineState.Paused) return Engine.Resume();
        if (Engine.State is EngineState.Stopped or EngineState.Error) Engine.Reset();
        Shared.TokensCollected = 0; Shared.SprinklersPlaced = 0; Shared.Recoveries = 0; Shared.FailedSprinklerPlacements = 0; Shared.FightsWon = 0;
        Session = Stats.Begin(); Session.Profile = Current.Name;
        StartVision();
        var ok = Engine.Start();
        if (!ok) { Stats.Sessions.Remove(Session); Session = null; }
        return ok;
    }
    public bool Pause() => Engine.Pause();
    public async Task StopAsync() { await Engine.StopAsync(); FinishSession(); }
    public void EmergencyStop() { Engine.EmergencyStop(); FinishSession(); }

    private void FinishSession()
    {
        if (Session == null) return;
        lock (Session)
        {
            Session.TokensCollected = Shared.TokensCollected; Session.SprinklersPlaced = Shared.SprinklersPlaced; Session.Recoveries = Shared.Recoveries;
            Session.Errors = Engine.Status().Sum(s => s.TotalErrors);
            Stats.End(Session);
        }
        try { Stats.Save(StatsPath); } catch (IOException e) { Log.Error("Stats", e.Message); }
        Session = null;
    }

    public void SaveAll() { try { SaveCurrent(); Settings.Save(SettingsPath); SaveCalibration(); Stats.Save(StatsPath); } catch (IOException e) { Log.Error("App", e.Message); } }
}

public sealed class ActionSink : INotificationSink { private readonly Action<AppNotification> _a; public ActionSink(Action<AppNotification> a) { _a = a; } public void Show(AppNotification n) => _a(n); }
