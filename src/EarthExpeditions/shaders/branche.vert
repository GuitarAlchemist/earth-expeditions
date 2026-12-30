#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
#include "air.glsl"
#include "saison.glsl"
#include "feuillage.glsl"
#include "tache.glsl"
// BRIQUE earth-branches@2. Une branche va du tronc à chaque rameau mesuré. Déduit : le tronc, sous le sommet de l'arbre. Inventé : la courbe et la grosseur.
layout(push_constant) uniform Lot { ivec4 c; vec4 d; } P;   // première tache, ou -1 : les troncs ; -, rayon dégagé, portée
layout(location=0) out vec3 vL;
const vec3 HETRE = vec3(0.150, 0.142, 0.130), SAPIN = vec3(0.075, 0.058, 0.045);
void pose(vec3 a, vec3 b, float ra, float rb, int s, vec3 teinte, float dessus, float prof)
{
    float t = s == 2 || s == 3 || s == 5 ? 1.0 : 0.0, c = s == 1 || s == 4 || s == 5 ? 1.0 : -1.0; vec3 p = mix(a, b, t), v = normalize(C.oeil.xyz - p), x = normalize(cross(b - a, v) + vec3(1e-5)); float r = max(mix(ra, rb, t), 0.45 * length(p - C.oeil.xyz) * C.oeil.w);
    vec3 n = normalize(v * 0.55 + x * c * 0.85); p += x * c * r; vec3 T, S; air(p - C.oeil.xyz, 0.5, 3, T, S); vL = (feuillage(p, n, teinte, dessus, prof, 0.0, 1.0) * T + S) * C.lumiere.w; gl_Position = projette(p - C.oeil.xyz);
}
void main()
{
    gl_Position = vec4(2.0, 2.0, 2.0, 1.0); vL = vec3(0.0); if (SPLATS < 0.5) return;
    if (P.c.x < 0)
    {
        int s = gl_VertexIndex % 6, j = gl_VertexIndex / 6; vec4 a = A.a[gl_InstanceIndex]; float d = length(a.xy - C.oeil.xy); if (d > P.d.z || d < P.d.y) return; vec3 pied = vec3(a.xy, solA(a.xy) - 0.2); float al = hasard(ivec3(a.xy * 10.0, 3)), h = a.z; bool feu = a.w > 3.5; if (h < 2.5) return;
        vec2 bat = (vec2(hasard(ivec3(a.xy * 10.0, 5)), hasard(ivec3(a.xy * 10.0, 6))) - 0.5) * (feu ? 0.12 : 0.02) * h; float haut = feu ? 0.82 : 0.97, t0 = float(j) / 5.0, t1 = float(j + 1) / 5.0; vec3 q0 = pied + vec3(bat * t0 * (1.0 - t0) * 2.0, h * haut * t0), q1 = pied + vec3(bat * t1 * (1.0 - t1) * 2.0, h * haut * t1); float r = 0.012 * h + 0.03;
        pose(q0, q1, r * (1.0 - 0.9 * t0) * (j == 0 ? 1.35 : 1.0), r * (1.0 - 0.9 * t1), s, (feu ? HETRE : SAPIN) * (0.75 + 0.5 * al), max(h * t0, 0.3), (1.0 - t0) * h * 0.2); return;
    }
    int N = 7, i = P.c.x + gl_VertexIndex / (N * 6), j = (gl_VertexIndex / 6) % N, s = gl_VertexIndex % 6; Tache k = tache(i); if (k.genre == 2u) return; float d = length(k.p - C.oeil.xyz); if (d < P.d.y || d > P.d.z * (0.8 + 0.2 * k.h)) return;
    vec3 teinte = (k.genre == 1u ? HETRE : SAPIN) * (0.7 + 0.6 * k.h);
    if (j < 4)
    {
        // plusieurs rameaux se partagent la même grosse branche : même étage du tronc, même secteur ; ils ne se séparent qu'à mi-chemin
        vec2 v = k.p.xy - k.tronc; float l = length(v), z0 = solA(k.tronc), haut = k.p.z - z0; if (!k.attache || l < 0.15 || haut < 0.8 || l > 1.2 * haut + 0.6) return; bool feu = k.genre == 1u; ivec2 kt = ivec2(floor(k.tronc * 2.0));
        float etage = feu ? 1.1 : 0.55, dec = hasard(ivec3(kt, 71)), za = max(k.p.z - (feu ? 0.75 : -0.12) * l, z0 + (feu ? 0.45 : 0.2) * haut), ne = floor((za - z0 - 40.0 + 80.0) / etage + dec - 40.0 / etage); za = z0 + (ne - dec + 0.5) * etage; za = clamp(za, z0 + 0.3, k.p.z + (feu ? -0.1 : 0.6));
        float part = 6.2832 / (feu ? 4.0 : 7.0), dt = 2.4 * ne + 6.2832 * dec, sec = floor((atan(v.y, v.x) - dt) / part), az = (sec + 0.5) * part + dt; vec3 r3 = vec3(hasard(ivec3(kt, int(ne) * 16 + int(sec) + 900)), hasard(ivec3(kt, int(ne) * 16 + int(sec) + 1900)), hasard(ivec3(kt, int(ne) * 16 + int(sec) + 2900)));
        // elle sort du tronc presque à plat, se redresse, puis se courbe vers le rameau mesuré ; chacune à sa hauteur
        za += (r3.x - 0.5) * etage * 1.3; az += (r3.y - 0.5) * 0.5 * part; vec3 a = vec3(k.tronc, za), h = vec3(cos(az), sin(az), 0.0), c = vec3(-h.y, h.x, 0.0) * (r3.z - 0.5) * 0.22 * l; float monte = feu ? 0.30 + 0.55 * r3.z : -0.10 + 0.08 * r3.z;
        vec3 m1 = a + h * 0.24 * l + vec3(0.0, 0.0, monte * 0.10 * l) + c * 0.6, m2 = a + h * 0.50 * l + vec3(0.0, 0.0, monte * 0.42 * l) + c, q = m2 + (m2 - m1) * 0.7; q.z = mix(q.z, k.p.z, 0.35);
        float g = feu ? 0.006 + 0.0075 * l : 0.006 + 0.0045 * l, t0 = float(j - 2) * 0.5, t1 = float(j - 1) * 0.5;
        if (j == 0) pose(a, m1, g * 1.15, g * 0.85, s, teinte, k.dessus, k.prof + 1.0); else if (j == 1) pose(m1, m2, g * 0.85, g * 0.58, s, teinte, k.dessus, k.prof + 1.0);
        else pose(mix(mix(m2, q, t0), mix(q, k.p, t0), t0), mix(mix(m2, q, t1), mix(q, k.p, t1), t1), mix(g * 0.58, 0.004, t0), mix(g * 0.58, 0.004, t1), s, teinte, k.dessus, k.prof + 1.0);
    }
    else
    {
        // brindilles au bout ; tant que les feuilles sont là, leurs rameaux les remplacent
        if (d < P.d.w && (k.genre == 0u || nudite(k.genre, 0.5) < 0.3)) return;
        vec3 u = vec3(hasard(ivec3(i, j, 61)), hasard(ivec3(i, j, 62)), hasard(ivec3(i, j, 63))) * 2.0 - 1.0; vec3 dehors = normalize(vec3(k.attache ? (k.p.xy - k.tronc) * 0.5 : vec2(0.0), 0.6) + k.n * 0.6); pose(k.p, k.p + normalize(dehors * 1.3 + 0.75 * u) * (0.30 + 0.40 * k.h), 0.007, 0.002, s, teinte, k.dessus, k.prof);
    }
}
