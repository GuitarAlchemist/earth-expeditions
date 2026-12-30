# Experimental weather and waterfall motion (Slang)

Status: source prototype only, OFF by default. Built from Slang conversion draft
commit e4b1bcd745282495a8d9a5ce1298589e11b8401a; no code or asset changes to main
or that draft. Do not promote until Windows and Linux shader ABI pass, native
OFF parity and exact RTX measurements pass.

## Running the isolated candidate (after compilation)

Use existing pack and --shaders slang --weather for a live visit. The feature
is the thirteenth (index 12) element of View.Briques, so saved captures pin its
value and existing Temps. Twelve old bricks are unmodified. A view file can
instead supply 13 finite values between 0 and 1, and omit the switch; GLSL
explicitly refuses ON. Existing B key temporarily switches all bricks OFF and
restores the named weather profile. Existing telescope, traversal and seasonal
lighting are unchanged. Use identical pack, resolution, MSAA, camera and season
from the previous capture baseline; choose deterministic Temps values 0, 1,
4, 12 and 30 seconds.

## What changes

* One analytic, continuous, world-metre gust field translates at 3 m/s. Grass
  bends only above its roots; trunk/crown/splat/leaf/branch tips share a quadratic
  deformation centred at the measured trunk (or a documented unattached-point
  fallback). Max displacement <0.40 m, with static LOD/culling selection.
* An illustrative 3900-m cloud plane moves at 6 m/s along the same prevailing
  direction. Sky and terrain direct shadows sample its same deterministic field;
  direct attenuation 48–100%, smoothly faded at low sun and absent at night.
  Small cloud structure is filtered by angular pixel footprint. Air samples the
  cloud shadow once per ray, not per existing air-integration step.
* Existing five waterfall trajectories and buffer layout are untouched. The
  outside veil drifts, the upper/terminal packet alpha fades, free-fall stream
  breakup is continuous within a packet lifetime, and white water broadens at
  contact before the existing spray drifts and dilutes. Extra moving filament
  phase is delivered in an existing interpolant; existing derivative filter
  resolves it only when useful (including telescope). No new particles or draws,
  no new GPU buffers/images/descriptors, no new pack files or atmosphere volume.
* All illustrative; no wind measurements, cloud data, water discharge
  simulations, moving shadow map, cloud occlusion of stars or physical proof.
  Existing water depth, surveyed terrain, collisions and input are untouched.
  A cloud plane is deliberately a cheap approximation, not volumetric weather.

## Qualification (native not executed on this branch)

Run tools/slang/weather-contract.ps1 for the source and numerical mirror
checks without compilation. This verifies only the model invariants, not
executed shader arithmetic.

1. Build and validate all 21 Slang SPIR-V stages and 11 runtime pipelines with
   the existing exact host ABI/entrypoint gates, no GLSL fallback. Run normal
   CPU tests including thirteenth-brick admission/refusal. Native OFF and GLSL
   old oracle must match existing stable images within prior thresholds (same
   settings/time; compare source old/rebuilt OFF directly, not ON).
2. Fixed camera, same astronomical moment: two exact same-clock renders must
   produce identical normalized pixels. Sweep ON t=0,1,4,12,30. Repeat with the
   camera translated 1 m and then returned, and with telescope zoom 1x/19x.
   Shadows must move with visible clouds, not camera; roots and survey landmarks
   remain anchored. Inspect cross-LOD foliage and silhouettes frame-by-frame;
   no detached tips, jumps, cloud horizon seams or sky/ground drift.
3. Grande Cascade near/far, oblique view and zoom: verify attached path, spray
   does not appear below terrain, moving stream visible with no rectangle,
   billboard edge shimmer, flashing or unacceptable alpha sorting. At minimum
   winter, summer, sunrise and daytime; no new glow at night.
4. Measure 60+ s same path with warmed RTX, frame-time p50/p95/p99 and VRAM,
   max projected pixel error for existing relief, compare OFF/ON. No new
   allocation in source, but extra shader arithmetic/terrain reads can cost
   frame time. Initial proposed guard: ≤10% p95 GPU frame-time overhead and
   no increase beyond 32 MiB resident VRAM (verify, not inferred). Record exact
   executable, module-set, pack hashes, driver and resolution.
5. Native proof still HOLD until both visual review and the above measurement.
   User can return to old visuals by restarting without --weather.