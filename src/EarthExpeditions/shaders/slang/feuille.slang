import commun;
import meteo;
import bruit;
import air;
import saison;
import feuillage;
import foret;
struct Lot { int4 c; float4 d; };
[[vk::push_constant]] ConstantBuffer<Lot> P;   // première tache, rameaux par tache ; -, rayon dégagé, rayon des vraies feuilles
struct Passage   // place dans le rameau ; hasard, genre, numéro, part de lumière au travers
{
    [[vk::location(0)]] float3 vL;
    [[vk::location(1)]] float2 vU;
    [[vk::location(2)]] nointerpolation float4 vG;
};
// BRIQUE earth-leaves@2. Près de l'œil, chaque point laser porte des rameaux de feuilles ou d'aiguilles. Mesuré : la place du point. Inventé : chaque rameau, dessiné par feuille.frag.
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, out float4 position : SV_Position)
{
    Passage sortie = {};
    int K = P.c.y, i = P.c.x + sommet / (K * 6), f = (sommet / 6) % K, s = sommet % 6; position = float4(2.0, 2.0, 2.0, 1.0); sortie.vL = float3(0.0); sortie.vU = float2(0.0); sortie.vG = float4(0.0);
    Tache k = tache(i); float d = length(k.p - C.oeil.xyz); if (C.splats < 0.5 || d < P.d.y || !depres(d, k.h, P.d.z) || P.d.x > 0.0 && depres(d, k.h, P.d.x)) return sortie; float gros = P.d.x > 0.0 ? 1.0 + 0.9 * smoothstep(60.0, 110.0, d) : 1.0;   // plus loin, moins de rameaux, plus grands
    int3 g = int3(i, f, 21); float3 u = float3(hasard(g), hasard(g + 101), hasard(g + 211)), b = u * 2.0 - 1.0; b /= max(1.0, length(b)); float w = hasard(g + 307), arbre = 0.5 + 0.5 * bruit(float3(k.p.xy / 9.0, 4.0));
    if (k.genre == 1u && w < nudite(k.genre, arbre)) return sortie;
    float3 dehors = normalize(k.n + float3((k.p.xy - k.tronc) * (k.attache ? 0.25 : 0.0), 0.15)); float3 p, axe, cote; float L, l;
    if (k.genre == 0u)
    {
        // rameau d'aiguilles : couché, un peu tombant, tourné vers le dehors
        p = k.p + float3(b.xy * 0.75, b.z * 0.36); axe = normalize(float3(dehors.xy * 1.1 + 0.8 * b.xy, -0.20 + 0.3 * b.z)); L = 0.34 + 0.20 * w; l = L * 0.62;
    }
    else { float r = k.genre == 2u ? 0.55 : 0.88; p = k.p + b * float3(r, r, r * 0.72); axe = normalize(b * 0.8 + float3(0.0, 0.0, -0.10) + 0.8 * dehors); L = (k.genre == 2u ? 0.16 : 0.25) * (0.75 + 0.5 * w); l = L * 0.62; }
    float3 n = normalize(dehors * 0.5 + float3(0.0, 0.0, k.genre == 0u ? 1.1 : 0.7) + (k.genre == 0u ? 0.9 : 1.5) * (float3(u.y, u.z, u.x) - 0.5)); cote = normalize(cross(axe, n)); n = cross(cote, axe);
    p += 0.018 * sin(C.taille.z * float3(2.1, 1.7, 2.6) + 6.0 * u + p.x);
    if (C.dynamique > 0.0) p.xy += C.dynamique * poussee(k); float px = d * C.oeil.w; L = max(L * gros, 1.2 * px); l = max(l * gros, 0.8 * px);
    sortie.vU = float2(s == 1 || s == 4 || s == 5 ? 1.0 : -1.0, s == 2 || s == 3 || s == 5 ? 1.0 : -1.0); float3 o = axe * L * sortie.vU.x + cote * l * sortie.vU.y - n * L * 0.18 * sortie.vU.x * sortie.vU.x; p += o; sortie.vG = float4(u.x, float(k.genre), float((i * 31 + f) & 2047), 0.0);
    float3 t = k.genre == 0u ? sapin(arbre) * lerp(3.2, 1.7, smoothstep(60.0, 180.0, d)) : k.genre == 1u ? hetreAu(clamp(arbre + 0.5 * (w - 0.5), 0.0, 1.0)) : lerp(sapin(0.8), herbeAu(0.8, k.p, 1.0), 0.35); t *= 0.65 + 0.75 * u.x;
    t = lerp(t, float3(0.82, 0.84, 0.87), poudre(p, k.dessus, k.prof) * step(0.45, w));
    // la face qui regarde le soleil, et la lumière au travers de l'autre
    float3 vers = normalize(C.oeil.xyz - p); if (dot(n, vers) < 0.0) n = -n; float creux = clamp(dot(b, dehors) * 0.5 + 0.5, 0.0, 1.0);
    float3 T, S; air(p - C.oeil.xyz, 0.5, 3, T, S); sortie.vL = (feuillage(p, normalize(lerp(n, dehors, 0.45)), t, k.dessus, k.prof, k.genre == 0u ? 0.15 : 1.0, 1.0) * lerp(0.60, 1.20, creux) * T + S) * C.lumiere.w; position = projette(p - C.oeil.xyz);
    return sortie;
}
float h2(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
// Un rameau dessiné dans son rectangle. Feuillu : des feuilles pointues, une à gauche, une à droite. Conifère : un axe, des rameaux de côté, des aiguilles.
[shader("fragment")] float4 peint(Passage recu, float4 ecran : SV_Position, out uint couvre : SV_Coverage) : SV_Target
{
    float2 u = float2(recu.vU.x, recu.vU.y * 0.62); float2 g = fwidth(u); float px = max(max(g.x, g.y), 1e-4), a = 0.0, ton = 1.0, y = u.y - 0.05 * sin(2.6 * u.x + 6.28 * recu.vG.x);
    if (recu.vG.y > 0.5)
    {
        for (int c = 0; c < 2; c++)
        {
            float cote = c == 0 ? 1.0 : -1.0, pas = 0.36, k0 = floor((u.x + 1.0 - 0.5 * float(c) * pas) / pas);
            for (int j = -1; j <= 0; j++)
            {
                float k = k0 + float(j); if (k < 0.0 || k > 4.0) continue; float r = h2(float2(k * 2.0 + float(c), recu.vG.z)), r2 = h2(float2(k * 2.0 + float(c) + 17.0, recu.vG.z)); if (r < 0.16) continue;
                float an = 0.70 + 0.9 * (r2 - 0.5), le = 0.44 + 0.30 * r; float2 dir = float2(cos(an), sin(an) * cote), q = float2(u.x, y) - float2(-1.0 + (k + 0.5 * float(c)) * pas, 0.0); float t = dot(q, dir) / le, s = (q.x * -dir.y + q.y * dir.x) / le; if (t < 0.0 || t > 1.0) continue;
                float bord = 0.27 * sin(3.1416 * pow(t, 0.78)) * (1.0 - 0.35 * t), e = clamp((bord - abs(s)) * le / px + 0.5, 0.0, 1.0); if (e > a) { a = e; ton = (0.66 + 0.62 * r2) * (s > 0.0 ? 1.10 : 0.90) * (1.0 + 0.25 * smoothstep(0.03, 0.0, abs(s))); }
            }
        }
        float tige = clamp((0.012 - abs(y)) / px + 0.5, 0.0, 1.0) * step(u.x, 0.55); if (tige > a) { a = tige; ton = 0.55; }
        a = lerp(a, 0.52 * smoothstep(1.0, 0.7, length(recu.vU)), smoothstep(0.05, 0.22, px)); ton = lerp(ton, 1.0, smoothstep(0.05, 0.22, px));
    }
    else
    {
        // les rameaux de côté partent en épi ; le brin s'amincit vers le bout
        float v = abs(y), large = 0.60 * (0.35 + 0.65 * smoothstep(1.0, -0.5, u.x)) * smoothstep(-1.02, -0.8, u.x), pas = 0.27, z = u.x - v * 0.85 + (y > 0.0 ? 0.13 : 0.0), k = floor(z / pas), r = h2(float2(k + (y > 0.0 ? 40.0 : 0.0), recu.vG.z));
        float dq = abs(frac(z / pas) - 0.5) * pas * 0.76, brosse = 0.070 * (1.0 - 0.5 * v / max(large, 0.01)); if (v > large * (0.75 + 0.35 * r)) dq = 9.0; float axe = v < 0.075 ? v : 9.0; float dd = min(dq, axe);
        float aig = 0.5 + 0.5 * sin((dq < axe ? z * 0.5 + v * 2.2 : u.x + v * 1.4) * 95.0); float fin = smoothstep(0.012, 0.045, px); float e = clamp((brosse - dd) / px + 0.5, 0.0, 1.0);
        a = e * lerp(smoothstep(0.25, 0.60, aig + smoothstep(0.03, 0.0, dd)), 0.72, fin); ton = lerp(0.70, 1.20, smoothstep(0.0, 0.06, dd)) * (0.75 + 0.5 * r); if (dd < 0.010) ton = 0.55;
        a = lerp(a, 0.42 * smoothstep(1.0, 0.6, length(recu.vU)), smoothstep(0.08, 0.25, px)); ton = lerp(ton, 1.0, smoothstep(0.08, 0.25, px));
    }
    int m = 0; for (int i = 0; i < 8; i++) if (a > (a >= 0.99 ? 0.5 : h2(ecran.xy + float2(recu.vG.z * 7.13 + float(i) * 41.7, recu.vG.x * 911.0 + float(i) * 17.3)))) m |= 1 << i;
    if (m == 0) discard; couvre = uint(m); return float4(recu.vL * ton, 1.0);
}
