# Planetary → Earth: an improvement guide and future engine path

**Goal:** make Gavarnie as convincing and explorable as the best Planetary
scenes, then make proven improvements reusable by other worlds and, eventually,
other developers. This is a guide to the next implementation work, not a
post-mortem, a broad rewrite or a claim that every feature is shipped.

## Résumé français

Les deux projets utilisent déjà BRUTAL/Vulkan et .NET 11. Notre stratégie est
de partager les contrats et briques éprouvés, **sans créer un deuxième moteur
dans chaque application**. Chaque monde conserve ses données, son repère, son
atmosphère, sa gravité et son éclairage.

- Réutiliser le téléscope, la boussole 3D, le calcul de rayon sur les vrais
  triangles, les contrats LOD et matériaux Lego. Sur Terre, distinguer le
  relief de référence du relief effectivement dessiné, et respecter les
  repères, les sources de données et les zones inconnues.
- Poursuivre Slang : une liste de shaders réellement utilisés, ABI Vulkan
  vérifiée, profil OFF comparé à la référence et contrôles RTX reproductibles.
  GLSL reste un oracle explicite temporaire, jamais un secours silencieux.
- Améliorer la cascade, les arbres, le vent, la forêt et les nuages avec les
  techniques adaptées à la Terre. Les détails procéduraux restent distincts
  des observations. Tester le Gaussian splatting hybride sur un coupon,
  sans remplacer le relief ou les collisions.
- Reprendre les packs signés, la compression sans perte du relief, les
  caches bornés, le retour arrière et les mesures visuelles/performances.
- Après plusieurs mondes effectivement qualifiés, extraire un petit noyau
  modulaire avec adaptateurs de monde, API/ABI versionnées, tests, SDK et
  un exemple minimal extérieur à Earth et Planetary. Les licences,
  la réutilisation des sources et une éventuelle publication seront
  décidées séparément. Aucun passage open source automatique.

Le premier résultat reste une vraie visite Gavarnie sur RTX, avec le
téléscope, les saisons et la cascade. Chaque étape est désactivable,
mesurable, et réversible. Une preuve de rendu, de simulation et de physique
sont trois preuves distinctes.

## 1. Baseline, ownership, and evidence

Both applications use BRUTAL on .NET 11, with the same pinned Core, GLFW,
Vulkan and Vulkan.Abstractions package versions. Earth has its own renderer,
scene loader, signed place shelf, controls and lighting; these remain the
single authorities. Extract a calculation or resource component **for** those
owners, never a parallel terrain, camera, scene transaction, asset cache or
control system.

| Capability | Present state, scoped to the evidence | Next improvement |
|---|---|---|
| Measured landscape | Earth implements near/far terrain, procedural material layers, LiDAR forest point/splat geometry, waterfall trajectories, seasons, lights and telescope. The [README](../README.en.md) distinguishes measured, computed and assumed inputs. | Preserve actual views and expose an exact coverage and metric contract. |
| Slang primary | Draft [PR #1](https://github.com/spareilleux/earth-expeditions/pull/1), exact source e4b1bcd745282495a8d9a5ce1298589e11b8401a. Windows CPU build, 21/21 actual modules, 30/30 ABI checks, clean packaging and refusal gates passed. Native RTX paired parity and remote Windows/Linux completion remain HOLD. | Qualify on the same real pack/adapter; standardize one shader-build pattern across worlds. |
| Living weather | Stacked [PR #2](https://github.com/spareilleux/earth-expeditions/pull/2), implementation a4dff2fdcaa9d5c2c70720ecc267ce1d1e2423b7. Windows CPU 242 PASS, 0 RED, 5 NOT_RUN; 21/21 modules, 30/30 ABI, 20/20 new weather comparator tests and 13/13 backend pair tests. Weather defaults OFF. Actual RTX proof is HOLD. | Test and refine the existing prototype rather than adding unmeasured layers. |
| Planetary telescope survey | Isolated Jezero R3 Windows candidate: pinned 1023×1023 native atlas, 256 randomized/boundary first-hit comparisons and 144 actual atlas rays; 36 independent exhaustive native-plane comparisons. Compass, slant/horizontal distance, terrain-datum altitude and triangle slope. This is not an all-object raycast or a promoted stable feature. | Transfer the mathematical query contract and independent oracle, with Earth axes, data and LOD adapters. |
| Hybrid rendering | Earth already uses raster terrain, laser-point forest splats and near leaves/branches. A unified Vulkan ray-traced Gaussian renderer is **proposed**, not an integrated cross-world product. | After baseline parity, try one rights-cleared coupon before scaling. |

These are source/binary-specific facts, not claims about a docs-only commit.
CPU checks do not prove GPU appearance, physical measurements, performance
or distributability. Keep exact executable, shader modules, source pack and
profile receipts before a comparison.

## 2. Shared world contracts, distinct adapters

The metric world contract is the first extraction boundary. Start with a
small contract library or language-neutral fixtures, rather than moving both
source trees.

| Proposed reusable seam | Earth-specific adapter | Planetary-specific adapter |
|---|---|---|
| Metric frame, units, orientation, datum and coverage | Local east/north/up is X/Y/Z; Lambert-93 projected grid, true north correction, NGF-IGN69 altitude, documented Copernicus substitution. | Native Jezero X/Y/Z = east/up/south (north = -Z), HiRISE/MOLA product datum, coverage, native vs illustrative characterization. |
| Reference surface and displayed surface | 1 m near storage grid, 15 m far visual surface, source/no-data/substitution mask. Copernicus 30 m fill is not a 1 m survey. Patch LOD, skirts and curvature may alter displayed reference. | Actual admitted native cells, drawn triangles, distant CTX visual context, C04 appearance-only rocks, independent physics/contact. |
| Read-only optical query | Reference hit; separately identify a rendered-surface hit only when proved. Report real source pitch, unknown interval and object visibility support. | Reuse pinned terrain-only triangle hit and explicit UNKNOWN. Virtual object meshes require independent occlusion evidence. |
| Shader and draw owner | Existing Scene/Gpu, immutable module snapshot, lighting, placement, inventory and leaf/water passes. | Existing VulkanRenderer and single live owner; no second world/ground/control authority. |
| Environment | Civil time, sun/sky, Rayleigh/Mie, season, Earth gravity; weather/hydrology modelled unless observations provided. | Martian solar time, thin dusty atmosphere, Mars gravity, NASA/USGS data. No terrestrial plant/water/cloud assumptions. |
| Asset identity and lifecycle | Existing signed packs and shelf transaction. | Adopt compatible content identities, profiles and bounded cache; protect stable/live/robot runtime. |

A proposed typed result: world/asset/frame identity, origin and unit direction
in declared ENU, ray distance, projected horizontal distance, altitude and
datum, slope/ambiguity, support/quality/source pitch, known-through and
unknown reason. Never supply a fabricated temperature or imply a visual
reconstruction is measured. Use explicit adapter transforms, not incidental
sign flips around application code.

## 3. First delivery: telescope and terrain query

Earth [Scope](../src/EarthExpeditions/Scope.cs) already retains pose on close,
uses zoom-dependent pointing sensitivity and limits useful power by sample
spacing. Preserve those controls. Its present Range steps along the ray and
calls Ground.Height, which interpolates bilinearly and clamps edges. That is
an estimate, **not the exact intersection with currently drawn triangles**.
Sees currently treats no ground hit as open. Unknown/missing coverage must
not become positive visibility to a waterfall.

Implement in this order:

1. Add a typed coverage query: measured native, coarser substitution, derived
   visual context, missing and outside. Return native source pitch, not
   resampled storage pitch. Keep the current Ground/Scene owner.
2. Transfer the isolated Planetary grid-cell traversal and independent
   exhaustive plane/triangle oracle. Test axes, cardinal wrap, diagonal
   saddles, exact shared edge, missing corners, first hill hit, sky and
   boundary rays. Never bridge an unknown interval.
3. Give reference and **drawn** surface separate identities. Earth
   [Scene](../src/EarthExpeditions/Scene.cs) selects patch LOD from screen-space
   relief error; a displayed-surface hit must traverse those actual selected
   triangles and boundaries. If not, label the result reference terrain.
   Skirts, visual distant context and trees are not measured contact.
4. Transfer the optical-axis miniature compass and FR/EN aperture telemetry
   using existing Earth Overlay/View/Scope. Differentiate aim from observer
   or actor heading, slant from projected horizontal (not a route), source
   altitude datum and unsigned triangle slope (unknown at ambiguous edge).
   Temperature must be measured/model-labelled or unknown.
5. Test exact opening→zoom→aim→closing return; rapid aim without stale
   readings; unknown sky/outer coverage; north alignment; 800×450, 1080p
   and 4K font/aperture bounds; 19× waterfall, near/far and oblique view.
   Preserve legacy path while qualifying the candidate.

No new terrain authority: a visually accurate waterfall, tree or splat
cannot become positive object visibility or collision evidence merely because
it appears in the image.

## 4. Second delivery: Lego material contracts and Slang ABI

Earth already has a concrete brick vocabulary in
[commun.slang](../src/EarthExpeditions/shaders/slang/commun.slang): rock,
shadow, scree, air, forest, splats, grass, snow, falls, mist, sky and agreement.
Those optional factors affect appearance without modifying the survey.
Compare material concepts from Planetary, not Mars colours or site constants.

- Standardize asset/material identity, shader entry-point manifest, per-brick
  profile, units and provenance in a small cross-world fixture. Each adapter
  retains its renderer/descriptor ownership. The shared contract should
  not allocate a second set of GPU resources.
- Keep required resource bindings, types, offsets/strides, push constants,
  entry point, stage interfaces, built-ins and matrix layout explicit.
  Earth [SlangSet](../src/EarthExpeditions/SlangSet.cs) and
  [ShaderHostContract](../src/EarthExpeditions/ShaderHostContract.cs) already
  admit 21 runtime modules and freeze the exact set until restart.
  Missing/stale modules stop. Explicit GLSL is a development oracle only.
- Use deterministic world-metre noise, frequency filtered by screen
  footprint, continuous material boundaries and geometric LOD. Earth
  chooses limestone, scree, snow, water and vegetation; Mars chooses
  regolith, dust and its real material constraints. Label procedural detail
  separately from survey observations.
- Start with a close soil/rock coupon and distant cliff. Compare seams,
  shadows, grazing light, silhouette, telescope texture stability and cost
  against a matched original. Then increase the number of bricks.

Cross-world reuse acceptance is semantic + visual: coordinate/math/ABI
fixtures agree; **each** world's own pre-change OFF profile preserves its
image and owner behavior. Earth and Mars images need not look identical.

## 5. Third delivery: terrestrial dynamic landscape and selective hybrid

Earth's canopy, wet limestone, relief and variable light are particular to
Gavarnie. Preserve observed tree locations and source coverage.

1. Qualify [weather](../WEATHER-PROTOTYPE.md) in the actual visit. The
   isolated implementation uses one world/time wind field for crowns, trunks,
   branches, splats, leaves, grass and spray. Sky and direct-light variation
   share a translating illustrative cloud layer, not measured meteorology
   or volumetric clouds. Same-clock repeats and fixed-camera time sweeps
   are required. Default OFF until native evidence.
2. Refine the Grande Cascade while retaining the existing
   [Falls](../src/EarthExpeditions/Falls.cs) trajectories and particle budget:
   continuous stream filaments, impact foam, entrained spray and mist,
   opacity/depth and screen footprint. Inspect 19×, near/far/oblique,
   seasonal water/ice and contrasting light. Existing depth test and
   independently selected water/forbidden crop comparisons support visual
   qualification, not physical liquid simulation. Avoid invented flow or
   temperature readings.
3. Explore hybrid Gaussian rendering on one licensed, spatially registered
   forest or cliff coupon. Keep raster measured terrain/mesh authoritative
   for depth/contact; splats for appearance from adequate imagery/LiDAR.
   Existing laser-point spots with invented shape/size are not trained
   photogrammetric Gaussian splats. Compare raster-only, stochastic
   transparency and selective billboard ray tracing on the same camera and
   pack. Require stable temporal coverage, depth ordering, shadow
   interaction, measurable performance and safe rollback. No automatic ray
   tracing over every world or unbounded data ingest.

NVIDIA experiment references, evaluated separately rather than blanket
source dependencies:

- [Hybrid rendering](https://nvpro-samples.github.io/vk_gaussian_splatting/deep-dives/hybrid_rendering_3d_gaussians/)
- [Stochastic transparency](https://nvpro-samples.github.io/vk_gaussian_splatting/deep-dives/stochastic_transparency/)
- [Lighting and shadows](https://nvpro-samples.github.io/vk_gaussian_splatting/deep-dives/lighting_and_shadows/)
- [Billboard ray tracing](https://nvpro-samples.github.io/vk_gaussian_splatting/deep-dives/billboard_ray_tracing/)

## 6. Distribution and procedural/cache contract

Earth has valuable technology to transfer back to Planetary:
[AssetPacks](../src/EarthExpeditions/AssetPacks/) signed manifests, bounded
SHA-verified Zstandard blocks (maximum 16 MiB uncompressed), lossless
numeric byte shuffle, atomic shelf switch and previous-place rollback.
Share the contract without replacing it with a parallel cache system.

- Keep measured elevations, coordinates and source identities lossless.
  Compress replaceable imagery, normals/masks and distant procedural
  detail only after independent precision and image comparisons.
- Content-address caches by source fingerprints, frame, schema, recipe,
  compiler, brick profile and LOD parameters. Admit a minimal starter
  place and add detail/sites separately. The Earth visit is currently
  offline; introducing network distribution requires a distinct decision.
  Measure transfer, decoded size, installation peak, resident GPU/host
  memory and rollback cost.
- Pin shader options/compiler/source. A cache hit is not build proof.
  Precompute expensive terrain/forest indices; generate deterministic
  microdetail under bounded screen-space budgets and test transitions at zoom.
- Retain actual metadata: Earth IGN LiDAR HD, CoSIA, orthophoto,
  Sentinel/Copernicus and visible substitution seams; Mars NASA/JPL/USGS
  HiRISE/CTX/MOLA. Data preparation is documented in
  [tools/gavarnie](../tools/gavarnie/README.md); terms in
  [THIRD_PARTY.md](../THIRD_PARTY.md). No raw asset mirrors in code PRs.

## 7. Trajectory to a small reusable engine / SDK

The eventual product is a **small modular scene engine for developers**,
not two long-lived forks and not an immediate rewrite of BRUTAL. Prove reuse
across multiple distinct worlds before extracting an independently supported
SDK.

| Stage | Concrete deliverable | Exit gate |
|---|---|---|
| S0: application contracts | Independently reviewed identical metric/optical/asset/ABI fixtures in Earth and Planetary, with adapters and exact source receipts. | Both applications remain single-owner; OFF behavior and local native evidence preserved. |
| S1: portable core | A versioned contracts library plus pure metric queries, ray and LOD calculations, deterministic clock/material inputs, asset content/receipt primitives. No scene-specific data or GPU allocation. | Same fixture suite and mutation negatives on Windows/Linux. No duplication of terrain, camera or authority. |
| S2: renderer integration | Optional BRUTAL scene resource interfaces for immutable shader modules, material passes and HUD, with explicit ownership/lifecycle and allocation budgets. The applications provide world adapters and environment policy. | Adapter compiles and native OFF/ON parity across more than one world; failure or cancellation returns the former owner and resources. |
| S3: third-world validation | A tiny independent example outside Earth and Mars: a synthetic hill/valley with deliberately documented ENU coordinates, procedural material, optional trees/water and exact scripted camera. No private photos or geographic data. | Build and run using only documented public-facing APIs and the minimal assets; CPU and native image fixtures, no Earth/Mars constants or hard-coded paths, clear failure and rollback. |
| S4: SDK candidate | Versioned API/ABI compatibility policy, build/pack tooling, docs, example, plugin/resource lifetime tests and distribution matrix. | A developer can build, load a minimal scene, add one material/optics adapter and run QA without modifying core; compatibility and packaging reviewed independently. |

Proposed module boundaries: contracts/geometry (pure), world adapters
(georeference/data/atmosphere), scene/asset lifecycle (single authority),
BRUTAL renderer backend and immutable shader set (GPU owner), optics/HUD
(consumer), procedural material/vegetation/water (optional render components),
and verification/QA (independent receipts). Keep these as interfaces and
tests first. Extract only what is stable enough to reuse across worlds.
Do not promise an API before the adapter and ABI tests exist.

API evolution: explicit units and source identity, versioned schema and
capability negotiation, no implicit ownership transfers, deterministic
fixtures, compatibility tests (including refusal on incompatible version),
small changes behind explicit toggles. Developer sample is the test of
whether SDK boundaries are genuinely useful, not merely renamed directories.

**Publication is separate.** Existing BRUTAL and third-party/data licences,
asset attribution, repository code licences and redistribution rights must
be reconciled before common source extraction or SDK distribution. The
Earth README currently says its own code has no chosen licence: all rights
reserved. A future private or public SDK, source licence, release and
distribution channel require explicit decisions and authorization; neither
an internal guide nor these PRs grants open-source or redistribution rights.

## 8. Next tasks and acceptance

One small change at a time with an independent reviewer. GitHub Actions
Windows/Linux cover CPU/ABI/pack mutations separately; the local RTX slot
covers native quality and performance. Restore previous scene owner and
verify actual presentation after approved temporary GPU use.

| Task | Owner boundary | Acceptance / stop condition |
|---|---|---|
| E1: Slang qualification | Earth shader/runtime owner | 21 actual stages, exact input and build receipts, Windows/Linux CI, matched real-pack RTX GLSL/Slang images, clean Slang publish. HOLD until native. |
| E2: dynamic landscape | Earth environment owner | Fixed same-pack/adapter clock, 4K/4× MSAA; 0,1,4,12,30,0 sweep; same-clock decoded repeat exact; old/new OFF SSIM/region/color + RGB mean ≤1/255; exact OFF return. Native waterfall crop/oblique/19×, cloud and foliage motion; no fake weather. |
| E3: optical contract | Earth optics/terrain owner | Axes/datum/native coverage fixtures, independent exhaustive plane oracle, reference vs displayed identity, edge UNKNOWN, exact camera return, real FR/EN native scope. |
| E4: portable material and cache contracts | Current Earth/Planetary owners | One foreground and distant coupon each; same local OFF profile; no second owner; lossless source and signed pack checks; bad hash, partial install, no-space and rollback mutations. |
| E5: optional hybrid coupon | Earth renderer owner | One registered rights-cleared patch, same RTX/camera, native image and temporal/depth/shadow cost; keep legacy path if red. |
| E6: SDK third-world example | Shared core + independent adapter reviewer | Only after at least two qualified real-world adapters: synthetic independent scene, versioned APIs, no baked Earth/Mars constants; licence and publication review separate. |

Record exact source/executable/module hashes, pack and datum identities,
old/new flags, camera/clock/resolution/MSAA, Vulkan adapter/driver, selected
image regions, before/after pixels, CPU results and unknown limitations.
Measure warmed GPU p50/p95/p99 frame time and peak resident VRAM. Initial
weather proposal: ≤10% p95 GPU-time overhead and ≤32 MiB extra resident VRAM;
tighten only with repeated real evidence. Native screen comparisons and
performance apply to the actual application; CPU, software or fabricated
screenshots never substitute. RED stays RED; NOT_RUN is not green.

Three distinct scopes: rendering proves appearance on a program/hardware;
simulation proves behavior under declared assumptions; physical/geographic
evidence proves only a verified observation or real test with uncertainty.
A rendered tree/rock/water effect does not establish collision, discharge,
real temperature, true environmental wind or safe locomotion.

### Source map

- [Planetary Expeditions](https://github.com/GuitarAlchemist/planetary-expeditions):
  inspect the actual terrain/optics/renderer owners; the newer isolated
  Jezero R3 telescope survey candidate is a separate source delivery.
- Earth [Scene](../src/EarthExpeditions/Scene.cs),
  [Gpu](../src/EarthExpeditions/Gpu.cs),
  [Ground/light](../src/EarthExpeditions/Light.cs),
  [Sky](../src/EarthExpeditions/Sky.cs), [Scope](../src/EarthExpeditions/Scope.cs),
  [Visit](../src/EarthExpeditions/Visit.cs).
- Earth [shader ABI](../src/EarthExpeditions/ShaderHostContract.cs),
  [Slang build](../tools/slang/README.md), [backend pair](../tools/qa/ImageChecks.cs),
  [weather pair](../tools/qa/WeatherChecks.cs), [weather plan](../WEATHER-PROTOTYPE.md),
  [QA](../tools/qa/README.md), [Windows/Linux Actions](../.github/workflows/build.yml).
- Earth [data recipes](../tools/gavarnie/README.md),
  [Pack](../src/EarthExpeditions/Pack.cs), [Shelf](../src/EarthExpeditions/Shelf.cs),
  [lossless blocks](../src/EarthExpeditions/AssetPacks/PackBlock.cs).