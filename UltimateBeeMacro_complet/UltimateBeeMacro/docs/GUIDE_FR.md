# Guide d'utilisation — Ultimate Bee Macro (version 0.1.0)

## Ce qui est fourni, et ce qui ne l'est pas
Fonctionne et testé automatiquement (101 tests) : moteur, priorités, profils, tokens, farm (motifs), sprinklers, planters (temps), combat, quêtes (saisie manuelle),
récupération, vision (template matching + blobs de couleur), calibration, scheduler, recorder, backup, plugins, stats, mises à jour.
NON testé en conditions réelles : l'interface WPF, la capture d'écran (GDI) et l'envoi des touches (SendInput) — ils n'ont pu être compilés/exécutés que sur Windows.
Non fourni : Hive Manager, lecture OCR des quêtes, sélection automatique du champ, actions de jeu pour les planters (poser/récolter), modèle ONNX,
base SQLite (les stats sont en JSON). Aucune donnée de jeu (coordonnées, couleurs de tokens) n'est inventée : tout se calibre.

## Installation
1. Récupérez `UltimateBeeMacro_Setup.exe` (ou `UltimateBeeMacro.exe` seul) depuis les artefacts GitHub Actions (voir README).
2. Installez (aucun droit administrateur). Aucun compte, aucun abonnement.

## Premier lancement (ordre conseillé)
1. **Settings** : langue, raccourcis (défaut F6 démarrer, F7 pause, F8 arrêt, F9 ARRÊT D'URGENCE), titre de la fenêtre du jeu (Roblox).
2. **AI Vision** > Lancer la vision. Le Visual Debugger montre l'image capturée et les détections.
3. **Calibration** : pour chaque élément à reconnaître (token, sprinkler…), notez sa zone (x, y, largeur, hauteur) sur l'image et cliquez « Apprendre ».
   Le libellé doit correspondre à Token Collection (ex. un template « Sprinkler » sert au module Sprinklers).
4. **Field Manager** : choisissez le champ, placez votre personnage dans deux coins et cliquez les boutons de calibration.
5. **Macro** : choisissez le motif, ajustez `PlayerSpeedPxPerSec` et `SecondsPerUnit` en observant le personnage.
6. **Dashboard** > Démarrer. Arrêt immédiat : F9 ou le bouton rouge.

## Images de référence (tokens, sprinklers, ennemis…)
Deux méthodes, dans **AI Vision** :
- **A. Depuis votre jeu (recommandé)** : lancez la vision, faites glisser la souris sur l'image pour entourer un token, saisissez le libellé (ex. `HoneyToken`) et cliquez « Apprendre ». Taille et rendu sont exacts.
- **B. Import d'un dossier d'images** : téléchargez vous-même des icônes (par ex. depuis la page « Ability Tokens » du wiki Bee Swarm Simulator sur Fandom), mettez-les dans un dossier, nommez chaque fichier comme le libellé voulu (`HoneyToken.png`, variantes : `HoneyToken__2.png`), puis « Choisir un dossier et importer ». La transparence des PNG est respectée ; la taille cible (px) adapte l'icône à la taille en jeu ; `TemplateScales` tolère les écarts de taille.
Les images du wiki n'ont pas le rendu exact du jeu (taille, effets) : si les détections sont mauvaises, utilisez la méthode A. Les images restent sur votre PC et ne sont pas incluses dans l'application.
Vérifiez toujours le résultat dans le Visual Debugger avant de démarrer la macro ; ajustez `MinConfidence`, `Downscale` (2 = rapide, 1 = précis) et `TemplateScales`.

## Configuration
Chaque paramètre est documenté sous son champ dans l'application. Les profils sont des fichiers JSON dans `%AppData%\UltimateBeeMacro\profiles`.
Les sauvegardes sont dans `%AppData%\UltimateBeeMacro_backups`.

## Plugins
Déposez une DLL implémentant `UBM.Core.Extras.IPlugin` dans un dossier `plugins` (chargement à brancher sur le dossier de votre choix). N'installez que des plugins de confiance.

## Mises à jour
Settings > URL de manifeste (voir `update-manifest.example.json`, hébergeable gratuitement sur GitHub). Rien n'est téléchargé ni installé automatiquement.

## Avertissement
L'automatisation peut contrevenir aux conditions d'utilisation de Roblox et entraîner des sanctions sur le compte. L'application n'injecte rien dans le jeu, ne lit pas sa mémoire,
et ne touche jamais à vos identifiants Roblox, mais le risque de sanction reste le vôtre.
