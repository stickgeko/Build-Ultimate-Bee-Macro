using System.Text.Json;

namespace UBM.App;

/// <summary>Réglages de l'application (hors profils). Sauvegardés en JSON dans %AppData%\UltimateBeeMacro.</summary>
public sealed class AppSettings
{
    public string Language { get; set; } = "fr";
    public string Accent { get; set; } = "Blue";
    public string LastProfile { get; set; } = "Default";
    public bool NotificationsEnabled { get; set; } = true;
    public bool AutoAdaptFps { get; set; } = true;
    public double TargetCpuPercent { get; set; } = 15;
    public string GameWindowTitle { get; set; } = "Roblox";
    public string HotkeyStart { get; set; } = "F6";
    public string HotkeyPause { get; set; } = "F7";
    public string HotkeyStop { get; set; } = "F8";
    public string HotkeyEmergency { get; set; } = "F9";
    public string UpdateManifestUrl { get; set; } = "";

    public static AppSettings Load(string path)
    {
        try { if (File.Exists(path)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new(); } catch (JsonException) { }
        return new();
    }
    public void Save(string path) { var t = path + ".tmp"; File.WriteAllText(t, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); File.Move(t, path, true); }
}
