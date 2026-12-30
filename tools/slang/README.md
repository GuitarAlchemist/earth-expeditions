# Slang — production shader backend for Gavarnie

All 21 stages used by the 11 Vulkan graphics pipelines are already written in Slang. Slang is now the primary backend. GLSL remains only as an explicitly requested development oracle during parity qualification. No runtime compiler or parallel rendering engine is installed; the application loads a complete, precompiled SPIR-V set.

The tested baseline compiler is **Slang 2026.12**. The manual GitHub Actions workflow downloads its official Windows and Linux x86-64 release, checks the pinned archive SHA-256, then builds and checks the app. The native card and picture are separate gates.

## Build and runtime

    dotnet run --project tools/slang -c Release -- --slangc PATH/slangc --shaders src/EarthExpeditions/shaders
    dotnet build src/EarthExpeditions -c Release
    dotnet run --project src/EarthExpeditions -c Release --no-build -- --shader-runtime-check
    dotnet run --project src/EarthExpeditions -c Release --no-build -- --shader-check
    dotnet run --project src/EarthExpeditions -c Release --no-build -- --check
    dotnet run --project src/EarthExpeditions -c Release --no-build -- --pack FOLDER

The stage list is explicit and independent of GLSL files. The runtime verifies compiler options, source/compiled SHA-256, the exact module inventory, entry point and host descriptor/push layout; it snapshots all 21 module byte arrays before opening a window. Missing, stale or damaged modules fail closed. The snapshot is frozen for the full process, including overlay. Restart is required to change shaders; no mixed hot reload. The previous set stays intact if compilation or publication fails; successful replacement retains the old generated set for rollback.

- Default and --shaders slang select Slang.
- --shaders glsl selects the temporary oracle explicitly, only when those files are present. No fallback.
- --shader-runtime-check loads and prints each actual module hash; it needs no card, place or logo.
- --shader-check compares the two stage sets and host ABI; optimized-out GLSL declarations are permitted, additional/incompatible bindings or interfaces are refused. It also checks the two local GLSL mat2 rotations against the Slang scalar algebra using asymmetric vectors. There are no matrices in the scene's host uniform layout; this is a CPU translation oracle, not GPU arithmetic proof.
- --check runs the full developer bench. Normal publish includes Slang sources, receipt and SPIR-V, excluding GLSL; EarthPublishGlslOracle=true is an explicit developer-only publish variant.
- EarthGlslOracleOnly=true allows a diagnostic build without a prior Slang set. To run it, explicitly select --shaders glsl, never assume a fallback.

## Visual parity (same exact place and actual rendering, not inferred from ABI)
Capture the four named seasons using the same 1400×933 view file, pack, samples, language and GPU. The existing capture command writes an independent shader-capture.json containing the actual resolved-view SHA, image SHA, exposure, backend, machine/renderer, app/pack SHA and the loaded module hashes.

    dotnet run --project src/EarthExpeditions -c Release --no-build -- --shaders glsl --pack FOLDER --views SEASONS.json --size 1400 933 --samples 4 --capture GLSL
    dotnet run --project src/EarthExpeditions -c Release --no-build -- --shaders slang --pack FOLDER --views SEASONS.json --size 1400 933 --samples 4 --capture SLANG
    dotnet run --project src/EarthExpeditions -c Release --no-build -- --shaders glsl --shader-module-receipt glsl-modules.json
    dotnet run --project src/EarthExpeditions -c Release --no-build -- --shader-module-receipt slang-modules.json
    dotnet run --project tools/qa -c Release -- --shader-pair --place FOLDER --baseline GLSL --images SLANG --glsl-pins glsl-modules.json --slang-pins slang-modules.json --receipt shader-pair.json

The paired comparator admits only matching actual capture provenance, independently loaded and distinct backend module pins, four exact season names and UTC dates, the full fixed baseline camera/lighting/brick settings, and resolved altitude independently calculated from the verified place pack, and matching image hashes against the capture receipts. Existing SSIM and regional colour thresholds are applied; neither a pass nor software rendering proves RTX performance, temporal stability, or physical accuracy. The receipt records Vulkan vendor/device/driver/API and physical device UUID; an unknown UUID cannot pass paired comparison.

---

# Slang — moteur de rendu de Gavarnie

Les 21 étages utilisés par les onze pipelines Vulkan sont désormais chargés en Slang par défaut. Le GLSL demeure uniquement l'oracle explicite et provisoire de qualification. Compilation anticipée en SPIR-V, aucun compilateur dans l'application, aucun repli silencieux. Les commandes et les contrôles ci-dessus sont identiques sous Windows et Linux.

Le compilateur de référence est Slang 2026.12, épinglé par SHA-256 dans la CI manuelle. Les modules réels, leurs sources, l'entrée, les descripteurs et les constantes push sont vérifiés avant la fenêtre. La publication normale ne contient pas les sources GLSL. La comparaison visuelle des quatre saisons sur une carte réelle reste un contrôle séparé ; un résultat CPU vert ne la remplace pas.
