# Préparer les cartes de Gavarnie

Ces programmes prennent les données ouvertes, les mettent sur une même grille (Lambert-93, altitudes NGF-IGN69) et écrivent les cartes lues par l'application. Ils se lancent depuis un dossier de travail vide, avec Python 3, `numpy`, `Pillow` et un compilateur C++17. Ce sont des outils d'essai, écrits serré.

| Ordre | Programme | Ce qu'il fait |
|---|---|---|
| 1 | `tirer_ign.py`, avec `prendre_ign.py` | Prend le relief LiDAR HD, la hauteur des arbres, la photo aérienne et CoSIA sur le service de l'IGN ; note adresse, date et SHA-256 de chaque prise |
| 2 | `prendre.py`, avec `cog.py` | Prend les fenêtres utiles de Sentinel-2, 24 juin 2023. Les deux dalles Copernicus DEM GLO-30, N42 W001 et N42 E000, se prennent à part et se posent en `src/dem/W001.npy` et `src/dem/E000.npy` |
| 3 | `preparer.py`, `preparer_ign.py` | Met tout sur la grille. Les trous du relevé, en Espagne, reçoivent Copernicus tel quel ; un masque le dit. Aucun fondu, aucun décalage. Le relief lointain, à 15 m, est abaissé de la courbure de la Terre (15 m à 15 km) : il est donc listé comme calculé |
| 4 | `cuire.cpp`, avec `relief.h` et `bruit.h` | Écrit les cartes de l'application : relief recopié sans modification, masques, grain, part de ciel vue |
| 5 | `prendre_nuage.py`, `foret.py` | Prend les points de végétation du LiDAR HD à la maille de 0,8 m, avec `laspy` ; écrit la forêt en taches, une par point gardé |
| 6 | `eaux.py` | Calcule la chute de paquets d'eau sur le relief mesuré, le long des tracés lus sur une photo libre ; écrit les chutes |
| 7 | `manifeste.py` | Écrit `pack.json` : taille, SHA-256, relevé ou carte tirée d'un relevé, sources |
| 8 | `depart.py` | Fait le lieu de départ à partir du lieu entier : même relief, sans le grain de la photo, un point de feuillage sur quatre au-delà de 900 m de Bellevue |

`python3 prendre_ign.py essai DOSSIER` contrôle l'assemblage hors ligne.

Les deux références d'altitude, NGF-IGN69 et EGM2008, ne sont pas ramenées l'une à l'autre : la couture avec l'Espagne reste visible, 1,8 m en médiane et jusqu'à 40 m sur les parois.
