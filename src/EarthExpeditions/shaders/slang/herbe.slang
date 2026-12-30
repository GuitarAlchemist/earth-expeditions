import commun;
import meteo;
import bruit;
import saison;
struct Lot { int4 c; float4 d; };
[[vk::push_constant]] ConstantBuffer<Lot> P;   // côté de la grille ; pas, rayon intérieur, rayon extérieur
struct Passage
{
    [[vk::location(0)]] float3 vL;
};
// BRIQUE earth-grass@2. Touffes de brins autour de l'œil, plus larges et plus espacées au loin. Lu : où il y a de l'herbe. Supposé : la saison. Inventé : chaque brin.
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, out float4 position : SV_Position)
{
    Passage sortie = {};
    int n = P.c.x, i = sommet / 15, b = (sommet % 15) / 3, s = sommet % 3; float pas = P.d.x; int2 g = int2(i % n, i / n) - n / 2 + int2(floor(C.oeil.xy / pas)); int3 k = int3(g, 7);
    float2 h = float2(hasard(k), hasard(k + int3(0, 0, 1))), p = (float2(g) + h) * pas; float d = length(p - C.oeil.xy); position = float4(2.0, 2.0, 2.0, 1.0); if (d < P.d.y || d > P.d.z || !dedans(p)) return sortie;
    float2 u = uvPres(p); float4 ma = tMasqueA.SampleLevel(u, 0.0); float3 m; m.xy = tNormale.SampleLevel(u, 0.0).rg; m.z = sqrt(max(1.0 - dot(m.xy, m.xy), 0.01)); float touffe = motif(float3(p, 1.0), 2.4, 0.02, 4), dense = ma.a * smoothstep(0.55, 0.8, m.z) * (0.85 + 0.9 * touffe); if (hasard(k + int3(0, 0, 2)) > dense * 1.5) return sortie;
    float3 pied = float3(p, solA(p)); float2 neige = neigeAu(pied, m, m, tMasqueB.SampleLevel(u, 0.0).r, 0.05) * C.neige; float haut = (0.09 + 0.20 * h.x * h.x + 0.16 * max(touffe, 0.0)) * lerp(0.55, 1.0, C.saison.w) * (1.0 - 0.96 * smoothstep(0.1, 0.7, neige.x)) * (1.0 + 0.5 * smoothstep(0.1, 1.0, pas)); if (haut < 0.02) return sortie;
    // cinq brins par touffe, chacun un triangle penché
    float a = 6.283 * hasard(k + int3(0, b, 3)), q = hasard(k + int3(0, b, 9)); float2 dir = float2(cos(a), sin(a)); float l = max(0.0045 + 0.004 * q, 0.55 * d * C.oeil.w) * (pas > 0.1 ? 1.4 : 1.0) + 0.030 * pas * step(0.1, pas), vent = 0.05 * sin(C.taille.z * 1.7 + p.x * 0.7 + p.y * 0.4);
    float3 o = pied + float3(dir * min(pas, 0.5) * (0.10 + 0.60 * q), -0.01); float t = s == 2 ? 1.0 : 0.0; float3 w = o + float3(dir * (0.55 * q + vent) * haut * t, haut * (0.7 + 0.5 * q) * t) + C.droite.xyz * l * (s == 0 ? -1.0 : s == 1 ? 1.0 : 0.0);
    if (C.dynamique > 0.0) w.xy += C.dynamique * ventChamp(p, C.taille.z) * (haut * 0.55 * t);
    // chaque touffe a sa couleur : tendre, sombre, ou déjà jaune
    float sorte = hasard(k + int3(0, 0, 21)), clair = 0.62 + 0.75 * hasard(k + int3(0, 0, 23)); float3 teinte = clair * (sorte < 0.24 ? float3(0.62, 0.78, 0.80) : sorte < 0.42 ? float3(1.75, 1.35, 1.15) : float3(1.0, 1.06, 0.92));
    float3 c = herbeAu(ma.a, pied, 0.05) * teinte * (0.75 + 0.5 * q) * lerp(0.42, 1.18, t), nn = normalize(m * 1.4 + float3(dir * 0.5, 0.0)); float j = jour(p, haut * t), e = dot(nn, C.lumiere.xyz);
    float3 v = normalize(C.oeil.xyz - w); sortie.vL = c / PI * (C.direct.rgb * j * (max(e, 0.0) * 0.8 + 0.12 + 0.5 * pow(max(dot(-v, C.lumiere.xyz), 0.0), 3.0)) + ambiante(p, nn, 0.16) * lerp(0.5, 1.0, t)) * C.lumiere.w; position = projette(w - C.oeil.xyz);
    return sortie;
}
[shader("fragment")] float4 peint(Passage recu) : SV_Target { return float4(recu.vL, 1.0); }
