# Ultimate Bee Macro — Architecture (Phase 1)

## Analyse statique de RevolutionMacro.exe
Exécutable PE64 GUI de ~98 Mo, jamais exécuté. Chaînes identifiables : ONNX Runtime (+ DirectML/CUDA), OpenCV, WebView2, SendInput, BitBlt/DXGI (capture d'écran),
polices Go, ainsi que des fichiers de configuration JSON (poids de tokens, zones de champs, scénarios « why token won »). Ces noms ne prouvent pas que chaque
fonctionnalité soit réellement implémentée. Aucun code, ressource ni mécanisme de licence n'a été repris : l'architecture ci-dessous est indépendante.

## Couches
| Projet | Rôle | État |
|---|---|---|
| UBM.Core | Moteur, arbitre, modules (Farm, Recovery, Sprinklers, Planters, Tokens, Combat, Quests), profils, stats, extras (Scheduler, Recorder, Backup, Plugins, AutoConfig, Notifications, Perf, Updates) | Compilé, 101 tests OK |
| UBM.Vision | Template matching NCC, blobs de couleur, calibration, boucle de vision | Compilé, testé sur images synthétiques |
| UBM.Windows | SendInput, capture GDI | Compile ; NON testé sur Windows |
| UBM.App | Interface WPF (15 pages, FR/EN, thème sombre bleu/violet) | NON compilé ici (SDK Linux sans WPF) ; syntaxe vérifiée seulement |
| UBM.Vision.Onnx | Détecteur ONNX Runtime (YOLOv8) | NON compilé ici (NuGet bloqué) ; compilé par la CI |

## Principes
- Un module = une boucle isolée ; erreurs répétées => Faulted sans arrêter les autres.
- ActionArbiter : bails sur ressources ; priorité supérieure préempte (Recovery 100 > Combat 50 > Tokens 30 > Planters 25 > Sprinklers 20 > Farm 10 > Quests 5).
- Arrêt d'urgence synchrone : annule, révoque les bails, relâche toutes les touches. Raccourci global.
- Aucune injection, aucune lecture mémoire, aucun identifiant Roblox manipulé, aucun envoi réseau (hors vérification de mise à jour explicite).
