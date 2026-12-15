using UBM.Core.Config;
using UBM.Core.Vision;

namespace UBM.Core.Tokens;

/// <summary>
/// Choisit le prochain token à ramasser. Score = poids du type / (1 + distance/échelle). Les tokens trop vieux, trop loin,
/// de poids 0, ou déjà tentés trop souvent sont ignorés : c'est ce qui empêche la boucle infinie de déplacement.
/// </summary>
public sealed class TokenPrioritizer
{
    private readonly TokenSettings _s;
    private readonly Dictionary<string, int> _attempts = new();
    public TokenPrioritizer(TokenSettings s) { _s = s; }

    public Detection? PickNext(IEnumerable<Detection> detections, PointD player, DateTime nowUtc)
    {
        Detection? best = null; double bestScore = 0;
        foreach (var d in detections)
        {
            if (d.Kind != DetectionKind.Token) continue;
            if (!_s.Weights.TryGetValue(d.Label, out var w) || w <= 0) continue;
            if ((nowUtc - d.SeenUtc).TotalSeconds > _s.MaxAgeSeconds) continue;
            var dist = player.DistanceTo(d.Position);
            if (dist > _s.MaxDistancePx) continue;
            if (_attempts.TryGetValue(d.Id, out var a) && a >= _s.MaxAttemptsPerToken) continue;
            var score = w / (1 + dist / 150.0);
            if (score > bestScore) { bestScore = score; best = d; }
        }
        return best;
    }

    public void RecordAttempt(string tokenId) => _attempts[tokenId] = _attempts.GetValueOrDefault(tokenId) + 1;
    public void Forget(string tokenId) => _attempts.Remove(tokenId);
    public void Clear() => _attempts.Clear();
}
