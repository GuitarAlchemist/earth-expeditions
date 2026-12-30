#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
#include "air.glsl"
#include "saison.glsl"
#include "feuillage.glsl"
#include "tache.glsl"
// BRIQUE earth-leaves@2. Près de l'œil, chaque point laser porte des rameaux de feuilles ou d'aiguilles. Mesuré : la place du point. Inventé : chaque rameau, dessiné par feuille.frag.
layout(push_constant) uniform Lot { ivec4 c; vec4 d; } P;   // première tache, rameaux par tache ; -, rayon dégagé, rayon des vraies feuilles
layout(location=0) out vec3 vL; layout(location=1) out vec2 vU; layout(location=2) flat out vec4 vG;   // place dans le rameau ; hasard, genre, numéro, part de lumière au travers
void main()
{
    int K = P.c.y, i = P.c.x + gl_VertexIndex / (K * 6), f = (gl_VertexIndex / 6) % K, s = gl_VertexIndex % 6; gl_Position = vec4(2.0, 2.0, 2.0, 1.0); vL = vec3(0.0); vU = vec2(0.0); vG = vec4(0.0);
    Tache k = tache(i); float d = length(k.p - C.oeil.xyz); if (SPLATS < 0.5 || d < P.d.y || !depres(d, k.h, P.d.z) || P.d.x > 0.0 && depres(d, k.h, P.d.x)) return; float gros = P.d.x > 0.0 ? 1.0 + 0.9 * smoothstep(60.0, 110.0, d) : 1.0;   // plus loin, moins de rameaux, plus grands
    ivec3 g = ivec3(i, f, 21); vec3 u = vec3(hasard(g), hasard(g + 101), hasard(g + 211)), b = u * 2.0 - 1.0; b /= max(1.0, length(b)); float w = hasard(g + 307), arbre = 0.5 + 0.5 * bruit(vec3(k.p.xy / 9.0, 4.0));
    if (k.genre == 1u && w < nudite(k.genre, arbre)) return;
    vec3 dehors = normalize(k.n + vec3((k.p.xy - k.tronc) * (k.attache ? 0.25 : 0.0), 0.15)); vec3 p, axe, cote; float L, l;
    if (k.genre == 0u)
    {
        // rameau d'aiguilles : couché, un peu tombant, tourné vers le dehors
        p = k.p + vec3(b.xy * 0.75, b.z * 0.36); axe = normalize(vec3(dehors.xy * 1.1 + 0.8 * b.xy, -0.20 + 0.3 * b.z)); L = 0.34 + 0.20 * w; l = L * 0.62;
    }
    else { float r = k.genre == 2u ? 0.55 : 0.88; p = k.p + b * vec3(r, r, r * 0.72); axe = normalize(b * 0.8 + vec3(0.0, 0.0, -0.10) + 0.8 * dehors); L = (k.genre == 2u ? 0.16 : 0.25) * (0.75 + 0.5 * w); l = L * 0.62; }
    vec3 n = normalize(dehors * 0.5 + vec3(0.0, 0.0, k.genre == 0u ? 1.1 : 0.7) + (k.genre == 0u ? 0.9 : 1.5) * (vec3(u.y, u.z, u.x) - 0.5)); cote = normalize(cross(axe, n)); n = cross(cote, axe);
    p += 0.018 * sin(C.taille.z * vec3(2.1, 1.7, 2.6) + 6.0 * u + p.x); float px = d * C.oeil.w; L = max(L * gros, 1.2 * px); l = max(l * gros, 0.8 * px);
    vU = vec2(s == 1 || s == 4 || s == 5 ? 1.0 : -1.0, s == 2 || s == 3 || s == 5 ? 1.0 : -1.0); vec3 o = axe * L * vU.x + cote * l * vU.y - n * L * 0.18 * vU.x * vU.x; p += o; vG = vec4(u.x, float(k.genre), float((i * 31 + f) & 2047), 0.0);
    vec3 t = k.genre == 0u ? sapin(arbre) * mix(3.2, 1.7, smoothstep(60.0, 180.0, d)) : k.genre == 1u ? hetreAu(clamp(arbre + 0.5 * (w - 0.5), 0.0, 1.0)) : mix(sapin(0.8), herbeAu(0.8, k.p, 1.0), 0.35); t *= 0.65 + 0.75 * u.x;
    t = mix(t, vec3(0.82, 0.84, 0.87), poudre(p, k.dessus, k.prof) * step(0.45, w));
    // la face qui regarde le soleil, et la lumière au travers de l'autre
    vec3 vers = normalize(C.oeil.xyz - p); if (dot(n, vers) < 0.0) n = -n; float creux = clamp(dot(b, dehors) * 0.5 + 0.5, 0.0, 1.0);
    vec3 T, S; air(p - C.oeil.xyz, 0.5, 3, T, S); vL = (feuillage(p, normalize(mix(n, dehors, 0.45)), t, k.dessus, k.prof, k.genre == 0u ? 0.15 : 1.0, 1.0) * mix(0.60, 1.20, creux) * T + S) * C.lumiere.w; gl_Position = projette(p - C.oeil.xyz);
}
