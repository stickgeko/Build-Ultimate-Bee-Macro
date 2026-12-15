using System.Text.Json;

namespace UBM.Core.Extras;

public sealed record UpdateInfo(string Version, string Url, string Notes);

/// <summary>Mise à jour gratuite : lit un manifeste JSON (fichier local ou URL publique, ex. release GitHub). Ne télécharge/installe rien sans action de l'utilisateur ; n'envoie aucune donnée personnelle.</summary>
public static class UpdateChecker
{
    public static bool IsNewer(string current, string candidate)
    {
        static int[] P(string v) => v.TrimStart('v', 'V').Split('-')[0].Split('.').Select(x => int.TryParse(x, out var n) ? n : 0).ToArray();
        var a = P(current); var b = P(candidate);
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++) { var x = i < a.Length ? a[i] : 0; var y = i < b.Length ? b[i] : 0; if (y != x) return y > x; }
        return false;
    }

    public static async Task<UpdateInfo?> CheckAsync(string currentVersion, Func<Task<string>> fetchManifestJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(await fetchManifestJson()); var r = doc.RootElement;
            var info = new UpdateInfo(r.GetProperty("version").GetString() ?? "", r.GetProperty("url").GetString() ?? "", r.TryGetProperty("notes", out var n) ? n.GetString() ?? "" : "");
            return IsNewer(currentVersion, info.Version) ? info : null;
        }
        catch { return null; }   // hors-ligne ou manifeste invalide : pas de mise à jour, jamais de plantage
    }
}
