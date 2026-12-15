using System.Text.Json;
using UBM.Core.Input;

namespace UBM.Core.Extras;

public sealed record RecordedEvent(double AtSeconds, string Type, string? Key, int Dx, int Dy);

/// <summary>Décorateur : transmet les entrées au vrai simulateur ET les enregistre avec leur horodatage.</summary>
public sealed class RecordingDecorator : IInputSimulator
{
    private readonly IInputSimulator _inner; private readonly System.Diagnostics.Stopwatch _sw = new();
    public List<RecordedEvent> Events { get; } = new(); public bool Recording { get; private set; }
    public RecordingDecorator(IInputSimulator inner) { _inner = inner; }
    public void Start() { Events.Clear(); _sw.Restart(); Recording = true; }
    public void Stop() { Recording = false; _sw.Stop(); }
    private void R(string t, string? k = null, int dx = 0, int dy = 0) { if (Recording) lock (Events) Events.Add(new(_sw.Elapsed.TotalSeconds, t, k, dx, dy)); }
    public void KeyDown(string key) { R("kd", key); _inner.KeyDown(key); }
    public void KeyUp(string key) { R("ku", key); _inner.KeyUp(key); }
    public void MouseDown(MouseButton b) { R("md", b.ToString()); _inner.MouseDown(b); }
    public void MouseUp(MouseButton b) { R("mu", b.ToString()); _inner.MouseUp(b); }
    public void MouseMoveRelative(int dx, int dy) { R("mm", null, dx, dy); _inner.MouseMoveRelative(dx, dy); }
    public void ReleaseAll() => _inner.ReleaseAll();
}

public static class MacroPlayer
{
    public static string Serialize(IEnumerable<RecordedEvent> e) => JsonSerializer.Serialize(e, new JsonSerializerOptions { WriteIndented = true });
    public static List<RecordedEvent> Deserialize(string json) => JsonSerializer.Deserialize<List<RecordedEvent>>(json) ?? new();

    /// <summary>Rejoue la séquence (vitesse réglable, boucle optionnelle). Relâche toujours les entrées à la fin ou en cas d'annulation.</summary>
    public static async Task PlayAsync(IReadOnlyList<RecordedEvent> ev, IInputSimulator input, double speed, int loops, CancellationToken ct)
    {
        try
        {
            for (int l = 0; (loops <= 0 || l < loops) && !ct.IsCancellationRequested; l++)
            {
                double prev = 0;
                foreach (var e in ev)
                {
                    var wait = (e.AtSeconds - prev) / Math.Max(0.01, speed); prev = e.AtSeconds;
                    if (wait > 0) await Task.Delay(TimeSpan.FromSeconds(wait), ct);
                    switch (e.Type)
                    {
                        case "kd": input.KeyDown(e.Key!); break;
                        case "ku": input.KeyUp(e.Key!); break;
                        case "md": input.MouseDown(Enum.Parse<MouseButton>(e.Key!)); break;
                        case "mu": input.MouseUp(Enum.Parse<MouseButton>(e.Key!)); break;
                        case "mm": input.MouseMoveRelative(e.Dx, e.Dy); break;
                    }
                }
                if (loops <= 0 && ev.Count == 0) break;
            }
        }
        catch (OperationCanceledException) { }
        finally { input.ReleaseAll(); }
    }
}
