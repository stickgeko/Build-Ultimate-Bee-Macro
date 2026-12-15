namespace UBM.Core.Config;

public sealed class FarmSettings
{
    public string PreferredField { get; set; } = "Pine Tree";
    public bool AutoSelectField { get; set; } = false;
    public string MovementPattern { get; set; } = "Snake";
    public int PatternSize { get; set; } = 3;
    public int MaxStuckSeconds { get; set; } = 8;
    public bool HoldClick { get; set; } = true;
    public double SecondsPerUnit { get; set; } = 0.35;
    public double PlayerSpeedPxPerSec { get; set; } = 120;
}

/// <summary>Limites d'un champ dans le repère de la vision (à calibrer par l'utilisateur, aucune valeur inventée par défaut).</summary>
public sealed record FieldBounds(double MinX, double MinY, double MaxX, double MaxY)
{
    public Vision.PointD Center => new((MinX + MaxX) / 2, (MinY + MaxY) / 2);
    public double Width => MaxX - MinX;
    public double Height => MaxY - MinY;
    public bool Contains(Vision.PointD p) => p.X >= MinX && p.X <= MaxX && p.Y >= MinY && p.Y <= MaxY;
}

public sealed class SprinklerSettings
{
    public bool Enabled { get; set; } = true;
    public string Type { get; set; } = "Basic";
    public int Count { get; set; } = 1;
    public double MinSecondsBetweenPlacements { get; set; } = 2;
    public string HotbarKey { get; set; } = "1";
    public double VerifyTolerancePx { get; set; } = 80;
    public int MaxRetries { get; set; } = 2;
}

public sealed class PlanterSettings
{
    public bool Enabled { get; set; } = false;
    public List<PlanterSlot> Slots { get; set; } = new();
}
public sealed record PlanterSlot(string Planter, string Field, int GrowHours);

public sealed class TokenSettings
{
    public bool Enabled { get; set; } = true;
    /// <summary>Poids par type de token (plus grand = plus prioritaire). Un type absent ou à 0 est ignoré.</summary>
    public Dictionary<string, double> Weights { get; set; } = new() { ["HoneyToken"] = 10, ["TokenLink"] = 60, ["Sprinkler"] = 40 };
    public double MaxDistancePx { get; set; } = 600;
    public double MaxAgeSeconds { get; set; } = 6;
    public int MaxAttemptsPerToken { get; set; } = 2;
}

public sealed class CombatSettings { public bool Enabled { get; set; } = false; public bool ResumeFarmAfterFight { get; set; } = true; }
public sealed class VisionSettings
{
    public int AnalysisFps { get; set; } = 10; public double MinConfidence { get; set; } = 0.6; public string? OnnxModelPath { get; set; }
    /// <summary>Échelles des templates, séparées par des virgules (ex. 0.75,1,1.25).</summary>
    public string TemplateScales { get; set; } = "0.75,1,1.25";
    /// <summary>Réduction de l'image avant analyse (1 = pleine résolution, 2 = 4x plus rapide).</summary>
    public int Downscale { get; set; } = 2;
}

/// <summary>Profil complet : tout ce qui change d'une situation de farm à l'autre. Sérialisé en JSON.</summary>
public sealed class Profile
{
    public string Name { get; set; } = "Default";
    public int Version { get; set; } = 1;
    public FarmSettings Farm { get; set; } = new();
    public SprinklerSettings Sprinklers { get; set; } = new();
    public PlanterSettings Planters { get; set; } = new();
    public TokenSettings Tokens { get; set; } = new();
    public CombatSettings Combat { get; set; } = new();
    public VisionSettings Vision { get; set; } = new();
    public List<string> QuestPriority { get; set; } = new();
    /// <summary>Ressource de quête -> champs adaptés (modifiable par l'utilisateur).</summary>
    public Dictionary<string, List<string>> QuestFieldMap { get; set; } = new();
    public Dictionary<string, FieldBounds> Fields { get; set; } = new();
}
