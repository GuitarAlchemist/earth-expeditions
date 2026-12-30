import commun;
import bruit;
import air;
import saison;
import roche;
import eboulis;
import chutes;
struct Carre { int4 c; float4 d; };
[[vk::push_constant]] ConstantBuffer<Carre> P; // x, y, pas, cases ; jupe, lointain
struct Passage
{
    [[vk::location(0)]] float3 vQ;
};
// Un carré du relief, sans tampon de sommets : les hauteurs sont lues dans la carte de l'IGN. Le bord descend en jupe.
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, out float4 position : SV_Position)
{
    Passage sortie = {};
    int n = P.c.w, l = n + 2, k = sommet / 6, s = sommet % 6;
    int2 g = int2(k % l, k / l) - 1 + int2(s == 1 || s == 4 || s == 5 ? 1 : 0, s == 2 || s == 3 || s == 5 ? 1 : 0);
    bool loin = P.d.y > 0.5; int2 a = clamp(g, 0, n), p = min(a * P.c.z + P.c.xy, int2(loin ? 2000 : 5000));
    float z = loin ? tLoin.Load(int3(p, 0)).r : tHauteur.Load(int3(p, 0)).r;
    if (any(a != g)) z -= P.d.x;
    float3 w = loin ? float3(p.x * 15.0 - 15000.0, 15000.0 - p.y * 15.0, z) : float3(p.x - DEMI, DEMI - p.y, z);
    sortie.vQ = w - C.oeil.xyz; position = projette(sortie.vQ);
    return sortie;
}
[shader("fragment")] float4 peint(Passage recu, float4 ecran : SV_Position) : SV_Target
{
    float3 p = C.oeil.xyz + recu.vQ, n, a, large; float pose = 1.0; float d = length(recu.vQ), px = max(d * C.oeil.w, 0.004), vu = 1.0, tard, foret = 0.0;
    if (P.d.y > 0.5)
    {
        if (max(abs(p.x), abs(p.y)) < DEMI - 14.0) discard;
        float2 u = uvLoin(p.xy), e = float2(1.0 / 2001.0, 0.0);
        n = normalize(float3(tLoin.Sample(u - e).r - tLoin.Sample(u + e).r, tLoin.Sample(u + e.yx).r - tLoin.Sample(u - e.yx).r, 30.0)); large = n;
        n = normalize(n + (1.0 - n.z) * float3(motif(p * float3(1, 1, 2), 90.0, px, 4), motif(p.yxz * float3(1, 1, 2) + 5.0, 90.0, px, 4), 0.4 * motif(p + 3.0, 60.0, px, 3)) * 1.6);
        float4 m = tLoinMasque.Sample(float2(p.x + 15015.0, 15015.0 - p.y) / 30030.0); tard = m.b * 0.7; foret = m.g * (1.0 - smoothstep(2250.0, 2400.0, p.z));
        float3 r = lerp(float3(0.150, 0.146, 0.140), float3(0.245, 0.232, 0.212), smoothstep(-0.4, 0.5, motif(p * float3(1, 1, 3), 210.0, px, 4) + 0.3 * n.z));
        a = lerp(r, herbeAu(1.0, p, px), m.r * smoothstep(0.55, 0.80, n.z)); a = lerp(a, lerp(sapin(0.5), hetreAu(0.5), smoothstep(-0.1, 0.25, motif(p, 700.0, px, 3))), foret);
    }
    else
    {
        float2 u = uvPres(p.xy);
        n.xy = tNormale.Sample(u).rg; n.z = sqrt(max(1.0 - dot(n.xy, n.xy), 1e-4)); n = normalize(n);
        large.xy = tNormale.SampleLevel(u, 4.0).rg; large.z = sqrt(max(1.0 - dot(large.xy, large.xy), 1e-4));
        float4 ma = tMasqueA.Sample(u); float3 nCarte = n; pose = n.z; float raide = 1.0 - smoothstep(0.62, 0.76, n.z);
        // sur une paroi, un mètre au sol couvre plusieurs mètres de roche : la normale et les masques vus d'en haut s'y étirent. La brique roche prend le relais.
        n = normalize(lerp(n, large, 0.6 * raide)); ma.r = max(ma.r, raide * (1.0 - 0.85 * max(ma.g, ma.b))); float4 mb = tMasqueB.Sample(u), t = tDetail.Sample(u); tard = mb.r;
        // la photo ne donne que ses écarts au mètre, atténués : sa saison, sa neige et ses ombres n'entrent pas
        float3 grain = lerp(float3(1.0), clamp(t.rgb / 0.502, 0.45, 1.7), t.a * 0.75);
        float vert = clamp(ma.a + 0.45 * motif(p + 63.0, 14.0, px, 5), 0.0, 1.0) * smoothstep(0.02, 0.12, ma.a) * smoothstep(0.60, 0.78, nCarte.z + 0.08 * motif(p, 5.0, px, 3)); foret = max(ma.g, ma.b);
        a = float3(0.178, 0.166, 0.147); float3 n0 = n;
        briqueEboulis(p, d, (1.0 - ma.r) * (1.0 - smoothstep(0.25, 0.7, vert)), n, a, vu);
        float pre = smoothstep(0.2, 0.65, vert); a = lerp(a, herbeAu(vert, p, px) * lerp(0.55, 0.85, smoothstep(20.0, 160.0, d) + 1.0 - C.herbe), pre); n = normalize(lerp(n, large + float3(0.22 * motif(p + 5.0, 0.6, px, 4), 0.22 * motif(p.yxz + 5.0, 0.6, px, 4), 0.0), 0.6 * pre)); vu *= 1.0 - 0.25 * pre; a = lerp(a, float3(0.055, 0.050, 0.028), mb.a * 0.6);
        a = lerp(a, a * grain, 1.0 - ma.r);
        // sous les arbres : de loin la couleur des houppiers, de près une litière de feuilles et d'aiguilles
        a = lerp(a, lerp(lerp(float3(0.085, 0.062, 0.040), float3(0.120, 0.082, 0.048), ma.b / max(foret, 0.01)), lerp(sapin(0.5), hetreAu(0.5), ma.b / max(foret, 0.01)), smoothstep(260.0, 700.0, d)) * (1.0 + 0.8 * motif(p, d < 90.0 ? 0.9 : 9.0, px, 3)), foret * (1.0 - 0.6 * C.foret));
        briqueRoche(p, d, ma.r, large, n, a, vu);
        float2 eau = mouille(p, px); a *= lerp(1.0, 0.46, eau.x * (1.0 - 0.6 * C.eau.y));
        float glace = eau.y * smoothstep(0.15, 0.75, C.eau.y); if (glace > 0.0) { a = lerp(a, float3(0.50, 0.62, 0.68) * (1.0 + 0.45 * motif(p * float3(1.0, 1.0, 0.12), 5.0, px, 5)), glace); n = normalize(lerp(n, large + 0.35 * float3(motif(p * float3(1.0, 1.0, 0.15), 4.0, px, 3), motif(p.yxz * float3(1.0, 1.0, 0.15) + 9.0, 4.0, px, 3), 0.0), 0.8 * glace)); }
        a *= 1.0 - 0.45 * mb.g * smoothstep(-0.25, 0.25, motif(p + 11.0, 9.0, px, 5)); // lit du gave : graviers mouillés, le filet d'eau vient avec la brique eau
    }
    float2 nv = neigeAu(p, float3(n.xy, min(n.z, pose)), large, tard, px) * C.neige; nv.x *= 1.0 - 0.75 * foret;
    if (nv.x > 0.003)
    {
        float vieux = 1.0 - nv.y; float3 blanc = lerp(float3(0.84, 0.86, 0.88), float3(0.50, 0.49, 0.46), vieux * (0.45 + 0.5 * motif(p, 12.0, px, 4)));
        float3 lisse = normalize(lerp(n, large, 0.65) + 0.10 * float3(motif(p * float3(1, 0.35, 1), 3.2, px, 3), motif(p.yxz + 7.0, 3.2, px, 3), 0.0));
        a = lerp(a, blanc, nv.x); n = normalize(lerp(n, lisse, nv.x)); vu = lerp(vu, 1.0, nv.x);
    }
    float autour = lerp(0.24, 0.62, smoothstep(60.0, 100.0, C.saison.x) * (1.0 - smoothstep(170.0, 250.0, C.saison.x)) * C.neige);
    float3 amb = ambiante(p.xy, n, autour); // une paroi vraie n'est pas lisse : ses ressauts, plus fins que le relevé, déchirent le bord de l'ombre
    float rude = P.d.y > 0.5 ? 0.0 : smoothstep(0.80, 0.45, pose) * C.roche; float dir = max(dot(n, C.lumiere.xyz), 0.0) * jourFlou(p.xy, 0.02 + rude * (6.0 * motif(p * float3(1.0, 1.0, 1.6) + 83.0, 14.0, px, 5) + 0.6), 2.4 * rude);
    float3 L = a / PI * (C.direct.rgb * dir * lerp(1.0, vu, 0.6) + amb * vu * max(0.75 + 0.25 * dot(n, large) + 0.9 * (n.z - large.z), 0.35));
    float3 T, S; air(recu.vQ, frac(52.9829189 * frac(dot(ecran.xy, float2(0.06711056, 0.00583715)))), 10, T, S);
    return float4((L * T + S) * C.lumiere.w, 1.0);
}
