# Earth Expeditions

*[In English](README.en.md)*

Une visite de lieux terrestres à partir de relevés ouverts. Premier lieu : le **cirque de Gavarnie**, vu du plateau de Bellevue, dans les Pyrénées.

**État : essai.** Le programme tourne sous Linux avec un rendu logiciel. Une version plus ancienne a tourné une fois sous Windows, sur une carte graphique ; celle-ci, non, et il n'y a pas de version à télécharger. Les contrôles automatiques, lancés à la main, ne disent rien d'une carte graphique. Les données du lieu ne sont pas dans ce dépôt.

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
dotnet run --project tools/slang -c Release -- --slangc PATH/slangc --shaders src/EarthExpeditions/shaders
dotnet build src/EarthExpeditions -c Release
dotnet run --project src/EarthExpeditions -c Release -- --check     # sans carte graphique ni données
dotnet run --project src/EarthExpeditions -c Release -- --pack DOSSIER
```

[tools/qa](tools/qa/README.md) rejoue ces contrôles, et d'autres sur le lieu et les images, sans les paquets BRUTAL ; il laisse un reçu qui dit aussi ce qui n'a pas été joué.

L'application parle français ou anglais. Elle prend la langue de l'ordinateur ; la touche F2 en change et le choix est gardé ; `--lang fr` ou `--lang en` l'impose.

## Les lieux, sans réseau

L'application n'ouvre aucune connexion. Un lieu arrive en paquets signés, dans un dossier, une clé USB par exemple.

```
EarthExpeditions --import DOSSIER     # contrôle, installe à côté du lieu montré, puis change d'un coup
EarthExpeditions --places             # le lieu montré, le précédent, la place prise
EarthExpeditions --back               # revient au lieu précédent
EarthExpeditions --forget             # rend la place du précédent
```

- **Lieu de départ.** Un essai complet porte dans `packs/start` un lieu léger : même relief, mais un point de feuillage sur quatre au-delà de 900 m de Bellevue, et sans le grain de la photo aérienne. L'écran le dit. Il s'installe au premier lancement.
- **Contrôles.** La signature d'abord (`packs/public-key.txt` ou `--packs-key`), puis la taille et le SHA-256 de chaque fichier, puis la liste du lieu, `pack.json`, qui doit être l'une des deux de cette version.
- **Coupure.** Le nouveau lieu est écrit à part ; un seul petit fichier dit lequel est montré, et il change en dernier. Une installation interrompue laisse le lieu d'avant, et reprend où elle en était. Un arrêt brutal du programme a été essayé ; une coupure de courant, non.
- **Tailles.** L'import annonce ce qu'il faut apporter, la place une fois installé, le plus haut pendant le changement et la place ensuite.

`--pack DOSSIER` ouvre directement un lieu non empaqueté ; pour un lieu préparé soi-même, ajouter `--unpinned-pack`.

Les vues d'un fichier `--views` portent une heure légale française : `2026-07-05T13:45`. L'heure sautée au printemps est refusée ; l'heure vécue deux fois en automne demande `+02:00` ou `+01:00`. Une image déjà présente n'est jamais remplacée.

| Touches | |
|---|---|
| W A S D Q E, flèches | voler, regarder ; Maj pour aller vite |
| + et - | l'heure ; Page haut et bas : le mois ; N : les quatre moments |
| Tab, B, T, H, R | vue suivante, briques, textes, aide, redémarrer pour recharger les shaders |
| O ou molette | la lunette |
| G | viser la Grande Cascade, ou dire qu'elle est cachée |
| F1, F2 | crédits ; français ou anglais |

**La lunette.** Molette, ou + et -, pour grossir ; bouton droit ou flèches pour viser. Un cran de plus en arrière au grossissement le plus faible, O ou Échap rendent exactement la caméra d'avant. L'azimut, depuis le nord vrai, la hauteur et la distance viennent d'un seul et même rayon : grossir ne les change pas. Quand le rayon ne touche que le ciel, aucune distance n'est donnée. Le grossissement s'arrête quand l'image ne couvre plus que 100 points mesurés de haut ; L passe outre. L'ouest s'écrit O en français et W en anglais ; la touche O reste la même.

[tools/slang](tools/slang/README.md) compile les 21 étages effectivement utilisés en Slang avant le lancement. Slang est le choix par défaut ; un jeu absent ou périmé arrête avant Vulkan. `--shaders glsl` reste uniquement l’oracle explicite de développement ; la publication normale contient seulement Slang.

`tools/gavarnie` contient les programmes qui préparent les cartes du lieu.

## Crédits et licences

Relief, photo aérienne et occupation du sol : IGN, Licence Ouverte 2.0. Relief hors de France : Copernicus DEM. Moteur : BRUTAL, copyright (c) 2024 Ahwoo Limited. Le détail est dans [THIRD_PARTY.md](THIRD_PARTY.md).

Aucune licence n'est encore choisie pour le code propre à ce dépôt : tous droits réservés jusqu'à ce choix, on peut le lire, pas le réutiliser. Les parties reprises gardent la leur.

[Guide d'amélioration Planetary → Earth](docs/PLANETARY-EARTH-TRANSFER.md) : transfert progressif du terrain, du télescope, des briques, de Slang et d'un futur SDK.
