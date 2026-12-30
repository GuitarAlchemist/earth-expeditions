import commun;
import meteo;
import bruit;
import air;
import chutes;
struct Lot { int4 c; float4 d; };
[[vk::push_constant]] ConstantBuffer<Lot> P;   // chute, ou -1 : embruns
struct Passage
{
    [[vk::location(0)]] float2 vU;
    [[vk::location(1)]] float3 vL;
    [[vk::location(2)]] nointerpolation float4 vG;
};
// Paquets d'eau le long de trajectoires calculées sur le relief, puis embruns. Une touffe de paquets part ensemble de la lèvre et s'étire en tombant.
static const int TOUFFE = 26;
float3 gausse(int3 i) { return float3(hasard(i) + hasard(i + 101) - 1.0, hasard(i + 211) + hasard(i + 307) - 1.0, hasard(i + 401) + hasard(i + 503) - 1.0) * 1.2; }
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, out float4 position : SV_Position)
{
    Passage sortie = {};
    int i = sommet / 6, s = sommet % 6; float2 e = float2(s == 1 || s == 4 || s == 5 ? 1.0 : -1.0, s == 2 || s == 3 || s == 5 ? 1.0 : -1.0);
    float3 p, v; float r, a, blanc, h = hasard(int3(i, P.c.x, 5)), grain; float eau = debit(), flowPhase = 0.0;
    if (P.c.x >= 0)
    {
        float4 t = E[2 + 2 * P.c.x], g = E[3 + 2 * P.c.x]; float dt = E[0].w, T = g.w; int k = i / TOUFFE; float3 levre = E[int(g.x)].xyz;
        float x = hasard(int3(k, P.c.x, 1)) + C.taille.z / T; int tour = int(floor(x)); int3 q = int3(k, P.c.x, tour);
        float age = frac(x) * T - 0.9 * h * h; int l = int(hasard(q + 17) * t.y); if (age < 0.0) { position = float4(2.0, 2.0, 2.0, 1.0); return { float2(0.0), float3(0.0), float4(0.0) }; }
        float u = age / dt; int j = min(int(u), int(t.z) - 2); float4 A = E[int(t.x) + l * int(t.z) + j], B = E[int(t.x) + l * int(t.z) + j + 1]; if (A.w < 0.0 || B.w < 0.0) { position = float4(2.0, 2.0, 2.0, 1.0); return { float2(0.0), float3(0.0), float4(0.0) }; }
        p = lerp(A.xyz, B.xyz, u - float(j)); v = (B.xyz - A.xyz) / dt; float chute = max(levre.z - p.z, 0.0), contact = lerp(A.w, B.w, u - float(j)), voile = step(0.80, hasard(int3(i, 3, tour)));
        // la touffe se défait dans l'air : plus large en bas, un cinquième des paquets part en voile
        float large = (g.z * 0.7 + 0.024 * min(chute, 180.0)) * lerp(1.0, 0.55, contact) * lerp(1.0, 2.6, voile) * sqrt(t.w); p += gausse(int3(i, 7, tour)) * large + float3(0.0, 0.0, -1.5 * h);
        p.z = max(p.z, solA(p.xy) + 0.15);
        r = lerp(0.45, 1.25, smoothstep(0.0, 160.0, chute)) * (0.6 + 0.8 * h) * lerp(1.0, 1.9, voile) * lerp(1.0, 0.75, contact) * lerp(0.7, 1.0, t.w); a = lerp(0.40, 0.17, smoothstep(0.0, 170.0, chute)) * lerp(1.0, 0.34, voile) * (0.25 + 1.5 * pow(hasard(q + 23), 1.6)); grain = 1.0 - voile;
        // moins d'eau : moins de paquets, à peine plus clairs
        if (hasard(int3(k, 9, tour)) > pow(eau, 0.62)) { position = float4(2.0, 2.0, 2.0, 1.0); return { float2(0.0), float3(0.0), float4(0.0) }; }
        if (C.dynamique > 0.0)
        {
            // Follow the original measured-terrain trajectory; only the outer veil drifts.
            float2 wind = ventChamp(p.xy, C.taille.z);
            p.xy += C.dynamique * wind * voile * (1.8 * smoothstep(0.0, 130.0, chute)) * (1.0 - contact);
            p.z = max(p.z, solA(p.xy) + 0.15);
            float breakUp = 0.5 + 0.5 * sin(age * 4.1 + h * 6.283 + chute * 0.09);
            float edge = smoothstep(0.0, 0.14, age) * (1.0 - smoothstep(T - 0.16, T, age));
            a *= lerp(1.0, edge * (0.72 + 0.56 * breakUp), C.dynamique);
            r *= lerp(1.0, 0.85 + 0.30 * breakUp + 0.16 * contact, C.dynamique);
            // Impact foam broadens while thin moving filaments remain in free fall.
            grain *= 1.0 - 0.42 * C.dynamique * contact;
            flowPhase = C.dynamique * age * 2.1;
        }
        blanc = 0.80;
    }
    else
    {
        int n = int(E[0].z), f = i % n; float4 m = E[2 + 2 * int(E[0].x) + int(E[0].y) + f]; float T = 11.0, x = hasard(int3(i, 2, 1)) + C.taille.z / T; int tour = int(floor(x)); float age = frac(x); float3 g = gausse(int3(i, 31, tour));
        p = m.xyz + g * float3(7.0, 7.0, 5.0) * m.w + float3(4.0, 5.0, 3.5) * age * (0.6 + h) * m.w * 2.2; p.z = max(p.z, solA(p.xy) + 0.8); v = float3(0.0, 0.0, -1.0);
        if (C.dynamique > 0.0)
        {
            float2 wind = ventChamp(m.xy, C.taille.z);
            // Increasing entrainment away from impact; same particle budget.
            p.xy += C.dynamique * wind * (age * age * 12.0 * m.w);
            p.z = max(p.z, solA(p.xy) + 0.8);
            v.xy += C.dynamique * wind * 1.5;
        }
        r = (2.5 + 9.0 * age) * (0.7 + 0.6 * h) * (0.35 + 0.65 * m.w); a = 0.075 * m.w * pow(eau, 0.8) * smoothstep(0.0, 0.12, age) * (1.0 - age) * (1.0 - 0.6 * C.eau.y); blanc = 0.85; grain = 0.0;
    }
    float3 q = p - C.oeil.xyz; float d = length(q), px = d * C.oeil.w; float gros = max(r, 0.62 * px); a *= C.chutes * (r / gros);
    // couché le long du mouvement vu, étiré par la vitesse
    float2 w = float2(dot(v, C.droite.xyz), dot(v, C.haut.xyz)); float vite = length(w); w = vite > 0.1 ? w / vite : float2(0.0, -1.0); float3 y = C.droite.xyz * w.x + C.haut.xyz * w.y, X = C.droite.xyz * w.y - C.haut.xyz * w.x; float longueur = gros + (grain > 0.5 ? 0.085 : 0.03) * vite;
    float3 o = q + X * e.x * gros * 1.7 + y * e.y * longueur * 1.7;
    float3 vers = -q / d; float dessus = max(p.z - solA(p.xy), 0.0), face = dot(vers, C.lumiere.xyz);
    // une gerbe renvoie presque toute la lumière, de tous côtés ; à contre-jour elle en laisse passer davantage
    float3 L = blanc / PI * (C.direct.rgb * jour(p.xy, dessus) * (0.62 + 0.30 * face + 0.75 * pow(max(-face, 0.0), 6.0)) + ambiante(p.xy, normalize(vers + float3(0.0, 0.0, 0.8)), 0.16));
    float3 T, S; air(q, 0.5, 6, T, S); sortie.vL = (L * T + S) * C.lumiere.w; sortie.vU = e * 1.7; sortie.vG = float4(a, grain, h * 91.0 + flowPhase, longueur / gros); position = projette(o);
    return sortie;
}
float h1(float x) { return frac(sin(x * 12.9898) * 43758.5453); }
float n1(float x) { float i = floor(x), f = x - i; return lerp(h1(i), h1(i + 1.0), f * f * (3.0 - 2.0 * f)); }
[shader("fragment")] float4 peint(Passage recu) : SV_Target
{
    float a = recu.vG.x * exp(-1.6 * dot(recu.vU, recu.vU));
    // de près, un paquet se lit comme un faisceau de filets
    float fin = recu.vG.y * clamp(0.35 / max(fwidth(recu.vU.x), 1e-4) - 1.2, 0.0, 1.0); a *= lerp(1.0, 0.35 + 1.3 * n1(recu.vU.x * 5.0 + recu.vG.z) * n1(recu.vU.y * 2.2 * recu.vG.w + recu.vG.z * 3.1 + recu.vU.x), fin);
    if (a < 0.002) discard; return float4(recu.vL * a, a);
}
