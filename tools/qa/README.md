# Banc de contrôle

`earth-qa` contrôle Earth Expeditions sans fenêtre, sans carte graphique, sans réseau et sans les paquets BRUTAL. Il compile les fichiers mêmes de l'application, pas une copie : `--check` et ce banc jouent le même `Checks.cs`.

```
dotnet run --project tools/qa -c Release -- --receipt recu.json
dotnet run --project tools/qa -c Release -- --place DOSSIER --images DOSSIER --baseline DOSSIER --renderer software --commit SHA --receipt recu.json
```

| Option | |
|---|---|
| `--place` | le lieu, avec son `pack.json` ; sans lui, les contrôles sur les vraies données sont NOT_RUN |
| `--images` | quatre captures, `ete.png`, `automne.png`, `hiver.png`, `printemps.png`, prises avec la vue et les heures de `baseline.json` |
| `--baseline` | les images de référence elles-mêmes, qui ne sont pas dans le dépôt ; sans elles, seules les teintes moyennes sont comparées |
| `--renderer` | `software` ou `simulated`, pour le reçu ; aucune carte ne peut y être déclarée |
| `--receipt` | le reçu JSON, obligatoire, jamais remplacé |

Sortie 0 s'il n'y a aucun RED, 1 s'il y en a, 2 si la demande est mal faite ou le reçu impossible à écrire.

## Quatre issues

**PASS** : joué et juste. **RED** : joué et faux. **HOLD** : mesuré ou connu, en attente d'une décision. **NOT_RUN** : pas joué. Une porte porte le mot de son pire contrôle, dans l'ordre RED, NOT_RUN, HOLD, PASS : une porte jouée à moitié n'est jamais PASS.

## Cinq portes

| | | Aujourd'hui |
|---|---|---|
| 1 | Provenance : liste, SHA-256, repère, masque IGN et Copernicus, couture, trous, sommets, fausse végétation | Entière avec `--place` |
| 2 | Visite : caméra, champ, vues, dates, heure légale, saisons, lumière, refus | Entière avec `--place` |
| 3 | Images : quatre saisons contre leur référence, par SSIM sur la clarté et par teinte moyenne, en tout et par région | Avec `--images`, cascade comprise ; scintillement NOT_RUN |
| 4 | Temps, mémoire et carte graphique | Toujours NOT_RUN : ce banc ne voit aucune carte, et un rendu logiciel n'en est pas une |
| 5 | Installation propre | Ce que les sources disent : licences, crédits, aucun type réseau nommé dans le code ni lié à la compilation. L'installation elle-même est NOT_RUN |

Les seuils (3 m pour un sommet, 2400 m pour la forêt, SSIM 0,97 et 0,93, 4 niveaux de teinte) sont **choisis**, pas démontrés ; la raison est écrite à côté de chacun. Les altitudes des sommets viennent de Wikipédia en anglais, qui n'en nomme pas la source.

Pour changer de référence : `earth-qa --describe DOSSIER` écrit la partie `seasons` de `baseline.json`.

## Ce qu'un passage vert ne prouve pas

- Rien d'une carte graphique : ni fluidité, ni mémoire, ni stabilité, ni aspect.
- Rien de la ressemblance avec le vrai lieu. Le SSIM dit qu'une image n'a pas changé, pas qu'elle est juste.
- Que les images ont été prises avec la bonne vue, à la bonne heure et par le bon programme : le banc croit celui qui les donne.
- Que les paquets BRUTAL n'appellent pas le réseau : leur code n'est pas lu.
- Les nuanceurs et le logo officiel : seul le `--check` de l'application les joue.
- Les dates de neige, de feuilles et d'eau : elles sont supposées ; seul leur ordre est contrôlé.
