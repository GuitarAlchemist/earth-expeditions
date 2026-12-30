# Earth Expeditions

Une visite de lieux terrestres à partir de relevés ouverts. Premier lieu : le **cirque de Gavarnie**, vu du plateau de Bellevue, dans les Pyrénées.

**État : essai.** Le programme tourne sous Linux avec un rendu logiciel. Il n'a pas encore été essayé sous Windows ni sur une carte graphique, et il n'y a pas de version à télécharger. Les données du lieu ne sont pas dans ce dépôt.

## Ce qui est mesuré, calculé, supposé

| | |
|---|---|
| **Mesuré** | Le relief : LiDAR HD de l'IGN à 1 m sur 91,5 % du carré de 5 km ; le reste, en Espagne, vient de Copernicus à 30 m, et la couture entre les deux n'est pas masquée. La place des arbres, de l'herbe, de l'eau et du sol nu. |
| **Calculé** | Le soleil et la lune pour la date et l'heure, l'ombre des montagnes et des arbres, le ciel et l'air. |
| **Lu sur une photo libre** | L'allure des bancs de calcaire, la teinte de la paroi. |
| **Supposé** | La date de la neige, des feuilles et des eaux ; chaque banc fin, chaque pierre, chaque coulure. |

Le relief n'est jamais modifié. Les couleurs de la photo aérienne n'entrent pas telles quelles : elles portent la saison, la neige et les ombres d'un seul jour.

## Date et heure

Un seul réglage, la date et l'heure légale française, commande le soleil, les ombres, le ciel, la neige, les feuilles, l'herbe et l'eau. La touche N passe par quatre moments tout prêts : hiver le matin, printemps à l'aube, été à midi, automne en fin de journée.

## Construire

SDK .NET 11 (`global.json`), un pilote Vulkan 1.3.

```
tools/get-logo.sh        # ou tools\get-logo.ps1 sous Windows
dotnet build src/EarthExpeditions -c Release
dotnet run --project src/EarthExpeditions -c Release -- --check     # sans carte graphique ni données
dotnet run --project src/EarthExpeditions -c Release -- --pack DOSSIER
```

| Touches | |
|---|---|
| W A S D Q E, flèches | voler, regarder ; Maj pour aller vite |
| + et - | l'heure ; Page haut et bas : le mois ; N : les quatre moments |
| Tab, B, T, H, R | vue suivante, briques, textes, aide, relire les shaders |
| F1 | crédits |

`tools/gavarnie` contient les programmes qui préparent les cartes du lieu.

## Crédits et licences

Relief, photo aérienne et occupation du sol : IGN, Licence Ouverte 2.0. Relief hors de France : Copernicus DEM. Moteur : BRUTAL, copyright (c) 2024 Ahwoo Limited. Le détail est dans [THIRD_PARTY.md](THIRD_PARTY.md).

Aucune licence n'est encore choisie pour le code propre à ce dépôt : il est lisible, pas encore réutilisable. Les parties reprises gardent la leur.
