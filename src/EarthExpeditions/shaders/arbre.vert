#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
#include "air.glsl"
#include "saison.glsl"
#include "feuillage.glsl"
// BRIQUE earth-forest-mesh@1. Un houppier en anneaux par arbre. Mesuré : place et hauteur. Inventé : la forme.
layout(push_constant) uniform Lot { ivec4 c; vec4 d; } P;   // anneaux, côtés ; -, rayon dégagé
layout(location=0) out vec3 vP; layout(location=1) out vec3 vL; layout(location=2) out float vA;
void main()
{
    vec4 a = A.a[gl_InstanceIndex]; float h = a.z, z0 = solA(a.xy), al = hasard(ivec3(a.xy * 10.0, 3)); vec3 pied = vec3(a.xy, z0), q0 = pied - C.oeil.xyz;
    if (length(q0) < P.d.y || length(q0) > 9000.0 || SPLATS > 0.5) { gl_Position = vec4(2.0, 2.0, 2.0, 1.0); return; }
    int R = P.c.x, N = P.c.y, k = gl_VertexIndex / 6, s = gl_VertexIndex % 6, i = k % N + (s == 1 || s == 4 || s == 5 ? 1 : 0), j = k / N + (s == 2 || s == 3 || s == 5 ? 1 : 0); i %= N;
    bool feu = a.w > 3.5 && (a.w < 4.5 || al > 0.5); float t = float(j) / float(R), an = 6.2832 * (float(i) + 0.5 * float(j & 1)) / float(N) + al * 6.0;
    float etage = fract(t * 6.0), r = feu ? h * 0.30 * sqrt(max(1.0 - pow(2.0 * t - 1.0, 2.0), 0.0)) : h * 0.17 * (1.0 - t) * (1.15 - 0.5 * etage) + 0.05; float bas = feu ? 0.22 : 0.08;
    vec3 dir = vec3(cos(an), sin(an), 0.0); r *= 1.0 + 0.55 * bruit(vec3(dir.xy * 1.7 + al * 9.0, t * 5.0)); vec3 p = pied + vec3(dir.xy * r, h * (bas + (1.0 - bas) * t)), n = normalize(feu ? vec3(dir.xy, 2.0 * t - 0.8) : vec3(dir.xy, 0.55));
    float nu = feu ? 1.0 - clamp(C.saison.y * 1.3 - 0.3 * al, 0.0, 1.0) : 0.0, prof = (1.0 - t) * h * 0.22; vec3 c = (feu ? hetreAu(al) : sapin(al)) * (0.8 + 0.4 * hasard(ivec3(i, j, int(al * 1000.0))));
    vec3 q = p - C.oeil.xyz, T, S; air(q, 0.5, 5, T, S); vL = (feuillage(p, n, c, p.z - z0, prof, feu ? 0.5 : 0.15, 0.0) * T + S) * C.lumiere.w; vP = p; vA = mix(0.86, 0.35, nu); gl_Position = projette(q);
}
