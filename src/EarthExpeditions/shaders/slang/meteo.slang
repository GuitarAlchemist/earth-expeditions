// earth-weather@0: illustrative atmosphere, not observed meteorology.
// Pure functions: world metres and the captured View.Temps clock.
// No camera-dependent advection, textures, buffers or simulation state.
import bruit;
static const float2 VENT_AXE = float2(0.80, 0.60);
static const float2 VENT_TRAVERS = float2(-0.60, 0.80);
static const float NUAGE_Z = 3900.0;
float2 ventChamp(float2 p, float t)
{
    float2 q = p - VENT_AXE * (3.0 * t);
    float large = 0.5 + 0.5 * sin(dot(q, VENT_AXE) * 0.047);
    float court = sin(dot(q, VENT_TRAVERS) * 0.11 + dot(q, VENT_AXE) * 0.073);
    return VENT_AXE * (0.25 + 0.55 * large + 0.13 * court) +
        VENT_TRAVERS * (0.12 * sin(dot(q, VENT_TRAVERS) * 0.055));
}
// Same anchored deformation for trunk endpoints, crowns, splats, branches and foliage.
// Bound displacement at tall-tree tips, anchor exactly fixed.
float2 flexion(float2 root, float h, float t)
{
    float a = clamp(h / 16.0, 0.0, 1.0);
    return ventChamp(root, t) * (0.42 * a * a);
}
// One translating, metre-scale cloud layer. Filter the small octave at low
// elevation or coarse pixel footprints; no per-pixel ray march.
float nuageDensite(float2 p, float t, float px)
{
    float2 q = p - VENT_AXE * (6.0 * t);
    float coarse = bruit(float3(q / 660.0, 7.0));
    float fine = bruit(float3(q / 210.0, 29.0)) *
        (1.0 - smoothstep(45.0, 130.0, px));
    return smoothstep(-0.10, 0.40, coarse + 0.32 * fine);
}
float nuageOmbre(float2 p, float z, float3 soleil, float t)
{
    if (soleil.z <= 0.12 || z >= NUAGE_Z) return 1.0;
    float dist = max(NUAGE_Z - z, 0.0) / soleil.z;
    float c = nuageDensite(p + soleil.xy * dist, t, 0.0);
    return 1.0 - 0.52 * c * smoothstep(0.12, 0.28, soleil.z);
}