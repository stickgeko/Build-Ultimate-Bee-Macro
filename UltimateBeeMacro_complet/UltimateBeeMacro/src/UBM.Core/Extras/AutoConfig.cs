using UBM.Core.Config;

namespace UBM.Core.Extras;

public enum FarmGoal { Balanced, TokenFocus, Safe, LowResources }
public sealed record AutoConfigResult(Profile Profile, IReadOnlyList<string> Explanations);

/// <summary>Propose une configuration selon l'objectif. Ce sont des SUGGESTIONS de réglages : les valeurs ne sont pas garanties optimales, l'utilisateur ajuste.</summary>
public static class AutoConfig
{
    public static AutoConfigResult Suggest(Profile baseProfile, FarmGoal goal)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(baseProfile);
        var p = System.Text.Json.JsonSerializer.Deserialize<Profile>(json)!; var why = new List<string>();
        switch (goal)
        {
            case FarmGoal.TokenFocus:
                p.Tokens.Enabled = true; p.Tokens.MaxAttemptsPerToken = 3; p.Tokens.MaxAgeSeconds = 8; p.Vision.AnalysisFps = 15;
                why.Add("Tokens activés, 3 tentatives max, 8 s de fraîcheur, vision à 15 FPS pour réagir plus vite.");
                break;
            case FarmGoal.Safe:
                p.Farm.MovementPattern = "Square"; p.Farm.PatternSize = 2; p.Farm.MaxStuckSeconds = 5; p.Combat.Enabled = false; p.Tokens.MaxDistancePx = 350;
                why.Add("Motif Square serré et déplacement limité : reste dans le champ.");
                why.Add("Détection de blocage après 5 s, combat désactivé, tokens proches uniquement.");
                break;
            case FarmGoal.LowResources:
                p.Vision.AnalysisFps = 4; p.Tokens.Enabled = false; p.Farm.MovementPattern = "Snake";
                why.Add("Vision à 4 FPS et tokens désactivés pour réduire CPU/RAM.");
                break;
            default:
                p.Vision.AnalysisFps = 10; p.Tokens.Enabled = true; p.Farm.MovementPattern = "Snake"; p.Farm.PatternSize = 3;
                why.Add("Réglages équilibrés : motif Snake, tokens activés, vision à 10 FPS.");
                break;
        }
        return new(p, why);
    }
}
