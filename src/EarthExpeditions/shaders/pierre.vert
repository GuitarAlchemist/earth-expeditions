#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
#include "saison.glsl"
// BRIQUE earth-stones@1. De vraies pierres autour de l'œil, posées sur le sol nu. Lu : où le sol est nu. Inventé : chaque pierre, dessinée par pierre.frag.
layout(push_constant) uniform Lot { ivec4 c; vec4 d; } P;   // côté de la grille ; pas, rayon intérieur, rayon extérieur
layout(location=0) out vec3 vP; layout(location=1) out vec3 vN; layout(location=2) flat out vec3 vF; layout(location=3) out vec4 vC; layout(location=4) flat out vec4 vS;   // place ; normales ronde et plate ; teinte et hauteur dans la pierre ; pied, taille, hasard
const float LA = 0.850651, LB = 0.525731;
const vec3 COIN[12] = vec3[12](vec3(-LB,LA,0), vec3(LB,LA,0), vec3(-LB,-LA,0), vec3(LB,-LA,0), vec3(0,-LB,LA), vec3(0,LB,LA), vec3(0,-LB,-LA), vec3(0,LB,-LA), vec3(LA,0,-LB), vec3(LA,0,LB), vec3(-LA,0,-LB), vec3(-LA,0,LB));
const int FACE[60] = int[60](0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1);
vec3 coin(int v, ivec3 k, vec3 forme, mat2 tour, vec2 penche)
{
    vec3 s = COIN[v] * (0.72 + 0.50 * hasard(k + ivec3(0, v, 40))) * forme; s.xy = tour * s.xy; s.z += dot(s.xy, penche); return s;
}
void main()
{
    int n = P.c.x, i = gl_VertexIndex / 60, t = (gl_VertexIndex % 60) / 3, s = gl_VertexIndex % 3; float pas = P.d.x; ivec2 g = ivec2(i % n, i / n) - n / 2 + ivec2(floor(C.oeil.xy / pas)); ivec3 k = ivec3(g, 90 + int(pas * 10.0));
    gl_Position = vec4(2.0, 2.0, 2.0, 1.0); vP = vN = vF = vec3(0.0); vC = vS = vec4(0.0); if (EBOULIS < 0.5) return;
    vec2 p = (vec2(g) + vec2(hasard(k), hasard(k + ivec3(0, 0, 1)))) * pas; float d = length(p - C.oeil.xy), h = hasard(k + ivec3(0, 0, 2)); if (d < P.d.y || d > P.d.z * (0.75 + 0.25 * h) || !dedans(p)) return;
    vec2 u = uvPres(p); vec4 ma = textureLod(tMasqueA, u, 0.0); vec3 m; m.xy = textureLod(tNormale, u, 0.0).rg; m.z = sqrt(max(1.0 - dot(m.xy, m.xy), 0.01));
    // le même partage que relief.frag : ni sur la paroi, ni dans l'herbe, ni sous les arbres
    float nu = (1.0 - ma.r) * (1.0 - smoothstep(0.10, 0.45, ma.a)) * (1.0 - max(ma.g, ma.b)) * smoothstep(0.60, 0.74, m.z), amas = 0.25 + 0.75 * smoothstep(-0.25, 0.35, motif(vec3(p, 17.0), 9.0, 0.02, 3)); if (h > nu * amas * 0.85) return;
    vec3 pied = vec3(p, solA(p)); vec2 neige = neigeAu(pied, m, m, textureLod(tMasqueB, u, 0.0).r, 0.05) * NEIGE; if (neige.x > 0.35) return;
    float q = hasard(k + ivec3(0, 0, 3)), taille = pas * (0.075 + 0.26 * q * q * q * q + 0.06 * hasard(k + ivec3(0, 0, 4))), a = 6.283 * hasard(k + ivec3(0, 0, 5)); vec3 forme = taille * vec3(1.0, 0.62 + 0.3 * hasard(k + ivec3(0, 0, 6)), 0.42 + 0.34 * hasard(k + ivec3(0, 0, 7)));
    mat2 tour = mat2(cos(a), sin(a), -sin(a), cos(a)); vec2 penche = -m.xy / max(m.z, 0.3) + 0.5 * (vec2(hasard(k + ivec3(0, 0, 8)), hasard(k + ivec3(0, 0, 9))) - 0.5);
    vec3 A = coin(FACE[t * 3], k, forme, tour, penche), B = coin(FACE[t * 3 + 1], k, forme, tour, penche), D = coin(FACE[t * 3 + 2], k, forme, tour, penche), o = s == 0 ? A : s == 1 ? B : D, f = normalize(cross(B - A, D - A)); if (dot(f, A + B + D) < 0.0) f = -f;
    vec3 w = pied + o + vec3(0.0, 0.0, forme.z * 0.28); float haut = clamp((o.z / forme.z + 0.6) / 1.4, 0.0, 1.0), brun = smoothstep(2030.0, 2180.0, pied.z) * (1.0 - smoothstep(2450.0, 2620.0, pied.z)), clair = hasard(k + ivec3(0, 0, 12));
vec3 c = mix(vec3(0.120, 0.112, 0.098), mix(vec3(0.255, 0.236, 0.202), vec3(0.250, 0.208, 0.156), brun), clair);
    vP = w; vN = o / (forme * forme); vF = f; vC = vec4(c, haut); vS = vec4(p, taille, hasard(k + ivec3(0, 0, 14)) * 50.0); gl_Position = projette(w - C.oeil.xyz);
}
