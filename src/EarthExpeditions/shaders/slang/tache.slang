import commun;
import meteo;
import bruit;
import air;
import saison;
import feuillage;
import foret;
struct Lot { int4 c; float4 d; };
[[vk::push_constant]] ConstantBuffer<Lot> P;   // première tache ; grossissement, rayon dégagé autour de l'œil, rayon des vraies feuilles
struct Passage
{
    [[vk::location(0)]] float2 vU;
    [[vk::location(1)]] float3 vL;
    [[vk::location(2)]] nointerpolation float4 vG;
};
// BRIQUE earth-forest-splat@1. Une tache gaussienne par point laser. Mesuré : sa place. Déduit : sa normale, son espèce. Inventé : sa taille.
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, out float4 position : SV_Position)
{
    Passage sortie = {};
    int i = P.c.x + sommet / 6, s = sommet % 6; Tache k = tache(i); float3 p = k.p, n = k.n; uint genre = k.genre; float h = k.h, prof = k.prof, dessus = k.dessus;
    n = normalize(n + 0.55 * (float3(frac(h * 71.3), frac(h * 193.7), frac(h * 377.1)) - 0.5));
    float arbre = 0.5 + 0.5 * bruit(float3(p.xy / 9.0, 4.0)), nu = nudite(genre, arbre);
    float3 q = p - C.oeil.xyz; float d = length(q), r = (genre == 2u ? 0.42 : genre == 1u ? 0.80 : 0.66) * (0.75 + 0.5 * h) * P.d.x * lerp(1.0, 0.62, nu); r = max(r, 0.55 * d * C.oeil.w);
    if (C.dynamique > 0.0) { p.xy += C.dynamique * poussee(k); q = p - C.oeil.xyz; }
    float2 e = float2(s == 1 || s == 4 || s == 5 ? 1.0 : -1.0, s == 2 || s == 3 || s == 5 ? 1.0 : -1.0);
    // aiguilles : tache couchée ; feuilles : tache ronde
    float3 x = C.droite.xyz, y = C.haut.xyz; float2 f = genre == 0u ? float2(1.15, 0.72) : float2(1.0, 0.92); float3 o = q + (x * e.x * f.x + y * e.y * f.y) * r * 1.6;
    if (d < P.d.y || C.splats < 0.5 || depres(d, h, P.d.z)) { position = float4(2.0, 2.0, 2.0, 1.0); return sortie; }
    float3 t = genre == 0u ? sapin(arbre) * 0.75 : genre == 1u ? hetreAu(arbre) : lerp(sapin(0.8), herbeAu(0.8, p, 1.0), 0.35); t *= 0.70 + 0.65 * h;
    t = lerp(t, float3(0.82, 0.84, 0.87), poudre(p, dessus, prof) * (1.0 - 0.6 * nu) * step(0.35, h + 0.3));
    float3 T, S; air(q, 0.5, 5, T, S); sortie.vL = (feuillage(p, n, t, dessus, prof, genre == 1u ? 0.55 : 0.15, 0.0) * T + S) * C.lumiere.w;
    sortie.vU = e * 1.6; sortie.vG = float4(h, lerp(0.95, d < 110.0 ? 0.16 : 0.42, nu), float(i & 1023), (genre == 0u ? -1.0 : 1.0) * r / (d * C.oeil.w)); position = projette(o);
    return sortie;
}
float h2(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
// Transparence sans tri : chaque échantillon du pixel tire au sort s'il garde la tache, différemment pour chaque tache. La profondeur du moteur suffit.
[shader("fragment")] float4 peint(Passage recu, float4 ecran : SV_Position, out uint couvre : SV_Coverage) : SV_Target
{
    float a = recu.vG.y * exp(-1.25 * dot(recu.vU, recu.vU)) * 1.5, ton = 1.0, gros = smoothstep(2.2, 7.0, abs(recu.vG.w)); int m = 0;
    if (gros > 0.0)
    {
        // assez près pour voir des feuilles : la tache devient un bouquet, de même densité
        float n = 5.5 + 3.0 * recu.vG.x, an = recu.vG.x * 6.28; float2 u = tourne(float2(cos(an), sin(an)), recu.vU) * n, k = floor(u); float f = 0.0;
        for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
        {
            float2 c = k + float2(i, j), g = float2(h2(c + recu.vG.z), h2(c + recu.vG.z + 91.0)); if (h2(c + recu.vG.z + 37.0) > a * 1.25) continue; float t = 6.28 * h2(c + recu.vG.z + 53.0); float2 o = tourne(float2(cos(t), sin(t)), u - c - g); o *= recu.vG.w < 0.0 ? float2(0.75, 4.5) : float2(1.15, 2.1);
            float e = 1.0 - smoothstep(0.62, 0.78, length(o)); if (e > f) { f = e; ton = 0.62 + 0.76 * g.x; }
        }
        a = lerp(a, f, gros); ton = lerp(1.0, ton, gros);
    }
    for (int i = 0; i < 8; i++) if (a > h2(ecran.xy + float2(recu.vG.z * 7.13 + float(i) * 41.7, recu.vG.x * 911.0 + float(i) * 17.3))) m |= 1 << i;
    if (m == 0) discard; couvre = uint(m); return float4(recu.vL * ton, 1.0);
}
