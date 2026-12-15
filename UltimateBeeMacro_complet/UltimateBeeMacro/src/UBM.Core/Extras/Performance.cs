using System.Diagnostics;

namespace UBM.Core.Extras;

/// <summary>Optimiseur : ajuste la fréquence d'analyse visuelle selon la charge CPU de l'application.</summary>
public static class PerformanceOptimizer
{
    public static int AdjustFps(int current, double cpuPercent, double targetCpuPercent, int min = 2, int max = 30)
    {
        if (cpuPercent > targetCpuPercent * 1.2) return Math.Max(min, (int)Math.Floor(current * 0.8));
        if (cpuPercent < targetCpuPercent * 0.7) return Math.Min(max, Math.Max(current + 1, (int)Math.Ceiling(current * 1.1)));
        return current;
    }
}

/// <summary>Mesure CPU (%) et RAM (Mo) du processus courant, pour le Dashboard.</summary>
public sealed class ProcessMonitor
{
    private TimeSpan _lastCpu = Process.GetCurrentProcess().TotalProcessorTime; private DateTime _lastT = DateTime.UtcNow;
    public (double cpuPercent, double ramMb) Sample()
    {
        var p = Process.GetCurrentProcess(); var now = DateTime.UtcNow; var cpu = p.TotalProcessorTime;
        var pct = (cpu - _lastCpu).TotalMilliseconds / Math.Max(1, (now - _lastT).TotalMilliseconds * Environment.ProcessorCount) * 100;
        _lastCpu = cpu; _lastT = now; return (Math.Clamp(pct, 0, 100), p.WorkingSet64 / 1048576.0);
    }
}
