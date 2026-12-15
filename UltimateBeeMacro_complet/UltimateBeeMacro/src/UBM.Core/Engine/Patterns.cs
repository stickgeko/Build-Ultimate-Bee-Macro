namespace UBM.Core.Engine;

public readonly record struct MoveStep(IReadOnlyList<string> Keys, double Seconds);

/// <summary>Générateurs de motifs de farm (configurables). size = nombre d'unités de largeur du motif, unit = secondes par unité.</summary>
public static class FarmPatterns
{
    public static readonly string[] Names = { "Snake", "Square", "Spiral", "Diagonal", "Random" };

    public static IEnumerable<MoveStep> Generate(string name, int size, double unit, int seed = 0)
    {
        size = Math.Max(1, size);
        return name switch
        {
            "Snake" => Snake(size, unit),
            "Square" => Square(size, unit),
            "Spiral" => Spiral(size, unit),
            "Diagonal" => Diagonal(size, unit),
            "Random" => RandomWalk(size, unit, seed),
            _ => throw new ArgumentException($"Motif inconnu : {name}")
        };
    }

    private static MoveStep S(double sec, params string[] keys) => new(keys, sec);

    private static IEnumerable<MoveStep> Snake(int n, double u)
    {
        for (int i = 0; i < n; i++)
        {
            yield return S(u * 2, i % 2 == 0 ? "d" : "a");
            yield return S(u * 0.5, "s");
        }
        for (int i = n - 1; i >= 0; i--)
        {
            yield return S(u * 2, i % 2 == 0 ? "a" : "d");
            yield return S(u * 0.5, "w");
        }
    }
    private static IEnumerable<MoveStep> Square(int n, double u)
    { yield return S(u * n, "d"); yield return S(u * n, "s"); yield return S(u * n, "a"); yield return S(u * n, "w"); }

    private static IEnumerable<MoveStep> Spiral(int n, double u)
    {
        var dirs = new[] { "d", "s", "a", "w" };
        for (int i = 0; i < n * 2; i++) yield return S(u * (1 + i / 2), dirs[i % 4]);
        for (int i = n * 2 - 1; i >= 0; i--) yield return S(u * (1 + i / 2), dirs[(i + 2) % 4]);
    }
    private static IEnumerable<MoveStep> Diagonal(int n, double u)
    { yield return S(u * n, "d", "s"); yield return S(u * n, "a", "w"); yield return S(u * n, "a", "s"); yield return S(u * n, "d", "w"); }

    private static IEnumerable<MoveStep> RandomWalk(int n, double u, int seed)
    {
        var r = new Random(seed); var dirs = new[] { "w", "a", "s", "d" };
        var net = (x: 0, y: 0);
        for (int i = 0; i < n * 4; i++)
        {
            var d = dirs[r.Next(4)];
            // revient vers le centre si on s'éloigne trop : garde le personnage dans le champ
            if (Math.Abs(net.x) > n) d = net.x > 0 ? "a" : "d"; else if (Math.Abs(net.y) > n) d = net.y > 0 ? "w" : "s";
            net = d switch { "d" => (net.x + 1, net.y), "a" => (net.x - 1, net.y), "s" => (net.x, net.y + 1), _ => (net.x, net.y - 1) };
            yield return S(u, d);
        }
    }
}
