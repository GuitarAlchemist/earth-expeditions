import commun;
import bruit;
// BRIQUE earth-water@1. Liste des chutes : E[0] nombres ; [1] emprise ; puis deux float4 par chute ; les passages ; les embruns ; les trajectoires.
[[vk::binding(15, 0)]] StructuredBuffer<float4> E;
// Part de l'eau de juin : la chute reste blanche avec peu d'eau, elle s'amincit surtout.
float debit() { return C.eau.x; }
// Roche mouillée autour des chutes (x), et place où la glace tient l'hiver (y).
float2 mouille(float3 p, float px)
{
    if (C.chutes <= 0.0 || p.x < E[1].x || p.y < E[1].y || p.x > E[1].z || p.y > E[1].w) return float2(0.0);
    float2 r = float2(0.0); float b = motif(float3(p.xy, p.z * 0.25), 16.0, px, 5);
    for (int f = 0; f < int(E[0].x); f++)
    {
        float4 g = E[3 + 2 * f]; float part = sqrt(E[2 + 2 * f].w); float3 haut = E[int(g.x)].xyz;
        for (int i = int(g.x); i + 1 < int(g.x + g.y); i++)
        {
            float3 a = E[i].xyz, s = E[i + 1].xyz - a, q = p - a; float t = clamp(dot(q, s) / dot(s, s), 0.0, 1.0), d = length(q - s * t), chute = haut.z - (a.z + s.z * t), l = (4.0 + 0.055 * chute) * (0.35 + 0.65 * part) + 3.0;
            r = max(r, float2(1.0 - smoothstep(0.35, 1.6, d / l - 0.8 * b), (1.0 - smoothstep(0.5, 1.15, d / (l * 0.62) - 0.7 * b)) * lerp(0.55, 1.0, part)));
        }
    }
    return r * C.chutes;
}
