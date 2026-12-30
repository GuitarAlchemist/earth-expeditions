import commun;
import bruit;
import saison;
struct Lot { int4 c; float4 d; };
[[vk::push_constant]] ConstantBuffer<Lot> P;   // côté de la grille ; pas, rayon intérieur, rayon extérieur
struct Passage   // place ; normales ronde et plate ; teinte et hauteur dans la pierre ; pied, taille, hasard
{
    [[vk::location(0)]] float3 vP;
    [[vk::location(1)]] float3 vN;
    [[vk::location(2)]] nointerpolation float3 vF;
    [[vk::location(3)]] float4 vC;
    [[vk::location(4)]] nointerpolation float4 vS;
};
// BRIQUE earth-stones@1. De vraies pierres autour de l'œil, posées sur le sol nu. Lu : où le sol est nu. Inventé : chaque pierre, dessinée par pierre.frag.
static const float LA = 0.850651, LB = 0.525731;
static const float3 COIN[12] = { float3(-LB,LA,0), float3(LB,LA,0), float3(-LB,-LA,0), float3(LB,-LA,0), float3(0,-LB,LA), float3(0,LB,LA), float3(0,-LB,-LA), float3(0,LB,-LA), float3(LA,0,-LB), float3(LA,0,LB), float3(-LA,0,-LB), float3(-LA,0,LB) };
static const int FACE[60] = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
float3 coin(int v, int3 k, float3 forme, float2 tour, float2 penche)
{
    float3 s = COIN[v] * (0.72 + 0.50 * hasard(k + int3(0, v, 40))) * forme; s.xy = tourne(tour, s.xy); s.z += dot(s.xy, penche); return s;
}
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, out float4 position : SV_Position)
{
    Passage sortie = {};
    int n = P.c.x, i = sommet / 60, t = (sommet % 60) / 3, s = sommet % 3; float pas = P.d.x; int2 g = int2(i % n, i / n) - n / 2 + int2(floor(C.oeil.xy / pas)); int3 k = int3(g, 90 + int(pas * 10.0));
    position = float4(2.0, 2.0, 2.0, 1.0); sortie.vP = sortie.vN = sortie.vF = float3(0.0); sortie.vC = sortie.vS = float4(0.0); if (C.eboulis < 0.5) return sortie;
    float2 p = (float2(g) + float2(hasard(k), hasard(k + int3(0, 0, 1)))) * pas; float d = length(p - C.oeil.xy), h = hasard(k + int3(0, 0, 2)); if (d < P.d.y || d > P.d.z * (0.75 + 0.25 * h) || !dedans(p)) return sortie;
    float2 u = uvPres(p); float4 ma = tMasqueA.SampleLevel(u, 0.0); float3 m; m.xy = tNormale.SampleLevel(u, 0.0).rg; m.z = sqrt(max(1.0 - dot(m.xy, m.xy), 0.01));
    // le même partage que relief.frag : ni sur la paroi, ni dans l'herbe, ni sous les arbres
    float nu = (1.0 - ma.r) * (1.0 - smoothstep(0.10, 0.45, ma.a)) * (1.0 - max(ma.g, ma.b)) * smoothstep(0.60, 0.74, m.z), amas = 0.25 + 0.75 * smoothstep(-0.25, 0.35, motif(float3(p, 17.0), 9.0, 0.02, 3)); if (h > nu * amas * 0.85) return sortie;
    float3 pied = float3(p, solA(p)); float2 neige = neigeAu(pied, m, m, tMasqueB.SampleLevel(u, 0.0).r, 0.05) * C.neige; if (neige.x > 0.35) return sortie;
    float q = hasard(k + int3(0, 0, 3)), taille = pas * (0.075 + 0.26 * q * q * q * q + 0.06 * hasard(k + int3(0, 0, 4))), a = 6.283 * hasard(k + int3(0, 0, 5)); float3 forme = taille * float3(1.0, 0.62 + 0.3 * hasard(k + int3(0, 0, 6)), 0.42 + 0.34 * hasard(k + int3(0, 0, 7)));
    float2 tour = float2(cos(a), sin(a)); float2 penche = -m.xy / max(m.z, 0.3) + 0.5 * (float2(hasard(k + int3(0, 0, 8)), hasard(k + int3(0, 0, 9))) - 0.5);
    float3 A = coin(FACE[t * 3], k, forme, tour, penche), B = coin(FACE[t * 3 + 1], k, forme, tour, penche), D = coin(FACE[t * 3 + 2], k, forme, tour, penche), o = s == 0 ? A : s == 1 ? B : D, f = normalize(cross(B - A, D - A)); if (dot(f, A + B + D) < 0.0) f = -f;
    float3 w = pied + o + float3(0.0, 0.0, forme.z * 0.28); float haut = clamp((o.z / forme.z + 0.6) / 1.4, 0.0, 1.0), brun = smoothstep(2030.0, 2180.0, pied.z) * (1.0 - smoothstep(2450.0, 2620.0, pied.z)), clair = hasard(k + int3(0, 0, 12));
float3 c = lerp(float3(0.120, 0.112, 0.098), lerp(float3(0.255, 0.236, 0.202), float3(0.250, 0.208, 0.156), brun), clair);
    sortie.vP = w; sortie.vN = o / (forme * forme); sortie.vF = f; sortie.vC = float4(c, haut); sortie.vS = float4(p, taille, hasard(k + int3(0, 0, 14)) * 50.0); position = projette(w - C.oeil.xyz);
    return sortie;
}
[shader("fragment")] float4 peint(Passage recu) : SV_Target
{
    // un calcaire cassé : faces planes aux arêtes usées, grain, petites veines claires, base salie
    float d = length(recu.vP - C.oeil.xyz), px = max(d * C.oeil.w, 0.0004), e = recu.vS.z; float3 q = recu.vP + recu.vS.w;
    float3 b = float3(motif(q, 0.9 * e, px, 5), motif(q.yzx + 3.0, 0.9 * e, px, 5), motif(q.zxy + 7.0, 0.9 * e, px, 5)), n = normalize(lerp(recu.vF, normalize(recu.vN), 0.38) + 0.75 * b);
    float veine = smoothstep(0.93, 0.99, 1.0 - abs(motif(q * float3(1.0, 1.0, 2.5), 1.6 * e, px, 3))), sale = 1.0 - smoothstep(0.05, 0.45, recu.vC.w + 0.4 * b.x);
    float3 a = recu.vC.rgb * (1.0 + 0.9 * motif(q + 11.0, 0.35 * e, px, 4) + 0.35 * b.y); a = lerp(a, float3(0.30, 0.29, 0.27), 0.35 * veine); a = lerp(a, a * float3(0.66, 0.60, 0.52), 0.8 * sale);
    float s = jour(recu.vS.xy, e * recu.vC.w), l = max(dot(n, C.lumiere.xyz), 0.0), creux = clamp(0.8 + 0.7 * b.z, 0.35, 1.1);
    float3 na = normalize(float3(n.xy, max(n.z, -0.05)) + float3(0.0, 0.0, 0.25)); return float4(a / PI * (C.direct.rgb * s * (l + 0.05 * (1.0 - recu.vC.w)) + ambiante(recu.vS.xy, na, 0.25) * creux * lerp(0.45, 1.0, recu.vC.w)) * C.lumiere.w, 1.0);
}
