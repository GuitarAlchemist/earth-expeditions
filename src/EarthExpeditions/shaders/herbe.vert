#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
#include "saison.glsl"
// BRIQUE earth-grass@2. Touffes de brins autour de l'œil, plus larges et plus espacées au loin. Lu : où il y a de l'herbe. Supposé : la saison. Inventé : chaque brin.
layout(push_constant) uniform Lot { ivec4 c; vec4 d; } P;   // côté de la grille ; pas, rayon intérieur, rayon extérieur
layout(location=0) out vec3 vL;
void main()
{
    int n = P.c.x, i = gl_VertexIndex / 15, b = (gl_VertexIndex % 15) / 3, s = gl_VertexIndex % 3; float pas = P.d.x; ivec2 g = ivec2(i % n, i / n) - n / 2 + ivec2(floor(C.oeil.xy / pas)); ivec3 k = ivec3(g, 7);
    vec2 h = vec2(hasard(k), hasard(k + ivec3(0, 0, 1))), p = (vec2(g) + h) * pas; float d = length(p - C.oeil.xy); gl_Position = vec4(2.0, 2.0, 2.0, 1.0); if (d < P.d.y || d > P.d.z || !dedans(p)) return;
    vec2 u = uvPres(p); vec4 ma = textureLod(tMasqueA, u, 0.0); vec3 m; m.xy = textureLod(tNormale, u, 0.0).rg; m.z = sqrt(max(1.0 - dot(m.xy, m.xy), 0.01)); float touffe = motif(vec3(p, 1.0), 2.4, 0.02, 4), dense = ma.a * smoothstep(0.55, 0.8, m.z) * (0.85 + 0.9 * touffe); if (hasard(k + ivec3(0, 0, 2)) > dense * 1.5) return;
    vec3 pied = vec3(p, solA(p)); vec2 neige = neigeAu(pied, m, m, textureLod(tMasqueB, u, 0.0).r, 0.05) * NEIGE; float haut = (0.09 + 0.20 * h.x * h.x + 0.16 * max(touffe, 0.0)) * mix(0.55, 1.0, C.saison.w) * (1.0 - 0.96 * smoothstep(0.1, 0.7, neige.x)) * (1.0 + 0.5 * smoothstep(0.1, 1.0, pas)); if (haut < 0.02) return;
    // cinq brins par touffe, chacun un triangle penché
    float a = 6.283 * hasard(k + ivec3(0, b, 3)), q = hasard(k + ivec3(0, b, 9)); vec2 dir = vec2(cos(a), sin(a)); float l = max(0.0045 + 0.004 * q, 0.55 * d * C.oeil.w) * (pas > 0.1 ? 1.4 : 1.0) + 0.030 * pas * step(0.1, pas), vent = 0.05 * sin(C.taille.z * 1.7 + p.x * 0.7 + p.y * 0.4);
    vec3 o = pied + vec3(dir * min(pas, 0.5) * (0.10 + 0.60 * q), -0.01); float t = s == 2 ? 1.0 : 0.0; vec3 w = o + vec3(dir * (0.55 * q + vent) * haut * t, haut * (0.7 + 0.5 * q) * t) + C.droite.xyz * l * (s == 0 ? -1.0 : s == 1 ? 1.0 : 0.0);
    // chaque touffe a sa couleur : tendre, sombre, ou déjà jaune
    float sorte = hasard(k + ivec3(0, 0, 21)), clair = 0.62 + 0.75 * hasard(k + ivec3(0, 0, 23)); vec3 teinte = clair * (sorte < 0.24 ? vec3(0.62, 0.78, 0.80) : sorte < 0.42 ? vec3(1.75, 1.35, 1.15) : vec3(1.0, 1.06, 0.92));
    vec3 c = herbeAu(ma.a, pied, 0.05) * teinte * (0.75 + 0.5 * q) * mix(0.42, 1.18, t), nn = normalize(m * 1.4 + vec3(dir * 0.5, 0.0)); float j = jour(p, haut * t), e = dot(nn, C.lumiere.xyz);
    vec3 v = normalize(C.oeil.xyz - w); vL = c / PI * (C.direct.rgb * j * (max(e, 0.0) * 0.8 + 0.12 + 0.5 * pow(max(dot(-v, C.lumiere.xyz), 0.0), 3.0)) + ambiante(p, nn, 0.16) * mix(0.5, 1.0, t)) * C.lumiere.w; gl_Position = projette(w - C.oeil.xyz);
}
