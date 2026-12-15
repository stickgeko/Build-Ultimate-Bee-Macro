namespace UBM.Core.Extras;

public sealed class ScheduledTask
{
    public string Name { get; set; } = "";
    public string Profile { get; set; } = "Default";
    public TimeSpan Start { get; set; }
    public TimeSpan Duration { get; set; } = TimeSpan.FromHours(1);
    public List<DayOfWeek> Days { get; set; } = Enum.GetValues<DayOfWeek>().ToList();
    public bool Enabled { get; set; } = true;
}

public enum ScheduleAction { None, Start, Stop, SwitchProfile }
public sealed record ScheduleDecision(ScheduleAction Action, ScheduledTask? Task);

/// <summary>Smart Scheduler : décide, à un instant donné, s'il faut démarrer, arrêter ou changer de profil (gère les plages qui passent minuit).</summary>
public sealed class Scheduler
{
    public List<ScheduledTask> Tasks { get; } = new();

    public ScheduledTask? ActiveAt(DateTime local)
    {
        foreach (var t in Tasks.Where(t => t.Enabled).OrderBy(t => t.Start))
        {
            var tod = local.TimeOfDay; var end = t.Start + t.Duration;
            if (tod >= t.Start && tod < end && t.Days.Contains(local.DayOfWeek)) return t;
            if (end > TimeSpan.FromDays(1) && tod < end - TimeSpan.FromDays(1) && t.Days.Contains(local.AddDays(-1).DayOfWeek)) return t;   // chevauche minuit
        }
        return null;
    }

    public ScheduleDecision Decide(DateTime local, bool running, string? currentProfile)
    {
        var a = ActiveAt(local);
        if (a == null) return new(running ? ScheduleAction.Stop : ScheduleAction.None, null);
        if (!running) return new(ScheduleAction.Start, a);
        return currentProfile != a.Profile ? new(ScheduleAction.SwitchProfile, a) : new(ScheduleAction.None, a);
    }
}
