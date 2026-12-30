// Une scène terrestre. x est, y nord, z altitude, en mètres, depuis le centre de l'emprise.
// Même contrat que commun.glsl : mêmes numéros, mêmes tailles. Les briques se lisent par leur nom : C.roche, C.ombre...
import meteo;
struct Cadre
{
    float4 droite, haut, avant;     // xyz : axes de l'œil ; w : échelles de projection x, y, plan proche
    float4 oeil;                    // xyz ; w : mètres par mètre de distance pour un pixel
    float4 lumiere;                 // xyz : vers le soleil, ou la lune la nuit ; w : exposition
    float4 direct;                  // lumière directe au sol, 1 = soleil hors de l'air ; w : coefficient de Mie
    float4 ciel[4];                 // lumière du ciel : moyenne, puis pente vers l'est, le nord et le haut
    float4 saison;                  // jours depuis le 1er octobre, feuilles, automne, vert de l'herbe
    float4 eau;                     // débit, gel, givre, brume de vallée
    float4 soleil, lune;            // xyz : direction ; w : hauteur du soleil en degrés, part éclairée de la lune
    float4 taille;                  // largeur, hauteur, temps en secondes, essai
    float4 brique[4];               // une part de 0 à 1 par brique
    property float roche { get { return brique[0].x; } }
    property float ombre { get { return brique[0].y; } }
    property float eboulis { get { return brique[0].z; } }
    property float air { get { return brique[0].w; } }
    property float foret { get { return brique[1].x; } }
    property float splats { get { return brique[1].y; } }
    property float herbe { get { return brique[1].z; } }
    property float neige { get { return brique[1].w; } }
    property float chutes { get { return brique[2].x; } }
    property float brume { get { return brique[2].y; } }
    property float voute { get { return brique[2].z; } }
    property float accord { get { return brique[2].w; } }
    property float dynamique { get { return brique[3].x; } }
};
[[vk::binding(0, 0)]] ConstantBuffer<Cadre> C;
[[vk::binding(1, 0)]] Sampler2D tHauteur;    // relief IGN à 1 m, jamais modifié
[[vk::binding(2, 0)]] Sampler2D tLoin;       // 15 m
[[vk::binding(3, 0)]] Sampler2D tNormale;
[[vk::binding(4, 0)]] Sampler2D tMasqueA;    // roche, conifères, feuillus, vert
[[vk::binding(5, 0)]] Sampler2D tMasqueB;    // neige tardive, eau, trou du relevé, buissons
[[vk::binding(6, 0)]] Sampler2D tDetail;     // couleur de la photo aérienne au mètre, divisée par sa moyenne sur 15 m ; a : fiable
[[vk::binding(7, 0)]] Sampler2D tLoinMasque; // vert, forêt, neige tardive, clarté
[[vk::binding(8, 0)]] Sampler2D tCielVu;     // part de ciel vue, et d'où
[[vk::binding(9, 0)]] Sampler2D tOmbre;      // plafond d'ombre moins le sol, distance de l'obstacle
[[vk::binding(10, 0)]] Sampler2D tOmbreLoin;
[[vk::binding(11, 0)]] Sampler2D tRebond;
[[vk::binding(12, 0)]] Sampler2D tCiel;
[[vk::binding(13, 0)]] StructuredBuffer<uint> F;     // forêt : un point laser par tache
[[vk::binding(14, 0)]] StructuredBuffer<float4> A;   // arbres du maillage : place, hauteur, espèce
static const float PI = 3.14159265;
static const float COTE = 5001.0, DEMI = 2500.0;
float largeur(Sampler2D t) { uint l, h; t.GetDimensions(l, h); return float(l); }
float2 uvPres(float2 p) { return float2(p.x + DEMI + 0.5, DEMI - p.y + 0.5) / COTE; }
float2 uvLoin(float2 p) { return float2(p.x + 15007.5, 15007.5 - p.y) / 30015.0; }
bool dedans(float2 p) { return max(abs(p.x), abs(p.y)) < DEMI - 1.0; }
float4 projette(float3 q) { return float4(C.droite.w * dot(C.droite.xyz, q), -C.haut.w * dot(C.haut.xyz, q), C.avant.w, dot(C.avant.xyz, q)); }
float solA(float2 p) { return dedans(p) ? tHauteur.SampleLevel(uvPres(p), 0.0).r : tLoin.SampleLevel(uvLoin(p), 0.0).r; }
// Part de la lumière directe qui arrive à une hauteur donnée au-dessus du sol. La pénombre s'élargit avec la distance de l'obstacle.
float jourRelief(float2 p, float dessus, float flou)
{
    float n = largeur(tOmbre), pas = 5000.0 / (n - 1.0);
    float2 o = dedans(p) ? tOmbre.SampleLevel((float2(p.x + DEMI, DEMI - p.y) / pas + 0.5) / n, 0.0).rg : tOmbreLoin.SampleLevel((float2(p.x + 15000.0, 15000.0 - p.y) / 30.0 + 0.5) / 1001.0, 0.0).rg;
    float l = max(0.12 + flou, o.g * 0.0047 / max(C.lumiere.z, 0.05));
    float shadow = lerp(1.0, 1.0 - smoothstep(-l, l, o.r - dessus), C.ombre);
    return shadow;
}
float jourFlou(float2 p, float dessus, float flou)
{
    float shadow = jourRelief(p, dessus, flou);
    // Same cloud field as the sky. No change to the terrain or existing shadow maps.
    if (C.dynamique > 0.0 && C.soleil.w > 0.0)
        shadow *= lerp(1.0, nuageOmbre(p, solA(p) + dessus, C.soleil.xyz, C.taille.z), C.dynamique);
    return shadow;
}
float jour(float2 p, float dessus) { return jourFlou(p, dessus, 0.0); }
float3 cielVers(float3 d)
{
    float el = asin(clamp(d.z, -1.0, 1.0)) / (PI / 2.0); float v = el < 0.0 ? -sqrt(-el) : sqrt(el);
    return tCiel.SampleLevel(float2(atan2(d.x, d.y) / (2.0 * PI) + 0.5 / 256.0, ((v * 0.5 + 0.5) * 191.0 + 0.5) / 192.0), 0.0).rgb;
}
// Éclairement du ciel et du sol d'en face, pour une normale. albedo : part renvoyée par les alentours.
float3 ambiante(float2 p, float3 n, float albedo)
{
    float4 v = dedans(p) ? tCielVu.SampleLevel((float2(p.x + DEMI, DEMI - p.y) / 5.0 + 0.5) / 1001.0, 0.0) : float4(0.5 + 0.45 * n.z, n.xy * 0.45, n.z * 0.14);
    float3 s = max(C.ciel[0].rgb * v.x + C.ciel[1].rgb * v.y + C.ciel[2].rgb * v.z + C.ciel[3].rgb * v.w, C.ciel[0].rgb * v.x * 0.25);
    float3 r = dedans(p) ? tRebond.SampleLevel((float2(p.x + DEMI, DEMI - p.y) / 40.0 + 0.5) / 126.0, 0.0).rgb : C.ciel[0].rgb * PI;
    return s * PI + r * albedo * (1.0 - v.x);
}
