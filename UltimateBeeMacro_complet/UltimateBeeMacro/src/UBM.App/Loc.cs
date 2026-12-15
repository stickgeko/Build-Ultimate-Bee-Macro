namespace UBM.App;

/// <summary>Localisation FR/EN : Loc.L("français", "english"). Le changement de langue reconstruit les pages.</summary>
public static class Loc
{
    public static string Lang { get; set; } = "fr";
    public static string L(string fr, string en) => Lang == "en" ? en : fr;
}

/// <summary>Documentation de chaque paramètre (affichée sous le champ dans l'UI).</summary>
public static class Docs
{
    private static readonly Dictionary<string, (string fr, string en)> D = new()
    {
        ["Farm.PreferredField"] = ("Champ où la macro farme (vous pouvez le changer dans Field Manager).", "Field where the macro farms."),
        ["Farm.AutoSelectField"] = ("Réservé : sélection automatique du champ (non implémentée dans cette version).", "Reserved: automatic field selection (not implemented in this version)."),
        ["Farm.MovementPattern"] = ("Motif de déplacement dans le champ.", "Movement pattern inside the field."),
        ["Farm.PatternSize"] = ("Largeur du motif en unités (plus grand = couvre plus de surface).", "Pattern width in units (bigger covers more area)."),
        ["Farm.MaxStuckSeconds"] = ("Secondes d'immobilité avant que Smart Recovery intervienne.", "Seconds without movement before Smart Recovery acts."),
        ["Farm.HoldClick"] = ("Maintient le clic gauche pour utiliser l'outil pendant le farm.", "Holds left click to use the tool while farming."),
        ["Farm.SecondsPerUnit"] = ("Durée en secondes d'une unité de déplacement (dépend de votre vitesse de jeu).", "Seconds per movement unit (depends on your in-game speed)."),
        ["Farm.PlayerSpeedPxPerSec"] = ("Vitesse estimée du personnage en pixels/s pour calculer les durées de marche. À calibrer.", "Estimated character speed in px/s used to compute walk durations. Calibrate."),
        ["Sprinklers.Enabled"] = ("Active le placement automatique des sprinklers.", "Enables automatic sprinkler placement."),
        ["Sprinklers.Type"] = ("Libellé informatif du type de sprinkler utilisé.", "Informational label of the sprinkler type used."),
        ["Sprinklers.Count"] = ("Nombre de sprinklers à poser (1 à 9).", "Number of sprinklers to place (1 to 9)."),
        ["Sprinklers.MinSecondsBetweenPlacements"] = ("Délai minimal entre deux séries de placements.", "Minimum delay between placement rounds."),
        ["Sprinklers.HotbarKey"] = ("Touche de la hotbar contenant le sprinkler (ex. 1).", "Hotbar key holding the sprinkler (e.g. 1)."),
        ["Sprinklers.VerifyTolerancePx"] = ("Distance maximale (px) entre la cible et le sprinkler détecté pour valider le placement.", "Max distance (px) between target and detected sprinkler to confirm placement."),
        ["Sprinklers.MaxRetries"] = ("Nombre de nouvelles tentatives si le placement n'est pas confirmé.", "Retries when placement is not confirmed."),
        ["Planters.Enabled"] = ("Active la gestion des planters (nécessite des actions de jeu calibrées).", "Enables planter management (needs calibrated game actions)."),
        ["Tokens.Enabled"] = ("Active la collecte de tokens.", "Enables token collection."),
        ["Tokens.MaxDistancePx"] = ("Distance maximale (px) pour considérer un token.", "Max distance (px) to consider a token."),
        ["Tokens.MaxAgeSeconds"] = ("Âge maximal d'une détection avant d'être ignorée.", "Max age of a detection before it is ignored."),
        ["Tokens.MaxAttemptsPerToken"] = ("Tentatives max par token : évite les boucles infinies.", "Max attempts per token: prevents endless loops."),
        ["Tokens.Weights"] = ("Poids par type de token (0 = ignoré). Les libellés doivent correspondre à vos templates.", "Weight per token type (0 = ignored). Labels must match your templates."),
        ["Combat.Enabled"] = ("Active le combat contre les ennemis détectés.", "Enables fighting detected enemies."),
        ["Combat.ResumeFarmAfterFight"] = ("Le farm reprend automatiquement après le combat.", "Farming resumes automatically after combat."),
        ["Vision.AnalysisFps"] = ("Analyses d'image par seconde (plus haut = plus réactif, plus de CPU).", "Image analyses per second (higher = more reactive, more CPU)."),
        ["Vision.MinConfidence"] = ("Confiance minimale (0–1) pour accepter une détection.", "Minimum confidence (0–1) to accept a detection."),
        ["Vision.OnnxModelPath"] = ("Chemin d'un modèle ONNX local (non utilisé dans cette build).", "Path to a local ONNX model (unused in this build)."),
        ["Vision.TemplateScales"] = ("Échelles testées pour chaque image de référence (ex. 0.75,1,1.25). Plus d'échelles = plus tolérant mais plus lent.", "Scales tried for each reference image (e.g. 0.75,1,1.25). More scales = more tolerant but slower."),
        ["Vision.Downscale"] = ("Réduction de l'image avant analyse : 1 = précis, 2 = ~4x plus rapide, 3-4 = très rapide mais moins précis.", "Image reduction before analysis: 1 = precise, 2 = ~4x faster, 3-4 = very fast but less precise."),
        ["App.Language"] = ("Langue de l'interface (fr / en).", "Interface language (fr / en)."),
        ["App.NotificationsEnabled"] = ("Affiche les notifications importantes.", "Shows important notifications."),
        ["App.AutoAdaptFps"] = ("Réduit/augmente automatiquement la fréquence d'analyse selon le CPU.", "Automatically lowers/raises analysis rate based on CPU."),
        ["App.TargetCpuPercent"] = ("CPU visé (%) pour l'optimiseur de performances.", "Target CPU (%) for the performance optimizer."),
        ["App.GameWindowTitle"] = ("Titre de la fenêtre à capturer. Vide/introuvable = écran principal.", "Window title to capture. Empty/not found = primary screen."),
        ["App.HotkeyStart"] = ("Raccourci global : démarrer/reprendre (ex. F6).", "Global hotkey: start/resume (e.g. F6)."),
        ["App.HotkeyPause"] = ("Raccourci global : pause.", "Global hotkey: pause."),
        ["App.HotkeyStop"] = ("Raccourci global : arrêt normal.", "Global hotkey: normal stop."),
        ["App.HotkeyEmergency"] = ("Raccourci global : ARRÊT D'URGENCE (relâche toutes les touches).", "Global hotkey: EMERGENCY STOP (releases all keys)."),
        ["App.UpdateManifestUrl"] = ("URL d'un manifeste JSON de version (ex. fichier raw GitHub). Vide = désactivé.", "URL of a JSON version manifest (e.g. GitHub raw file). Empty = disabled."),
    };
    public static string Get(string key) => D.TryGetValue(key, out var v) ? (Loc.Lang == "en" ? v.en : v.fr) : "";
}
