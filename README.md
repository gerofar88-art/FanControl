# ClevoVane

> Anciennement *FanControl*, renommé pour ne pas être confondu avec le logiciel du même nom. Au premier lancement, presets, langue et démarrage automatique sont repris. Captures 01, 02, 06 et 07 faites en mode simulation ; 03, 04 et 05 sur l'application réelle.

Contrôle des ventilateurs pour portable **Clevo** — petite application Windows 10/11 en C# (WinForms, .NET Framework 4.x, x86), sans installation, qui vit dans la zone de notification et pilote les ventilateurs directement via l'EC Clevo (`ClevoEcInfo.dll`).

![Fenêtre principale — mode CUSTOM, interface anglaise par défaut](docs/captures/01-principal-perso.png)

## Aperçu

| Mode ÉCO / ECO (ventilos auto + turbo coupé) | Presets de courbe |
|---|---|
| ![Mode ÉCO](docs/captures/02-mode-eco.png) | ![Presets](docs/captures/03-presets.png) |

| Menu de l'icône (zone de notification) | Icône dans le débordement de la zone de notification |
|---|---|
| ![Menu tray](docs/captures/04-menu-tray.png) | ![Icône tray](docs/captures/05-icone-tray.png) |

| Interface en français (bouton FR) |
|---|
| ![Interface française](docs/captures/06-francais.png) |

| Profils automatiques |
|---|
| ![Profils automatiques](docs/captures/07-profils-auto.png) |

![Icône en toutes tailles](outils/apercu_icone.png)

## Fonctionnalités

### Trois modes

- **ÉCO** (EN : `ECO`) — les ventilateurs sont rendus à l'EC (courbe automatique du constructeur) et le turbo est réellement coupé (mode boost de Windows, `PERFBOOSTMODE` = 0). Mesuré sur i5-12450H en charge : **3,46 GHz → 1,88 GHz**. Le badge `TURBO ON/OFF` affiche l'état lu dans Windows.
- **PERSO** (EN : `CUSTOM`) — applique une **courbe personnalisée** à chaque ventilateur selon sa propre température :
  - 8 points réglables : 30, 40, 50, 60, 70, 80, 90, 100 °C (20 % à 100 %, interpolation linéaire) ;
  - les ventilos montent immédiatement mais **redescendent progressivement** (4 %/s max) pour éviter le yo-yo ;
  - marqueurs live sur la courbe (position = température actuelle → vitesse appliquée).
- **MAX** — les deux ventilateurs à 100 %, turbo actif.

Le dernier mode choisi est retrouvé au lancement suivant.

### Tr/min, historique, profils, raccourcis

- **Tr/min réels** de chaque ventilateur, avec alerte si un ventilateur ne tourne plus (0 tr/min pendant 10 s alors qu'on lui demande au moins 30 %).
- **Historique 10 minutes** : températures et ventilateurs ; survoler le graphique pour lire une valeur passée.
- **Profils automatiques** : un mode ou un preset par programme (`cs2.exe` → `Performant`), et mode ÉCO sur batterie. Un programme de la liste passe avant la batterie. Un changement fait à la main reste jusqu'au prochain changement de situation.
- **Raccourcis globaux** (désactivables) : `Ctrl+Alt+F9` ÉCO, `Ctrl+Alt+F10` PERSO, `Ctrl+Alt+F11` MAX.

### Langue de l'interface

- **Français / anglais** — bouton **FR | EN** en haut à droite de la fenêtre ; **l'anglais est activé par défaut**.
- Le choix s'applique immédiatement à toute l'interface (modes, courbe, presets, interrupteurs, menu de l'icône, notifications, dialogues) et est mémorisé dans le registre (`HKCU\Software\ClevoVane\Langue`).
- Les noms des presets par défaut créés au premier lancement suivent la langue active : `Balanced` / `Quiet` / `Performance` en anglais, `Équilibré` / `Silencieux` / `Performant` en français.

### Courbe et presets

- **Éditeur de courbe** : glisser un point à la souris, ou au clavier `←` `→` pour choisir un point et `↑` `↓` pour changer sa valeur (`Maj` = ±5 %).
- **Presets nommés** : créer (« NOUVEAU »), activer (liste déroulante), supprimer (« SUPPR. »). Le preset actif est modifié automatiquement quand on déplace un point et sauvegardé à chaque relâché de souris.
- **VENTILOS LIÉS** : les deux ventilateurs suivent la plus chaude des deux températures.
- Fichier `presets.txt` dans `%AppData%\ClevoVane\` (écriture atomique : fichier temporaire puis remplacement).

Presets fournis par défaut (noms selon la langue au premier lancement — anglais par défaut) :

| Preset (FR / EN) | 30 °C | 40 °C | 50 °C | 60 °C | 70 °C | 80 °C | 90 °C | 100 °C |
|---|---|---|---|---|---|---|---|---|
| **Équilibré / Balanced** | 20 % | 20 % | 30 % | 40 % | 55 % | 80 % | 100 % | 100 % |
| Silencieux / Quiet | 20 % | 20 % | 20 % | 25 % | 35 % | 55 % | 80 % | 100 % |
| Performant / Performance | 30 % | 35 % | 45 % | 60 % | 80 % | 100 % | 100 % | 100 % |

### Sécurité matérielle

- **Sécurité 90 °C** — en mode Perso, les ventilateurs passent à 100 % dès 90 °C et y restent jusqu'à redescendre sous 85 °C (`SÉCURITÉ 90°C · 100 %` dans l'en-tête de la courbe).
- **Capteur illisible** — si les températures sont invalides pendant 3 s, l'EC reprend la main : la carte affiche `--` / `CAPTEUR ?`, une notification prévient, la courbe indique `CAPTEUR KO · AUTO EC`.
- **Veille / réveil** — l'EC garde la main pendant la mise en veille ; au réveil, l'application réécrit tout (avec un filet de sécurité si l'événement de réveil n'arrive pas).
- **Plantage** — les ventilateurs sont rendus à l'EC, le turbo est remis, un message s'affiche et l'erreur est notée dans `%AppData%\ClevoVane\erreurs.log`.
- **Arrêt brutal (« Fin de tâche »)** — un **chien de garde** (second processus `ClevoVane.exe`) rend les ventilateurs à l'EC et remet le turbo. Limite : il ne peut rien faire si les deux processus sont tués ensemble (`taskkill /f /im ClevoVane.exe`).
- **Turbo d'origine** — enregistré sur disque (`turbo-origine.txt`) **avant** toute modification, et rétabli à la sortie ou au lancement suivant si l'application avait planté.

### Zone de notification et démarrage

- La **croix** ne quitte pas : la fenêtre se cache et l'application continue de piloter les ventilateurs. **Double-clic** sur l'icône pour rouvrir.
- **Menu de l'icône** : `OUVRIR CLEVOVANE`, `ÉCO` / `PERSO` / `MAX`, `VENTILOS LIÉS`, `DÉMARRER AVEC WINDOWS`, `QUITTER` (seule vraie sortie : remet ventilos auto + turbo d'origine).
- **Instance unique** : relancer l'exe alors que l'application est cachée ré-affiche simplement la fenêtre existante.
- **Démarrer avec Windows** : interrupteur dans la fenêtre et dans le menu de l'icône → clé `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` = `"…\ClevoVane.exe" --tray` (démarrage discret dans la zone de notification). Si l'exe est déplacé, la clé est mise à jour au lancement suivant.
- Infobulle live : `ClevoVane · Perso · CPU 56°C · GPU 51°C`.

### Divers

- Navigation **clavier** complète : `Tab` pour passer d'un contrôle à l'autre, `Espace` / `Entrée` pour activer ; `F4` ou `Alt+↓` ouvre la liste des presets.
- Affichage net à 125 % / 150 % (`gdiScaling` dans le manifeste).
- Interface sombre noir / violet `#7427D8`, polices Bahnschrift + Consolas, angles chanfreinés.

## PC compatibles

ClevoVane fonctionne sur **tout portable à châssis Clevo** dont le contrôleur embarqué (EC) est exposé par `ClevoEcInfo.dll` (« CLEVO EC FAN LIB ») avec le pilote `zntport` — c'est-à-dire les portables Clevo livrés avec *Clevo Control Center* / *Clevo Fan Control* et équipés de **deux ventilateurs** (1 = CPU, 2 = GPU). La compatibilité dépend du **châssis** (carte mère), pas de la marque.

### Testé

| Modèle | Châssis Clevo (carte mère) | Configuration testée |
|---|---|---|
| **Medion Erazer Deputy P60i** | **NP50RND / NP50RND1** (carte mère `NPxxRNx`) | i5-12450H, RTX 4060, BIOS Insyde 1.07 — 3 modes, courbes, presets, sécurité et tray validés |

### Châssis Clevo compatibles (même EC `ClevoEcInfo.dll`)

| Famille | Exemples de modèles Clevo |
|---|---|
| **NP** — 12e–14e gén. (2023–2025) | NP50RN, NP50RNB-Y, NP50RNC-Y, NP50RND, NP50RND1, NP50RND-Y, NP50RNJT, NP60RN, NP70RN, NP70RNJT, NP50SN, NP50SND, NP70SN, NP70SND, NP70RND, NP70RND1, NP50PNP(-M) |
| **V** — 12e–14e gén. (2023–2025) | V155RNDQ, V255RNN, V360SNNQ, V360SNPQ, V360SNRQ, V560TU |
| **NH** — 10e–13e gén. (2020–2023) | NH50, NH55, NH58, NH70, NH77 |
| **N** — 8e–10e gén. (2018–2020) | N850, N870, N950, N960 |
| **P** — 4e–10e gén. (2013–2020) | P150, P151, P157, P159, P170, P175, P177, P179, P650, P651, P655, P670, P750, P751, P770, P775, P870, P895, P950, P960, P970 |
| **W** — 4e gén. (2013–2015) | W230, W350, W650, W670, W860 |
| **X** — haut de gamme (2019–2023) | X170KM-G (X580 et générations suivantes : nouvelle EC, non testés) |

> Les générations récentes (séries **NP** et **V**) sont celles vérifiées sur cette machine ; les séries plus anciennes (P, W, N, NH, X) utilisent la même bibliothèque Clevo mais n'ont pas été testées ici. Clevo ne publie pas de liste exhaustive : la règle de vérification ci-dessous fait foi.

### Marques revendant des châssis Clevo

Un portable de l'une de ces marques est compatible **si et seulement si** son modèle repose sur un châssis Clevo de la liste ci-dessus (ces marques vendent aussi des châssis d'autres ODM, non compatibles) :

- **Medion Erazer** (Allemagne / France) — modèles Clevo identifiés :
  - Deputy P60i → NP50RND / NP50RND1
  - Deputy P60 → NP50RND1
  - Deputy P50 → NP50SND
  - Deputy P30 → NP50PNP-M
  - Deputy P40 → V155RNDQ
  - Deputy 15 P1 → V255RNN
  - Defender P40 → NP70SND
  - Defender P50 → NP70RND1
  - Defender P50i → NP70RND
- **Clevo** (barebones, dont Clevo Europe / BTO) : NP50RN, NP70RN… ;
- **Sager**, **Eurocom**, **Origin PC**, **Hasee**, **Metabox**, **Dream Machines**, **XMG / Schenker** (XMG Ultra, Focus…), **TUXEDO Computers**, **PC Specialist** : uniquement sur leurs modèles à châssis Clevo.

### Comment vérifier que ton PC est compatible

1. Carte mère de nom Clevo (`NPxx`, `NHxx`, `Nxxx`, `Pxxx`, `Wxxx`, `Xxxx`, `Vxxx`) — en PowerShell :
   ```powershell
   (Get-CimInstance Win32_BaseBoard).Product
   ```
   Exemple sur le Medion Erazer Deputy P60i : `NPxxRNx`.
2. Un fichier `ClevoEcInfo.dll` est présent dans les pilotes/utilitaires du constructeur (*Clevo Control Center*, *Clevo Fan Control*) et le pilote `zntport` est installé (fourni par Clevo / NTPort 2.8).
3. Au lancement, ClevoVane affiche deux températures (CPU + GPU) et deux PWM : c'est compatible.

### Non compatibles

- Portables **non-Clevo** (Tongfang, Uniwill, etc.), même s'ils ressemblent à des Clevo — EC différent, `ClevoEcInfo.dll` ne s'y initialise pas ;
- modèles Clevo **mono-ventilateur** (pas de capteur / ventilo 2) ;
- châssis Clevo trop récents dont l'EC n'expose plus `ClevoEcInfo.dll` (ex. X580, non testé).

## Prérequis

- un portable compatible (voir ci-dessus), pilote `zntport` installé ;
- Windows 10 / 11 x64 — l'exe est compilé en **x86** car la DLL Clevo est 32 bits ;
- .NET Framework 4.x (présent d'origine sur Windows) — aucune installation, pas de droits administrateur nécessaires.

## Compilation

Fermer l'application (icône tray → **QUITTER**), puis **double-cliquer sur `compiler.bat`**. `compiler.bat simu` produit `ClevoVaneSimu.exe` : matériel simulé, pour tester sans toucher aux ventilateurs ni au turbo.

- `csc.exe` **32 bits** (`Framework\v4.0.30319`, pas `Framework64`) + `/platform:x86` ;
- `/codepage:65001` : le source est en UTF-8 sans BOM (accents) ;
- `/win32manifest:app.manifest` : manifeste (échelle 125/150 %) ;
- `/win32icon:fan.ico` + `/resource:fan.ico,ClevoVane.fan.ico` : icône multi-tailles de l'exe et icône embarquée pour la zone de notification.

Régénérer l'icône (générateur fourni dans `outils/`) :

```bat
csc /nologo /r:System.Drawing.dll /out:GenererIcone.exe GenererIcone.cs
GenererIcone.exe fan.ico apercu.png
```

## Fichiers

| Fichier | Rôle |
|---|---|
| `ClevoVane.cs` | fenêtre principale, modes, presets, courbe |
| `Materiel.cs` | accès EC (ventilateurs, températures, tr/min) et turbo |
| `Surveillance.cs` | chien de garde |
| `Profils.cs` | profils automatiques, affichage des raccourcis |
| `Historique.cs` | graphique des 10 dernières minutes |
| `ClevoEcInfo.dll` | DLL Clevo (32 bits) d'accès à l'EC : températures, PWM, mode auto |
| `fan.ico` | icône de l'application (16 à 256 px, 4 pales en petite taille) |
| `app.manifest` | manifeste Windows (niveau `asInvoker`, `gdiScaling`) |
| `compiler.bat` | compilation en un double-clic |
| `outils/GenererIcone.cs`, `outils/apercu_icone.png` | générateur d'icône et aperçu |
| `docs/captures/` | captures d'écran du README |

## Données utilisateur (`%AppData%\ClevoVane\`)

- `presets.txt` — presets de courbes (l'astérisque marque le preset actif) ;
- `profils.txt` — profils automatiques ;
- `erreurs.log` — journal des erreurs (créé seulement en cas de problème) ;
- `turbo-origine.txt` — valeur d'origine du turbo, présent uniquement tant que l'application a modifié le réglage.

Réglages dans le registre : `HKCU\Software\ClevoVane` : `Mode`, `VentilosLies`, `EcoSurBatterie`, `Raccourcis`, `TachymetreOk1/2`, `HKCU\Software\ClevoVane\Langue` (0 = anglais, 1 = français) et `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\ClevoVane`.

## Notes

- `ClevoVane.exe`, `presets.txt` (à côté de l'exe) et `backup_avant_modifs/` ne sont pas versionnés : sortie de compilation, données locales, sauvegarde de la version précédente.
- L'ancien `presets.txt` placé à côté de l'exe a été recopié dans `%AppData%\ClevoVane\` au premier lancement ; il peut être supprimé.
