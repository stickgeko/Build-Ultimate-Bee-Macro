using UBM.Core.Config;
using UBM.Core.Engine;
using UBM.Core.Input;
using UBM.Core.Logging;
using UBM.Core.Recovery;
using UBM.Core.Stats;
using UBM.Core.Tokens;
using UBM.Core.Vision;

class CountModule : IMacroModule
{
    public string Name { get; init; } = "Count"; public int Priority => 10; public TimeSpan TickInterval => TimeSpan.FromMilliseconds(5);
    public bool Enabled { get; set; } = true; public int Count;
    public Task TickAsync(ModuleContext c, CancellationToken ct) { Interlocked.Increment(ref Count); return Task.CompletedTask; }
}
class CrashModule : IMacroModule
{
    public string Name => "Crash"; public int Priority => 10; public TimeSpan TickInterval => TimeSpan.FromMilliseconds(5);
    public bool Enabled { get; set; } = true;
    public Task TickAsync(ModuleContext c, CancellationToken ct) => throw new InvalidOperationException("boom");
}
class HoldKeyModule : IMacroModule
{
    public string Name => "Hold"; public int Priority => 10; public TimeSpan TickInterval => TimeSpan.FromMilliseconds(5);
    public bool Enabled { get; set; } = true;
    public Task TickAsync(ModuleContext c, CancellationToken ct) { c.Input.KeyDown("w"); return Task.CompletedTask; }
}


class FakeDetector : IDetector
{
    private readonly double _c; private readonly bool _crash;
    public FakeDetector(string n, double c, bool crash = false) { Name = n; _c = c; _crash = crash; }
    public string Name { get; }
    public IReadOnlyList<Detection> Detect(Frame f) => _crash ? throw new Exception("x") : new[] { new Detection(Name, DetectionKind.Token, "HoneyToken", new PointD(0, 0), _c, DateTime.UtcNow) };
}
