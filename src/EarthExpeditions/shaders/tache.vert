#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
#include "air.glsl"
#include "saison.glsl"
#include "feuillage.glsl"
// BRIQUE earth-forest-splat@1. Une tache gaussienne par point laser. Mesuré : sa place. Déduit : sa normale, son espèce. Inventé : sa taille.
layout(push_constant) uniform Lot { ivec4 c; vec4 d; } P;   // première tache ; grossissement, rayon dégagé autour de l'œil
layout(location=0) out vec2 vU; layout(location=1) out vec3 vL; layout(location=2) flat out vec4 vG;
void main()
{
    int i = P.c.x + gl_VertexIndex / 6, s = gl_VertexIndex % 6; uint a = F.t[i * 3], b = F.t[i * 3 + 1], c = F.t[i * 3 + 2];
    vec3 p = vec3(float(a & 65535u) / 65535.0 * 5000.0 - DEMI, DEMI - float(a >> 16) / 65535.0 * 5000.0, 1300.0 + float(b & 65535u) / 65535.0 * 2100.0);
    uint genre = (b >> 16) & 3u; float h = float(b >> 18) / 16383.0, prof = float((c >> 16) & 255u) / 12.0, dessus = float(c >> 24) / 5.0; vec3 n = vec3(float(c & 255u) - 128.0, float((c >> 8) & 255u) - 128.0, 0.0) / 127.0; n.z = sqrt(max(1.0 - dot(n.xy, n.xy), 0.04));
    n = normalize(n + 0.55 * (vec3(fract(h * 71.3), fract(h * 193.7), fract(h * 377.1)) - 0.5));
    float arbre = 0.5 + 0.5 * bruit(vec3(p.xy / 9.0, 4.0)), nu = genre == 1u ? 1.0 - clamp(C.saison.y * 1.3 - 0.3 * arbre, 0.0, 1.0) : 0.0;
    vec3 q = p - C.oeil.xyz; float d = length(q), r = (genre == 2u ? 0.42 : genre == 1u ? 0.80 : 0.66) * (0.75 + 0.5 * h) * P.d.x * mix(1.0, 0.62, nu); r = max(r, 0.55 * d * C.oeil.w);
    vec2 e = vec2(s == 1 || s == 4 || s == 5 ? 1.0 : -1.0, s == 2 || s == 3 || s == 5 ? 1.0 : -1.0);
    // aiguilles : tache couchée ; feuilles : tache ronde
    vec3 x = C.droite.xyz, y = C.haut.xyz; vec2 f = genre == 0u ? vec2(1.15, 0.72) : vec2(1.0, 0.92); vec3 o = q + (x * e.x * f.x + y * e.y * f.y) * r * 1.6;
    if (d < P.d.y || SPLATS < 0.5) { gl_Position = vec4(2.0, 2.0, 2.0, 1.0); return; }
    vec3 t = genre == 0u ? sapin(arbre) : genre == 1u ? hetreAu(arbre) : mix(sapin(0.8), herbeAu(0.8, p, 1.0), 0.35); t *= 0.70 + 0.65 * h;
    t = mix(t, vec3(0.82, 0.84, 0.87), poudre(p, dessus, prof) * (1.0 - 0.6 * nu) * step(0.35, h + 0.3));
    vec3 T, S; air(q, 0.5, 5, T, S); vL = (feuillage(p, n, t, dessus, prof, genre == 1u ? 0.55 : 0.15) * T + S) * C.lumiere.w;
    vU = e * 1.6; vG = vec4(h, mix(0.95, 0.42, nu), float(i & 1023), (genre == 0u ? -1.0 : 1.0) * r / (d * C.oeil.w)); gl_Position = projette(o);
}
