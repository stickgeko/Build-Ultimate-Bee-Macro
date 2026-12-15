using UBM.Core.Config;
using UBM.Core.Engine;

namespace UBM.Core.Modules;

public enum QuestKind { CollectResource, DefeatMob, CollectToken, Other }
public sealed class Quest
{
    public required string Id { get; init; }
    public string Giver { get; init; } = "";
    public QuestKind Kind { get; init; }
    public string Resource { get; init; } = "";
    public double Target { get; init; }
    public double Progress { get; set; }
    public bool Done => Progress >= Target;
    public double Remaining => Math.Max(0, Target - Progress);
}

/// <summary>Source des quêtes : saisie manuelle dans l'UI, ou lecteur visuel/OCR branché plus tard.</summary>
public interface IQuestReader { IReadOnlyList<Quest> Read(); }

/// <summary>Suit plusieurs quêtes simultanées, applique les priorités de l'utilisateur et propose le champ adapté.</summary>
public sealed class QuestManager
{
    private readonly Dictionary<string, Quest> _q = new();
    public IReadOnlyCollection<Quest> All => _q.Values;
    public void Upsert(Quest q) { if (_q.TryGetValue(q.Id, out var o)) o.Progress = q.Progress; else _q[q.Id] = q; }
    public void SetProgress(string id, double progress) { if (_q.TryGetValue(id, out var q)) q.Progress = progress; }
    public void Remove(string id) => _q.Remove(id);

    /// <summary>Priorité = position du donneur dans QuestPriority (plus tôt = plus prioritaire) ; à égalité, le moins de reste à faire.</summary>
    public Quest? Next(IReadOnlyList<string> giverPriority)
    {
        int Rank(Quest q) { var i = giverPriority.ToList().IndexOf(q.Giver); return i < 0 ? int.MaxValue : i; }
        return _q.Values.Where(q => !q.Done).OrderBy(Rank).ThenBy(q => q.Remaining).FirstOrDefault();
    }

    public string? FieldFor(Quest q, Profile p)
    {
        if (q.Kind != QuestKind.CollectResource || !p.QuestFieldMap.TryGetValue(q.Resource, out var fields) || fields.Count == 0) return null;
        return fields.Contains(p.Farm.PreferredField) ? p.Farm.PreferredField : fields[0];
    }
}

/// <summary>Règle le champ cible du farm selon la quête prioritaire ; retombe sur le champ préféré sans quête exploitable.</summary>
public sealed class QuestModule : IMacroModule
{
    private readonly Func<Profile> _profile; private readonly SharedState _shared; public QuestManager Manager { get; } = new(); private readonly IQuestReader? _reader;
    public QuestModule(Func<Profile> profile, SharedState shared, IQuestReader? reader = null) { _profile = profile; _shared = shared; _reader = reader; }
    public string Name => "Quests"; public int Priority => 5; public TimeSpan TickInterval => TimeSpan.FromSeconds(2);
    public bool Enabled { get; set; } = true;
    public Availability Availability => _reader == null && Manager.All.Count == 0 ? Availability.NeedsCalibration : Availability.Ready;

    public Task TickAsync(ModuleContext ctx, CancellationToken ct)
    {
        var p = _profile();
        if (_reader != null) foreach (var q in _reader.Read()) Manager.Upsert(q);
        var next = Manager.Next(p.QuestPriority);
        var field = next == null ? null : Manager.FieldFor(next, p);
        if (_shared.TargetField != field) { _shared.TargetField = field; ctx.Log.Info(Name, field == null ? "Retour au champ préféré" : $"Quête {next!.Id} -> champ {field}"); }
        return Task.CompletedTask;
    }
}
