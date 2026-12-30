#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
#include "air.glsl"
#include "saison.glsl"
#include "roche.glsl"
#include "eboulis.glsl"
#include "eau.glsl"
layout(push_constant) uniform Carre { ivec4 c; vec4 d; } P;
layout(location=0) in vec3 vQ;
layout(location=0) out vec4 couleur;
void main()
{
    vec3 p = C.oeil.xyz + vQ, n, a, large; float pose = 1.0; float d = length(vQ), px = max(d * C.oeil.w, 0.004), vu = 1.0, tard, foret = 0.0;
    if (P.d.y > 0.5)
    {
        if (max(abs(p.x), abs(p.y)) < DEMI - 14.0) discard;
        vec2 u = uvLoin(p.xy), e = vec2(1.0 / 2001.0, 0.0);
        n = normalize(vec3(texture(tLoin, u - e).r - texture(tLoin, u + e).r, texture(tLoin, u + e.yx).r - texture(tLoin, u - e.yx).r, 30.0)); large = n;
        n = normalize(n + (1.0 - n.z) * vec3(motif(p * vec3(1, 1, 2), 90.0, px, 4), motif(p.yxz * vec3(1, 1, 2) + 5.0, 90.0, px, 4), 0.4 * motif(p + 3.0, 60.0, px, 3)) * 1.6);
        vec4 m = texture(tLoinMasque, vec2(p.x + 15015.0, 15015.0 - p.y) / 30030.0); tard = m.b * 0.7; foret = m.g * (1.0 - smoothstep(2250.0, 2400.0, p.z));
        vec3 r = mix(vec3(0.150, 0.146, 0.140), vec3(0.245, 0.232, 0.212), smoothstep(-0.4, 0.5, motif(p * vec3(1, 1, 3), 210.0, px, 4) + 0.3 * n.z));
        a = mix(r, herbeAu(1.0, p, px), m.r * smoothstep(0.55, 0.80, n.z)); a = mix(a, mix(sapin(0.5), hetreAu(0.5), smoothstep(-0.1, 0.25, motif(p, 700.0, px, 3))), foret);
    }
    else
    {
        vec2 u = uvPres(p.xy);
        n.xy = texture(tNormale, u).rg; n.z = sqrt(max(1.0 - dot(n.xy, n.xy), 1e-4)); n = normalize(n);
        large.xy = textureLod(tNormale, u, 4.0).rg; large.z = sqrt(max(1.0 - dot(large.xy, large.xy), 1e-4));
        vec4 ma = texture(tMasqueA, u); vec3 nCarte = n; pose = n.z; float raide = 1.0 - smoothstep(0.62, 0.76, n.z);
        // sur une paroi, un mètre au sol couvre plusieurs mètres de roche : la normale et les masques vus d'en haut s'y étirent. La brique roche prend le relais.
        n = normalize(mix(n, large, 0.6 * raide)); ma.r = max(ma.r, raide * (1.0 - 0.85 * max(ma.g, ma.b))); vec4 mb = texture(tMasqueB, u), t = texture(tDetail, u); tard = mb.r;
        // la photo ne donne que ses écarts au mètre, atténués : sa saison, sa neige et ses ombres n'entrent pas
        vec3 grain = mix(vec3(1.0), clamp(t.rgb / 0.502, 0.45, 1.7), t.a * 0.75);
        float vert = clamp(ma.a + 0.45 * motif(p + 63.0, 14.0, px, 5), 0.0, 1.0) * smoothstep(0.02, 0.12, ma.a) * smoothstep(0.60, 0.78, nCarte.z + 0.08 * motif(p, 5.0, px, 3)); foret = max(ma.g, ma.b);
        a = vec3(0.178, 0.166, 0.147); vec3 n0 = n;
        briqueEboulis(p, d, (1.0 - ma.r) * (1.0 - smoothstep(0.25, 0.7, vert)), n, a, vu);
        float pre = smoothstep(0.2, 0.65, vert); a = mix(a, herbeAu(vert, p, px) * mix(0.55, 0.85, smoothstep(20.0, 160.0, d) + 1.0 - HERBE), pre); n = normalize(mix(n, large + vec3(0.22 * motif(p + 5.0, 0.6, px, 4), 0.22 * motif(p.yxz + 5.0, 0.6, px, 4), 0.0), 0.6 * pre)); vu *= 1.0 - 0.25 * pre; a = mix(a, vec3(0.055, 0.050, 0.028), mb.a * 0.6);
        a = mix(a, a * grain, 1.0 - ma.r);
        // sous les arbres : de loin la couleur des houppiers, de près une litière de feuilles et d'aiguilles
        a = mix(a, mix(mix(vec3(0.085, 0.062, 0.040), vec3(0.120, 0.082, 0.048), ma.b / max(foret, 0.01)), mix(sapin(0.5), hetreAu(0.5), ma.b / max(foret, 0.01)), smoothstep(260.0, 700.0, d)) * (1.0 + 0.8 * motif(p, d < 90.0 ? 0.9 : 9.0, px, 3)), foret * (1.0 - 0.6 * FORET));
        briqueRoche(p, d, ma.r, large, n, a, vu);
        vec2 eau = mouille(p, px); a *= mix(1.0, 0.46, eau.x * (1.0 - 0.6 * C.eau.y));
        float glace = eau.y * smoothstep(0.15, 0.75, C.eau.y); if (glace > 0.0) { a = mix(a, vec3(0.50, 0.62, 0.68) * (1.0 + 0.45 * motif(p * vec3(1.0, 1.0, 0.12), 5.0, px, 5)), glace); n = normalize(mix(n, large + 0.35 * vec3(motif(p * vec3(1.0, 1.0, 0.15), 4.0, px, 3), motif(p.yxz * vec3(1.0, 1.0, 0.15) + 9.0, 4.0, px, 3), 0.0), 0.8 * glace)); }
        a *= 1.0 - 0.45 * mb.g * smoothstep(-0.25, 0.25, motif(p + 11.0, 9.0, px, 5)); // lit du gave : graviers mouillés, le filet d'eau vient avec la brique eau
    }
    vec2 nv = neigeAu(p, vec3(n.xy, min(n.z, pose)), large, tard, px) * NEIGE; nv.x *= 1.0 - 0.75 * foret;
    if (nv.x > 0.003)
    {
        float vieux = 1.0 - nv.y; vec3 blanc = mix(vec3(0.84, 0.86, 0.88), vec3(0.50, 0.49, 0.46), vieux * (0.45 + 0.5 * motif(p, 12.0, px, 4)));
        vec3 lisse = normalize(mix(n, large, 0.65) + 0.10 * vec3(motif(p * vec3(1, 0.35, 1), 3.2, px, 3), motif(p.yxz + 7.0, 3.2, px, 3), 0.0));
        a = mix(a, blanc, nv.x); n = normalize(mix(n, lisse, nv.x)); vu = mix(vu, 1.0, nv.x);
    }
    float autour = mix(0.24, 0.62, smoothstep(60.0, 100.0, C.saison.x) * (1.0 - smoothstep(170.0, 250.0, C.saison.x)) * NEIGE);
    vec3 amb = ambiante(p.xy, n, autour); // une paroi vraie n'est pas lisse : ses ressauts, plus fins que le relevé, déchirent le bord de l'ombre
    float rude = P.d.y > 0.5 ? 0.0 : smoothstep(0.80, 0.45, pose) * ROCHE; float dir = max(dot(n, C.lumiere.xyz), 0.0) * jourFlou(p.xy, 0.02 + rude * (6.0 * motif(p * vec3(1.0, 1.0, 1.6) + 83.0, 14.0, px, 5) + 0.6), 2.4 * rude);
    vec3 L = a / PI * (C.direct.rgb * dir * mix(1.0, vu, 0.6) + amb * vu * max(0.75 + 0.25 * dot(n, large) + 0.9 * (n.z - large.z), 0.35));
    vec3 T, S; air(vQ, fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715)))), 10, T, S);
    couleur = vec4((L * T + S) * C.lumiere.w, 1.0);
}
