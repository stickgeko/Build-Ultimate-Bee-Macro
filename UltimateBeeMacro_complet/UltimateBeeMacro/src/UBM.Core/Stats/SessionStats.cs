using System.Text;
using System.Text.Json;

namespace UBM.Core.Stats;

public sealed class SessionRecord
{
    public DateTime StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public Dictionary<string, double> SecondsPerField { get; set; } = new();
    public int TokensCollected { get; set; }
    public int SprinklersPlaced { get; set; }
    public int Errors { get; set; }
    public int Recoveries { get; set; }
    public string Profile { get; set; } = "";
    public TimeSpan Duration => (EndUtc ?? DateTime.UtcNow) - StartUtc;
}

/// <summary>Historique de sessions avec export CSV/JSON (la persistance SQLite est prévue côté UBM.Data).</summary>
public sealed class StatsStore
{
    public List<SessionRecord> Sessions { get; } = new();
    public SessionRecord Begin() { var s = new SessionRecord { StartUtc = DateTime.UtcNow }; Sessions.Add(s); return s; }
    public void End(SessionRecord s) => s.EndUtc = DateTime.UtcNow;

    /// <summary>Temps total de farm par champ, toutes sessions confondues.</summary>
    public Dictionary<string, double> TotalSecondsByField() => Sessions.SelectMany(x => x.SecondsPerField).GroupBy(kv => kv.Key).ToDictionary(g => g.Key, g => g.Sum(kv => kv.Value));
    /// <summary>Efficacité par profil : tokens/heure (sessions de plus de 10 s).</summary>
    public Dictionary<string, double> TokensPerHourByProfile() => Sessions.Where(x => x.Duration.TotalSeconds > 10).GroupBy(x => x.Profile)
        .ToDictionary(g => g.Key, g => g.Sum(x => x.TokensCollected) / Math.Max(1e-9, g.Sum(x => x.Duration.TotalHours)));
    public TimeSpan TotalRuntime => TimeSpan.FromSeconds(Sessions.Sum(x => x.Duration.TotalSeconds));

    public void Save(string path) { var t = path + ".tmp"; File.WriteAllText(t, ExportJson()); File.Move(t, path, true); }
    public static StatsStore Load(string path)
    {
        var st = new StatsStore();
        if (File.Exists(path)) { try { st.Sessions.AddRange(JsonSerializer.Deserialize<List<SessionRecord>>(File.ReadAllText(path)) ?? new()); } catch (JsonException) { } }
        return st;
    }

    public string ExportJson() => JsonSerializer.Serialize(Sessions, new JsonSerializerOptions { WriteIndented = true });

    public string ExportCsv()
    {
        var sb = new StringBuilder("start_utc,end_utc,duration_s,tokens,sprinklers,errors\n");
        foreach (var s in Sessions)
            sb.AppendLine(string.Join(',', s.StartUtc.ToString("O"), s.EndUtc?.ToString("O") ?? "", ((int)s.Duration.TotalSeconds).ToString(), s.TokensCollected, s.SprinklersPlaced, s.Errors));
        return sb.ToString();
    }
}
