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
## Native same-backend evidence (separate from GLSL migration QA)

Prepare a reviewed plain JSON views file with six uniquely named views in this
exact order, Temps 0, 1, 4, 12, 30, 0. All other values (camera including
requested eye height, astronomical UTC, telescope, old brick flags, haze,
exposure, and so forth) must be the same, weather absent, Mots/Aide false.
Capture 3840x2160, MSAA 4, same explicit language, same verified pack and adapter.
The final t=0 capture is an actual return after other times, not a copied file.
Use old Slang baseline executable e4b1bcd7 and the exact reviewed candidate
executable; independently emit their module receipts before rendering.

A region JSON is an object with 2-32 named [left, top, right, bottom] boxes in
4K pixel coordinates, minimum 32x32, chosen independently before comparisons.
Use meaningful sky, vegetation, terrain and waterfall regions where visible.
The tool checks all receipt settings and actual PNG hashes; no weakening of the
GLSL versus Slang checker. On Windows run from repository root (example):

    dotnet run --project tools/qa -c Release -- --weather-pair --place PACK --views VIEWS.json --regions REGIONS.json --lang fr --old-off OLD --new-off OFF --on ON --return-off RETURN --old-pins OLD-PINS.json --new-pins NEW-PINS.json --receipt WEATHER.json

Capture OLD and OFF with identical VIEWS.json (no switch), ON with the same
views plus --weather, RETURN after the ON run with the same candidate and
weather OFF. The actual exact same-clock return must have pixel-identical RGBA
to its own first clock-zero frame. OFF/RETURN exact across all six frames.
Old/new OFF must meet prior SSIM/region/mean-colour thresholds plus full image
mean absolute RGB <=1/255. ON is deliberately not required to equal OFF:
signed RGB difference measured for each time, with visible effect and temporal
variation required. Inspect both images and full motion; no still comparison
proves GPU performance or excludes temporal shimmer.

### Water depth/crop oracle

The existing water pipeline uses Vulkan depth test GreaterOrEqual and depth
writes OFF; the underlying surveyed terrain is drawn first. The depth attachment
is not stored for readback. The particle centre remains clamped to terrain, but
a billboard quad can cross a surface and its proxy texture is not physical
liquid. Do not distort vertices just to hide this. The actual visibility gate
uses the native terrain raster depth plus independently specified crop boxes.

For each near, far, oblique and 19x impact view, produce (on the same exact
candidate) matching weather ON and weather ON/no waterfall captures across the
same six clock values. For the no-water views copy the same original plan and
set only Briques[8]=0; retain --weather. The comparator references the original
plan and accepts exactly this change. Mark water-* regions on visible water;
mark forbidden-* boxes on independently verified terrain behind/below the
waterfall/spray and outside the existing wet-rock shading footprint. Mark at
least one of each. Avoid ambiguous pixels rather than changing boxes after
review. No-water also disables the existing wet-rock shading, so it is not a
pure particle isolation outside those restricted forbidden boxes. Native
occlusion proof is limited to those areas; the whole image and the original
crop frames must be visually inspected for halos, seams and terrain clipping.

    dotnet run --project tools/qa -c Release -- --weather-water-crop --place PACK --views VIEWS.json --regions WATER-REGIONS.json --lang fr --on ON --no-water DRY --new-pins NEW-PINS.json --receipt WATER.json

The forbidden crop must have maximum channel gap <=1/255 and the visible
water crop a mean gap >=0.1/255 per frame. Failing a crop is RED; no depth or
physical certification is inferred from passing. Existing GPU/pilot scene
and all terrain data are untouched.