<h1 align="center">🌙 Mode nuit 🌙</h1>

<p align="center"><b>Un écran de nuit pour Windows</b> : une mascotte se couche, les écrans deviennent noirs, puis le soleil se lève le matin.<br>
Ton PC travaille toute la nuit, sans bruit et sans lumière dans ta chambre.</p>

<p align="center"><img src="docs/ecrans.png" alt="Le mode nuit sur un portable et un moniteur" width="100%"></p>

<table align="center">
<tr>
<td align="center" width="25%"><h1>🖤</h1><b>Noir total</b><br>portable et moniteur</td>
<td align="center" width="25%"><h1>🔕</h1><b>Silence</b><br>sauf les appels</td>
<td align="center" width="25%"><h1>🌅</h1><b>Lever de soleil</b><br>à sa vraie heure</td>
<td align="center" width="25%"><h1>❄️</h1><b>Vraie météo</b><br>et saisons</td>
</tr>
</table>

## 😴 Le soir

La mascotte marche jusqu'à sa cabane, se brosse les dents, met sa tuque et s'endort. Après 2 minutes, noir complet.

<p align="center"><img src="docs/coucher.gif" alt="La mascotte se prépare à dormir" width="500"></p>

## ☕ Le matin

À partir de 6 h, la lumière revient doucement, le ciel se réchauffe et la mascotte prend son café.

<p align="center"><img src="docs/cafe.gif" alt="La mascotte boit son café" width="500"></p>

## 🍁 Les saisons

| ❄️ Hiver | 🌧️ Printemps |
|:---:|:---:|
| ![Hiver](docs/hiver.png) | ![Printemps](docs/printemps.png) |
| 🦉 **Été** | 🍂 **Automne** |
| ![Été](docs/ete.png) | ![Automne](docs/automne.png) |

## 🎉 Les fêtes

| 🎄 Noël | 🎃 Halloween |
|:---:|:---:|
| ![Noël](docs/noel.png) | ![Halloween](docs/halloween.png) |
| 🐰 **Pâques** | ⚜️ **Saint-Jean** |
| ![Pâques](docs/paques.png) | ![Saint-Jean](docs/saint-jean.png) |
| 🏈 **Super Bowl** | 🎆 **Jour de l'An** |
| ![Super Bowl](docs/superbowl.png) | ![Jour de l'An](docs/nouvel-an.png) |

## 💻 Sur quels ordinateurs ?

| | |
|---|---|
| ✅ Système | Windows 10 ou 11 |
| ✅ À installer | rien (le compilateur est déjà dans Windows) |
| ✅ Écrans | un ou plusieurs, de 1366×768 à 4K, même à la verticale |
| 💡 Luminosité du portable | si Windows peut la régler |
| 💡 Luminosité d'un moniteur | s'il accepte le DDC/CI (à activer dans son menu) |
| ❌ Mac et Linux | non |

Sans réglage de luminosité, l'écran devient noir quand même.

**Honnêtement :** tout a été essayé sur un seul ordinateur, un Lenovo ThinkPad E16 Gen 1 avec un moniteur ASUS VA24E. Pour les autres formats d'écran, seul le dessin a été vérifié. Si quelque chose cloche chez toi, ouvre une *issue*.

## 🚀 Installation

1. Bouton vert **Code** → **Download ZIP**, puis décompresse le dossier où tu veux le garder.
2. Ouvre PowerShell dans ce dossier et construis le programme :

```powershell
powershell -ExecutionPolicy Bypass -File .\fabriquer.ps1
```

3. Ajoute « Mode nuit » au menu Démarrer :

```powershell
powershell -ExecutionPolicy Bypass -File .\raccourci.ps1
```

4. ⭐ Si ton clavier a une touche personnalisable (★ / F12 sur ThinkPad, via Lenovo Vantage), associe-la à « Mode nuit ».

## 🎮 Utilisation

| Action | Comment |
|---|---|
| ▶️ Démarrer | lancer « Mode nuit » |
| ⏹️ **Fermer** | **le lancer une deuxième fois** |
| 🙈 Sans voir l'écran | touche Windows, taper `Mode nuit`, Entrée |
| 🛟 Remettre la luminosité et le son après un pépin | `.\ModeNuit.exe --restaurer` |

> [!IMPORTANT]
> La touche **Échap ne ferme pas** le mode nuit. Vérifie que la deuxième ouverture le ferme bien chez toi avant de t'y fier.

> [!NOTE]
> Pendant le mode nuit, le volume général est remis à au moins 80 % pour que les appels sonnent (Teams, Zoom, Skype, Mobile connecté, Meet dans Chrome), et Teams est ouvert s'il est installé. Tout est remis comme avant à la fermeture. Garde le capot ouvert.

## 📍 Ta ville

Québec par défaut. Pour une autre ville, crée un fichier `ville.txt` à côté du programme avec la latitude et la longitude :

```text
45.50, -73.57
```

## 🧪 Essayer sans attendre la nuit

```powershell
.\ModeNuit.exe --test 60 --scene "noel neige"
```

```powershell
.\ModeNuit.exe --test 90 --scene hiver --heure 6:00 --vitesse 120
```

- `--scene` : `hiver printemps ete automne noel nouvel-an superbowl paques saint-jean halloween`
- Météo : `clair nuageux couvert neige neige-forte enneige pluie pluie-forte brouillard vent fonte sans-neige`

## ⚙️ Réglages

| Quoi | Où |
|---|---|
| Dates des fêtes | `Meteo.cs` |
| Heure du réveil, durée du soir, luminosité | `ModeNuit.cs`, section `Reglages` |
| Applications qui gardent leur son | `Son.cs` |

## 🔒 Vie privée

Aucun compte, aucune clé. La seule demande sur Internet va à [Open-Meteo](https://open-meteo.com/) et contient les coordonnées de la ville.

## 🙏 Merci

- Météo : [Open-Meteo](https://open-meteo.com/) (données sous licence CC BY 4.0).
- Projet de fan fait avec Claude Code. La mascotte appartient à Anthropic ; ce projet n'est ni affilié à Anthropic ni approuvé par Anthropic.

## 🇬🇧 English

A night screen for Windows 10/11: a dim dot-matrix world where a mascot gets ready for bed, then pure black, then a slow sunrise at 6 a.m. It follows the real weather and season, lowers brightness on the laptop and DDC/CI monitors, mutes everything except calls, and keeps the PC awake. Build it with `fabriquer.ps1` (no dependencies). Launch it a second time to close it (Esc does nothing). Put your coordinates in `ville.txt`. Code comments are in French. Tested on a single ThinkPad. Unofficial fan project, not affiliated with Anthropic.
