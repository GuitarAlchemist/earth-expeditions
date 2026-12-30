import commun;
import meteo;
import bruit;
import etoiles;
struct Passage
{
    [[vk::location(0)]] float3 vD;
};
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, out float4 position : SV_Position)
{
    Passage sortie = {};
    float2 c = float2(float((sommet << 1) & 2), float(sommet & 2)) * 2.0 - 1.0;
    sortie.vD = C.avant.xyz + C.droite.xyz * (c.x / C.droite.w) - C.haut.xyz * (c.y / C.haut.w); position = float4(c, 0.0, 1.0);
    return sortie;
}
// BRIQUE earth-stars@1. Mesuré : la place et l'éclat des 108 étoiles les plus connues, la place du plan de la Galaxie. Inventé : les étoiles faibles et les nuages de la Voie lactée.
float3 etoiles(float3 d)
{
    // du repère de la scène au repère du ciel : grille vers nord vrai, puis latitude, puis heure sidérale
    static const float TOUR = 0.03822, LAT = 0.74503; float ct = cos(TOUR), st = sin(TOUR); float3 v = float3(ct * d.x - st * d.y, st * d.x + ct * d.y, d.z);
    float a = cos(LAT) * v.z - sin(LAT) * v.y, b = -v.x, th = C.eau.z; float3 e = float3(cos(th) * a + sin(th) * b, sin(th) * a - cos(th) * b, sin(LAT) * v.z + cos(LAT) * v.y), L = float3(0.0); float px = max(C.oeil.w, 2e-4), r = 0.95 * px;
    for (int i = 0; i < BRILLANTES; i++) { float c = dot(e, ETOILE[i].xyz); if (c < 0.9995) continue; float x = length(e - ETOILE[i].xyz) / (r * (1.0 + 0.35 * max(1.5 - ETOILE[i].w, 0.0))); L += COULEUR_ETOILE[i] * exp(-x * x) * 1.35 * pow(10.0, -0.24 * (ETOILE[i].w - 1.6)); }
    // les autres : une par case au plus, plus nombreuses quand elles sont plus faibles
    float3 q = abs(e); int face = q.x > q.y && q.x > q.z ? 0 : q.y > q.z ? 1 : 2; float2 u = face == 0 ? e.yz / e.x : face == 1 ? e.xz / e.y : e.xy / e.z; float cote = face == 0 ? e.x : face == 1 ? e.y : e.z; int3 k = int3(int2(floor(u * 42.0)), face * 2 + (cote > 0.0 ? 1 : 0));
    static const float3 POLE = float3(-0.8677, -0.1979, 0.4559), CENTRE = float3(-0.0549, -0.8734, -0.4838); float lat = asin(clamp(dot(e, POLE), -1.0, 1.0)), vers = dot(e, CENTRE), bande = exp(-pow(lat / 0.16, 2.0));
    if (hasard(k) < 0.24 + 0.45 * bande)
    {
        float2 w = (float2(k.xy) + 0.12 + 0.76 * float2(hasard(k + int3(0, 0, 11)), hasard(k + int3(0, 0, 23)))) / 42.0; float3 s = normalize((face == 0 ? float3(1.0, w) : face == 1 ? float3(w.x, 1.0, w.y) : float3(w, 1.0)) * sign(cote)); float m = max(5.9 + 0.87 * log(max(hasard(k + int3(0, 0, 37)), 1e-4)), 2.6), x = length(e - s) / r;
        L += lerp(float3(0.82, 0.90, 1.0), float3(1.0, 0.86, 0.70), hasard(k + int3(0, 0, 41))) * exp(-x * x) * pow(10.0, -0.34 * (m - 1.2));
    }
    float nue = 0.55 + 0.9 * motif(e * 10.0, 2.6, 0.01, 6), faille = smoothstep(0.0, 0.5, motif(e * 10.0 + 31.0, 3.0, 0.01, 5) + 0.55 * exp(-pow((lat - 0.02) / 0.05, 2.0)) - 0.15) * smoothstep(-0.2, 0.6, vers);
    L += float3(0.92, 0.95, 1.0) * 0.034 * bande * max(nue, 0.0) * (0.45 + 0.9 * smoothstep(-0.2, 1.0, vers)) * (1.0 - 0.75 * faille);
    return L * exp(-0.16 / max(d.z + 0.02, 0.03));   // près de l'horizon, l'air les affaiblit
}
[shader("fragment")] float4 peint(Passage recu) : SV_Target
{
    float3 d = normalize(recu.vD), L = cielVers(d);
    // disque du soleil, assombri au bord, et de la lune avec sa phase
    float s = acos(clamp(dot(d, C.soleil.xyz), -1.0, 1.0)), r = 0.00465, f = max(C.oeil.w, 1e-4);
    L += C.direct.rgb * (dot(C.soleil.xyz, C.lumiere.xyz) > 0.999 ? 1.0 : 0.0) * 1.2e4 * (1.0 - smoothstep(r - f, r + f, s)) * (1.0 - 0.6 * (1.0 - sqrt(max(1.0 - s * s / (r * r), 0.0))));
    float m = acos(clamp(dot(d, C.lune.xyz), -1.0, 1.0)), q = 0.00452; if (m < q + f && C.lune.z > -0.01)
    {
        float3 x = normalize(cross(C.lune.xyz, float3(0, 0, 1))), y = cross(x, C.lune.xyz); float2 e = float2(dot(d, x), dot(d, y)) / q; float3 nn = x * e.x + y * e.y - C.lune.xyz * sqrt(max(1.0 - dot(e, e), 0.0));
        L += float3(1.0, 0.96, 0.88) * (0.10 * smoothstep(0.0, 0.08, dot(nn, C.soleil.xyz)) * (1.0 + 0.3 * bruit(nn * 2.6))) * 0.31 * (1.0 - smoothstep(q - f, q + f, m)) * 0.8 * lerp(1.0, 9.0 / max(C.lumiere.w, 9.0) * 9.0, smoothstep(-2.0, -10.0, C.soleil.w));
    }
    if (C.dynamique > 0.0 && d.z > 0.015 && C.soleil.w > -6.0 && C.oeil.z < NUAGE_Z)
    {
        float dist = (NUAGE_Z - C.oeil.z) / d.z;
        float c = nuageDensite(C.oeil.xy + d.xy * dist, C.taille.z, dist * C.oeil.w);
        c *= C.dynamique * smoothstep(0.015, 0.10, d.z) * smoothstep(-6.0, 5.0, C.soleil.w);
        float rim = 0.35 * pow(max(dot(d, C.soleil.xyz), 0.0), 12.0);
        float3 cloud = C.ciel[0].rgb * (1.0 + rim) + C.direct.rgb * (0.14 + rim) / PI;
        L = lerp(L, cloud, c * 0.92);
    }
    // l'œil habitué à la nuit : l'éclat des étoiles est réglé pour l'écran, et la pleine lune en efface la plupart
    L *= C.lumiere.w; float nuit = smoothstep(-7.0, -15.0, C.soleil.w); if (nuit > 0.0) L += 1.9 * etoiles(d) * nuit * (1.0 - 0.72 * C.lune.w * smoothstep(-0.02, 0.25, C.lune.z)); return float4(L, 1.0);
}
