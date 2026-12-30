import commun;
import meteo;
import bruit;
import air;
import saison;
import feuillage;
struct Lot { int4 c; float4 d; };
[[vk::push_constant]] ConstantBuffer<Lot> P;   // anneaux, côtés ; -, rayon dégagé
struct Passage
{
    [[vk::location(0)]] float3 vP;
    [[vk::location(1)]] float3 vL;
    [[vk::location(2)]] float vA;
};
// BRIQUE earth-forest-mesh@1. Un houppier en anneaux par arbre. Mesuré : place et hauteur. Inventé : la forme.
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, int copie : SV_VulkanInstanceID, out float4 position : SV_Position)
{
    Passage sortie = {};
    float4 a = A[copie]; float h = a.z, z0 = solA(a.xy), al = hasard(int3(int2(a.xy * 10.0), 3)); float3 pied = float3(a.xy, z0), q0 = pied - C.oeil.xyz;
    if (length(q0) < P.d.y || length(q0) > 9000.0 || C.splats > 0.5) { position = float4(2.0, 2.0, 2.0, 1.0); return sortie; }
    int R = P.c.x, N = P.c.y, k = sommet / 6, s = sommet % 6, i = k % N + (s == 1 || s == 4 || s == 5 ? 1 : 0), j = k / N + (s == 2 || s == 3 || s == 5 ? 1 : 0); i %= N;
    bool feu = a.w > 3.5 && (a.w < 4.5 || al > 0.5); float t = float(j) / float(R), an = 6.2832 * (float(i) + 0.5 * float(j & 1)) / float(N) + al * 6.0;
    float etage = frac(t * 6.0), r = feu ? h * 0.30 * sqrt(max(1.0 - pow(2.0 * t - 1.0, 2.0), 0.0)) : h * 0.17 * (1.0 - t) * (1.15 - 0.5 * etage) + 0.05; float bas = feu ? 0.22 : 0.08;
    float3 dir = float3(cos(an), sin(an), 0.0); r *= 1.0 + 0.55 * bruit(float3(dir.xy * 1.7 + al * 9.0, t * 5.0)); float3 p = pied + float3(dir.xy * r, h * (bas + (1.0 - bas) * t)), n = normalize(feu ? float3(dir.xy, 2.0 * t - 0.8) : float3(dir.xy, 0.55));
    if (C.dynamique > 0.0) p.xy += C.dynamique * flexion(a.xy, p.z - z0, C.taille.z);
    float nu = feu ? 1.0 - clamp(C.saison.y * 1.3 - 0.3 * al, 0.0, 1.0) : 0.0, prof = (1.0 - t) * h * 0.22; float3 c = (feu ? hetreAu(al) : sapin(al)) * (0.8 + 0.4 * hasard(int3(i, j, int(al * 1000.0))));
    float3 q = p - C.oeil.xyz, T, S; air(q, 0.5, 5, T, S); sortie.vL = (feuillage(p, n, c, p.z - z0, prof, feu ? 0.5 : 0.15, 0.0) * T + S) * C.lumiere.w; sortie.vP = p; sortie.vA = lerp(0.86, 0.35, nu); position = projette(q);
    return sortie;
}
[shader("fragment")] float4 peint(Passage recu) : SV_Target { float px = length(recu.vP - C.oeil.xyz) * C.oeil.w, b = 0.5 + 0.9 * motif(recu.vP, 1.1, px, 4); if (b > recu.vA) discard; return float4(recu.vL * (0.75 + 0.6 * (recu.vA - b)), 1.0); }
