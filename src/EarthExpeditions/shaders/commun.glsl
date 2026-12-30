// Une scène terrestre. x est, y nord, z altitude, en mètres, depuis le centre de l'emprise.
layout(set=0,binding=0,std140) uniform Cadre
{
    vec4 droite, haut, avant;     // xyz : axes de l'œil ; w : échelles de projection x, y, plan proche
    vec4 oeil;                    // xyz ; w : mètres par mètre de distance pour un pixel
    vec4 lumiere;                 // xyz : vers le soleil, ou la lune la nuit ; w : exposition
    vec4 direct;                  // lumière directe au sol, 1 = soleil hors de l'air ; w : coefficient de Mie
    vec4 ciel[4];                 // lumière du ciel : moyenne, puis pente vers l'est, le nord et le haut
    vec4 saison;                  // jours depuis le 1er octobre, feuilles, automne, vert de l'herbe
    vec4 eau;                     // débit, gel, givre, brume de vallée
    vec4 soleil, lune;            // xyz : direction ; w : hauteur du soleil en degrés, part éclairée de la lune
    vec4 taille;                  // largeur, hauteur, temps en secondes, essai
    vec4 brique[4];               // une part de 0 à 1 par brique
} C;
layout(set=0,binding=1) uniform sampler2D tHauteur;    // relief IGN à 1 m, jamais modifié
layout(set=0,binding=2) uniform sampler2D tLoin;       // 15 m
layout(set=0,binding=3) uniform sampler2D tNormale;
layout(set=0,binding=4) uniform sampler2D tMasqueA;    // roche, conifères, feuillus, vert
layout(set=0,binding=5) uniform sampler2D tMasqueB;    // neige tardive, eau, trou du relevé, buissons
layout(set=0,binding=6) uniform sampler2D tDetail;     // couleur de la photo aérienne au mètre, divisée par sa moyenne sur 15 m ; a : fiable
layout(set=0,binding=7) uniform sampler2D tLoinMasque; // vert, forêt, neige tardive, clarté
layout(set=0,binding=8) uniform sampler2D tCielVu;     // part de ciel vue, et d'où
layout(set=0,binding=9) uniform sampler2D tOmbre;      // plafond d'ombre moins le sol, distance de l'obstacle
layout(set=0,binding=10) uniform sampler2D tOmbreLoin;
layout(set=0,binding=11) uniform sampler2D tRebond;
layout(set=0,binding=12) uniform sampler2D tCiel;
layout(set=0,binding=13,std430) readonly buffer Taches { uint t[]; } F;   // forêt : un point laser par tache
layout(set=0,binding=14,std430) readonly buffer Arbres { vec4 a[]; } A;   // arbres du maillage : place, hauteur, espèce
const float PI = 3.14159265;
const float COTE = 5001.0, DEMI = 2500.0;
#define ROCHE C.brique[0].x
#define OMBRE C.brique[0].y
#define EBOULIS C.brique[0].z
#define AIR C.brique[0].w
#define FORET C.brique[1].x
#define SPLATS C.brique[1].y
#define HERBE C.brique[1].z
#define NEIGE C.brique[1].w
#define EAU C.brique[2].x
#define BRUME C.brique[2].y
#define CIEL C.brique[2].z
#define ACCORD C.brique[2].w
vec2 uvPres(vec2 p) { return vec2(p.x + DEMI + 0.5, DEMI - p.y + 0.5) / COTE; }
vec2 uvLoin(vec2 p) { return vec2(p.x + 15007.5, 15007.5 - p.y) / 30015.0; }
bool dedans(vec2 p) { return max(abs(p.x), abs(p.y)) < DEMI - 1.0; }
vec4 projette(vec3 q) { return vec4(C.droite.w * dot(C.droite.xyz, q), -C.haut.w * dot(C.haut.xyz, q), C.avant.w, dot(C.avant.xyz, q)); }
float solA(vec2 p) { return dedans(p) ? textureLod(tHauteur, uvPres(p), 0.0).r : textureLod(tLoin, uvLoin(p), 0.0).r; }
// Part de la lumière directe qui arrive à une hauteur donnée au-dessus du sol. La pénombre s'élargit avec la distance de l'obstacle.
float jourFlou(vec2 p, float dessus, float flou)
{
    float n = float(textureSize(tOmbre, 0).x), pas = 5000.0 / (n - 1.0);
    vec2 o = dedans(p) ? textureLod(tOmbre, (vec2(p.x + DEMI, DEMI - p.y) / pas + 0.5) / n, 0.0).rg : textureLod(tOmbreLoin, (vec2(p.x + 15000.0, 15000.0 - p.y) / 30.0 + 0.5) / 1001.0, 0.0).rg;
    float l = max(0.12 + flou, o.g * 0.0047 / max(C.lumiere.z, 0.05));
    return mix(1.0, 1.0 - smoothstep(-l, l, o.r - dessus), OMBRE);
}
float jour(vec2 p, float dessus) { return jourFlou(p, dessus, 0.0); }
vec3 cielVers(vec3 d)
{
    float el = asin(clamp(d.z, -1.0, 1.0)) / (PI / 2.0), v = el < 0.0 ? -sqrt(-el) : sqrt(el);
    return textureLod(tCiel, vec2(atan(d.x, d.y) / (2.0 * PI) + 0.5 / 256.0, ((v * 0.5 + 0.5) * 191.0 + 0.5) / 192.0), 0.0).rgb;
}
// Éclairement du ciel et du sol d'en face, pour une normale. albedo : part renvoyée par les alentours.
vec3 ambiante(vec2 p, vec3 n, float albedo)
{
    vec4 v = dedans(p) ? textureLod(tCielVu, (vec2(p.x + DEMI, DEMI - p.y) / 5.0 + 0.5) / 1001.0, 0.0) : vec4(0.5 + 0.45 * n.z, n.xy * 0.45, n.z * 0.14);
    vec3 s = max(C.ciel[0].rgb * v.x + C.ciel[1].rgb * v.y + C.ciel[2].rgb * v.z + C.ciel[3].rgb * v.w, C.ciel[0].rgb * v.x * 0.25);
    vec3 r = dedans(p) ? textureLod(tRebond, (vec2(p.x + DEMI, DEMI - p.y) / 40.0 + 0.5) / 126.0, 0.0).rgb : C.ciel[0].rgb * PI;
    return s * PI + r * albedo * (1.0 - v.x);
}
