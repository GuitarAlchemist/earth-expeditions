# Earth Expeditions

Une visite de lieux terrestres à partir de relevés ouverts. Premier lieu : le **cirque de Gavarnie**, vu du plateau de Bellevue, dans les Pyrénées.

**État : essai.** Le programme tourne sous Linux avec un rendu logiciel. Il n'a pas encore été essayé sous Windows ni sur une carte graphique, et il n'y a pas de version à télécharger. Les contrôles automatiques, lancés à la main, ne disent rien d'une carte graphique. Les données du lieu ne sont pas dans ce dépôt.

## Ce qui est mesuré, calculé, supposé

| | |
|---|---|
| **Mesuré** | Le relief : LiDAR HD de l'IGN à 1 m sur 91,5 % du carré de 5 km ; le reste, en Espagne, vient de Copernicus à 30 m, et la couture entre les deux n'est pas masquée. La forêt : chaque tache de feuillage est un point laser, à sa place. La place de l'herbe, de l'eau et du sol nu. |
| **Calculé** | Le soleil et la lune pour la date et l'heure, l'ombre des montagnes et des arbres, le ciel et l'air. |
| **Lu sur une photo libre** | L'allure des bancs de calcaire, la teinte de la paroi, le tracé des cinq chutes. L'eau tombe ensuite selon le relief mesuré et le frein de l'air. |
| **Supposé** | La date de la neige, des feuilles et des eaux ; chaque banc fin, chaque pierre, chaque coulure, chaque brin d'herbe ; le débit des chutes et la vitesse de l'eau à la lèvre ; la taille des taches de feuillage. |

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

[tools/qa](tools/qa/README.md) rejoue ces contrôles, et d'autres sur le lieu et les images, sans les paquets BRUTAL ; il laisse un reçu qui dit aussi ce qui n'a pas été joué.

Un lieu se charge par sa liste, `pack.json`. Chaque fichier doit y figurer avec sa taille et son SHA-256, contrôlés avant tout usage. La liste elle-même doit être celle de cette version ; pour un lieu préparé soi-même, ajouter `--unpinned-pack`.

Les vues d'un fichier `--views` portent une heure légale française : `2026-07-05T13:45`. L'heure sautée au printemps est refusée ; l'heure vécue deux fois en automne demande `+02:00` ou `+01:00`. Une image déjà présente n'est jamais remplacée.

| Touches | |
|---|---|
| W A S D Q E, flèches | voler, regarder ; Maj pour aller vite |
| + et - | l'heure ; Page haut et bas : le mois ; N : les quatre moments |
| Tab, B, T, H, R | vue suivante, briques, textes, aide, relire les shaders |
| O ou molette | la lunette : molette pour grossir, bouton droit ou flèches pour viser, Échap pour revenir exactement au point de départ. Le grossissement s'arrête quand l'image ne couvre plus que 100 points mesurés de haut ; L passe outre |
| F1 | crédits |

`tools/gavarnie` contient les programmes qui préparent les cartes du lieu.

## Crédits et licences

Relief, photo aérienne et occupation du sol : IGN, Licence Ouverte 2.0. Relief hors de France : Copernicus DEM. Moteur : BRUTAL, copyright (c) 2024 Ahwoo Limited. Le détail est dans [THIRD_PARTY.md](THIRD_PARTY.md).

Aucune licence n'est encore choisie pour le code propre à ce dépôt : tous droits réservés jusqu'à ce choix, on peut le lire, pas le réutiliser. Les parties reprises gardent la leur.
