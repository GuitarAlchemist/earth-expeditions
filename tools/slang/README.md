# Shaders en Slang

Les mêmes shaders existent en deux langages : GLSL (`shaders/*.vert`, `*.frag`, `*.glsl`), la **référence** et le choix par défaut, et Slang (`shaders/slang/*.slang`), la cible commune avec Planetary. `slang-build` compile les fichiers Slang en SPIR-V, avant le lancement. L'application lit ces fichiers et ne charge aucune bibliothèque Slang.

```
dotnet run --project tools/slang -c Release -- --slangc CHEMIN/slangc --shaders src/EarthExpeditions/shaders
dotnet build src/EarthExpeditions -c Release
dotnet run --project src/EarthExpeditions -c Release --no-build -- --shaders slang --pack DOSSIER
```

- `--shaders slang` prend tout le jeu Slang, ou s'arrête avant d'ouvrir une fenêtre. Fichier absent, abîmé, ou compilé depuis d'autres sources : refus. **Jamais de retour muet au GLSL.**
- `built.json`, à côté des fichiers SPIR-V, garde la version de `slangc`, ses options, et le SHA-256 de chaque source et de chaque résultat.
- `--check` compare les deux jeux, étage par étage : ressources, place de chaque nombre, constantes, valeurs passées d'un étage à l'autre, capacités demandées. Sans jeu compilé, ce contrôle est NOT_RUN.
- Pour les images : quatre captures dans chaque langage, puis `tools/qa --images SLANG --baseline GLSL`.
- Qui change un shader GLSL change aussi son jumeau Slang. Les images disent un oubli ; `--check` ne le voit pas.

Essayé avec Slang 2026.12, sous Linux, en rendu logiciel. Pas essayé : Slang 2026.24.2, Windows, une vraie carte.

---

# Shaders in Slang

The same shaders exist in two languages: GLSL, the **reference** and the default, and Slang (`shaders/slang/*.slang`), the common target shared with Planetary. `slang-build` compiles the Slang files to SPIR-V before the app runs. The app reads those files and loads no Slang library. The commands are above.

- `--shaders slang` takes the whole Slang set, or stops before a window opens. A file that is missing, damaged, or built from other sources is refused. **It never falls back to GLSL silently.**
- `built.json` keeps the version of `slangc`, its options, and the SHA-256 of every source and every result.
- `--check` compares both sets stage by stage: resources, the place of every number, constants, what passes between stages, capabilities. With no set built, it says NOT_RUN.
- For pictures: four captures in each language, then `tools/qa --images SLANG --baseline GLSL`.
- Whoever changes a GLSL shader changes its Slang twin too. Pictures tell when that was forgotten; `--check` does not.

Tried with Slang 2026.12, on Linux, with a software renderer. Not tried: Slang 2026.24.2, Windows, a real card.
