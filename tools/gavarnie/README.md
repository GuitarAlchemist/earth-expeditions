# Préparer les cartes de Gavarnie

Ces programmes prennent les données ouvertes, les mettent sur une même grille (Lambert-93, altitudes NGF-IGN69) et écrivent les cartes lues par l'application. Ils se lancent depuis un dossier de travail vide, avec Python 3, `numpy`, `Pillow` et un compilateur C++17. Ce sont des outils d'essai, écrits serré.

| Ordre | Programme | Ce qu'il fait |
|---|---|---|
| 1 | `tirer_ign.py`, avec `prendre_ign.py` | Prend le relief LiDAR HD, la hauteur des arbres, la photo aérienne et CoSIA sur le service de l'IGN ; note adresse, date et SHA-256 de chaque prise |
| 2 | `prendre.py`, avec `cog.py` | Prend les fenêtres utiles de Sentinel-2, 24 juin 2023, et de WorldCover. Les deux dalles Copernicus DEM GLO-30, N42 W001 et N42 E000, se prennent à part et se posent en `src/dem/W001.npy` et `src/dem/E000.npy` |
| 3 | `preparer.py`, `preparer_ign.py` | Met tout sur la grille. Les trous du relevé, en Espagne, reçoivent Copernicus tel quel ; un masque le dit. Aucun fondu, aucun décalage |
| 4 | `habiller.cpp`, `dresser.cpp` | Habillage du rendu logiciel de comparaison, dans des fichiers à part |
| 5 | `cuire.cpp`, avec `rendre.cpp` | Écrit les cartes de l'application : relief intact, normales, masques, grain, part de ciel vue |

`python3 prendre_ign.py essai DOSSIER` contrôle l'assemblage hors ligne.

Les deux références d'altitude, NGF-IGN69 et EGM2008, ne sont pas ramenées l'une à l'autre : la couture avec l'Espagne reste visible, 1,8 m en médiane et jusqu'à 40 m sur les parois.
