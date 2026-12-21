# FanControl

Contrôle des ventilateurs pour portable **Clevo** — petite application Windows 10/11 en C# (WinForms, .NET Framework 4.x, x86), sans installation, qui vit dans la zone de notification et pilote les ventilateurs directement via l'EC Clevo (`ClevoEcInfo.dll`).

![Fenêtre principale — mode PERSO](docs/captures/01-principal-perso.png)

## Aperçu

| Mode ÉCO (ventilos auto + turbo coupé) | Presets de courbe |
|---|---|
| ![Mode ÉCO](docs/captures/02-mode-eco.png) | ![Presets](docs/captures/03-presets.png) |

| Menu de l'icône (zone de notification) | Icône sur la barre des tâches |
|---|---|
| ![Menu tray](docs/captures/04-menu-tray.png) | ![Icône tray](docs/captures/05-icone-tray.png) |

![Icône en toutes tailles](outils/apercu_icone.png)

## Fonctionnalités

### Trois modes

- **ÉCO** — les ventilateurs sont rendus à l'EC (courbe automatique du constructeur) et le turbo est coupé (`PROCTHROTTLEMAX` à 99 % au lieu de 100 % → plafond ~2 GHz au lieu de ~3,7 GHz). Badge `TURBO OFF`.
- **PERSO** — applique une **courbe personnalisée** à chaque ventilateur selon sa propre température :
  - 8 points réglables : 30, 40, 50, 60, 70, 80, 90, 100 °C (20 % à 100 %, interpolation linéaire) ;
  - les ventilos montent immédiatement mais **redescendent progressivement** (4 %/s max) pour éviter le yo-yo ;
  - marqueurs live sur la courbe (position = température actuelle → vitesse appliquée).
- **MAX** — les deux ventilateurs à 100 %, turbo actif.

### Courbe et presets

- **Éditeur de courbe** : glisser un point à la souris, ou au clavier `←` `→` pour choisir un point et `↑` `↓` pour changer sa valeur (`Maj` = ±5 %).
- **Presets nommés** : créer (« NOUVEAU »), activer (liste déroulante), supprimer (« SUPPR. »). Le preset actif est modifié automatiquement quand on déplace un point et sauvegardé à chaque relâché de souris.
- **VENTILOS LIÉS** : les deux ventilateurs suivent la plus chaude des deux températures.
- Fichier `presets.txt` dans `%AppData%\FanControl\` (écriture atomique : fichier temporaire puis remplacement).

Presets fournis par défaut :

| Preset | 30 °C | 40 °C | 50 °C | 60 °C | 70 °C | 80 °C | 90 °C | 100 °C |
|---|---|---|---|---|---|---|---|---|
| **Équilibré** | 20 % | 20 % | 30 % | 40 % | 55 % | 80 % | 100 % | 100 % |
| Silencieux | 20 % | 20 % | 20 % | 25 % | 35 % | 55 % | 80 % | 100 % |
| Performant | 30 % | 35 % | 45 % | 60 % | 80 % | 100 % | 100 % | 100 % |

### Sécurité matérielle

- **Sécurité 90 °C** — en mode Perso, les ventilateurs passent à 100 % dès 90 °C et y restent jusqu'à redescendre sous 85 °C (`SÉCURITÉ 90°C · 100 %` dans l'en-tête de la courbe).
- **Capteur illisible** — si les températures sont invalides pendant 3 s, l'EC reprend la main : la carte affiche `--` / `CAPTEUR ?`, une notification prévient, la courbe indique `CAPTEUR KO · AUTO EC`.
- **Veille / réveil** — l'EC garde la main pendant la mise en veille ; au réveil, l'application réécrit tout (avec un filet de sécurité si l'événement de réveil n'arrive pas).
- **Plantage / « Fin de tâche »** — les ventilateurs sont rendus à l'EC, le turbo est remis dans son état d'origine, un message s'affiche et l'erreur est notée dans `%AppData%\FanControl\erreurs.log`.
- **Turbo d'origine** — enregistré sur disque (`turbo-origine.txt`) **avant** toute modification, et rétabli à la sortie ou au lancement suivant si l'application avait planté.

### Zone de notification et démarrage

- La **croix** ne quitte pas : la fenêtre se cache et l'application continue de piloter les ventilateurs. **Double-clic** sur l'icône pour rouvrir.
- **Menu de l'icône** : `OUVRIR FANCONTROL`, `ÉCO` / `PERSO` / `MAX`, `VENTILOS LIÉS`, `DÉMARRER AVEC WINDOWS`, `QUITTER` (seule vraie sortie : remet ventilos auto + turbo d'origine).
- **Instance unique** : relancer l'exe alors que l'application est cachée ré-affiche simplement la fenêtre existante.
- **Démarrer avec Windows** : interrupteur dans la fenêtre et dans le menu de l'icône → clé `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` = `"…\FanControl.exe" --tray` (démarrage discret dans la zone de notification). Si l'exe est déplacé, la clé est mise à jour au lancement suivant.
- Infobulle live : `FanControl · Perso · CPU 56°C · GPU 51°C`.

### Divers

- Navigation **clavier** complète : `Tab` pour passer d'un contrôle à l'autre, `Espace` / `Entrée` pour activer ; `F4` ou `Alt+↓` ouvre la liste des presets.
- Affichage net à 125 % / 150 % (`gdiScaling` dans le manifeste).
- Interface sombre noir / violet `#7427D8`, polices Bahnschrift + Consolas, angles chanfreinés.

## Prérequis

- Portable **Clevo** dont l'EC est pilotable par `ClevoEcInfo.dll` (déjà présent dans le dépôt) et le pilote `zntport` installé ;
- Windows 10 / 11 x64 — l'exe est compilé en **x86** car la DLL Clevo est 32 bits ;
- .NET Framework 4.x (présent d'origine sur Windows) — aucune installation, pas de droits administrateur nécessaires.

## Compilation

Fermer l'application (icône tray → **QUITTER**), puis **double-cliquer sur `compiler.bat`**. Équivalent en ligne de commande :

```powershell
& 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 `
  /win32icon:fan.ico /win32manifest:app.manifest /resource:fan.ico,FanControl.fan.ico `
  /out:FanControl.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll FanControl.cs
```

- `csc.exe` **32 bits** (`Framework\v4.0.30319`, pas `Framework64`) + `/platform:x86` ;
- `/codepage:65001` : le source est en UTF-8 sans BOM (accents) ;
- `/win32manifest:app.manifest` : manifeste (échelle 125/150 %) ;
- `/win32icon:fan.ico` + `/resource:fan.ico,FanControl.fan.ico` : icône multi-tailles de l'exe et icône embarquée pour la zone de notification.

Régénérer l'icône (générateur fourni dans `outils/`) :

```bat
csc /nologo /r:System.Drawing.dll /out:GenererIcone.exe GenererIcone.cs
GenererIcone.exe fan.ico apercu.png
```

## Fichiers

| Fichier | Rôle |
|---|---|
| `FanControl.cs` | source complet de l'application |
| `ClevoEcInfo.dll` | DLL Clevo (32 bits) d'accès à l'EC : températures, PWM, mode auto |
| `fan.ico` | icône de l'application (16 à 256 px, 4 pales en petite taille) |
| `app.manifest` | manifeste Windows (niveau `asInvoker`, `gdiScaling`) |
| `compiler.bat` | compilation en un double-clic |
| `outils/GenererIcone.cs`, `outils/apercu_icone.png` | générateur d'icône et aperçu |
| `docs/captures/` | captures d'écran du README |

## Données utilisateur (`%AppData%\FanControl\`)

- `presets.txt` — presets de courbes (l'astérisque marque le preset actif) ;
- `erreurs.log` — journal des erreurs (créé seulement en cas de problème) ;
- `turbo-origine.txt` — valeur d'origine du turbo, présent uniquement tant que l'application a modifié le réglage.

Réglages dans le registre : `HKCU\Software\FanControl\VentilosLies` et `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\FanControl`.

## Notes

- `FanControl.exe`, `presets.txt` (à côté de l'exe) et `backup_avant_modifs/` ne sont pas versionnés : sortie de compilation, données locales, sauvegarde de la version précédente.
- L'ancien `presets.txt` placé à côté de l'exe a été recopié dans `%AppData%\FanControl\` au premier lancement ; il peut être supprimé.
