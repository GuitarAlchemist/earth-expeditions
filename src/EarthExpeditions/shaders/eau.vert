#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
#include "air.glsl"
#include "eau.glsl"
// Paquets d'eau le long de trajectoires calculées sur le relief, puis embruns. Une touffe de paquets part ensemble de la lèvre et s'étire en tombant.
layout(push_constant) uniform Lot { ivec4 c; vec4 d; } P;   // chute, ou -1 : embruns
layout(location=0) out vec2 vU; layout(location=1) out vec3 vL; layout(location=2) flat out vec4 vG;
const int TOUFFE = 26;
void rien() { gl_Position = vec4(2.0, 2.0, 2.0, 1.0); vU = vec2(0.0); vL = vec3(0.0); vG = vec4(0.0); }
vec3 gausse(ivec3 i) { return vec3(hasard(i) + hasard(i + 101) - 1.0, hasard(i + 211) + hasard(i + 307) - 1.0, hasard(i + 401) + hasard(i + 503) - 1.0) * 1.2; }
void main()
{
    int i = gl_VertexIndex / 6, s = gl_VertexIndex % 6; vec2 e = vec2(s == 1 || s == 4 || s == 5 ? 1.0 : -1.0, s == 2 || s == 3 || s == 5 ? 1.0 : -1.0);
    vec3 p, v; float r, a, blanc, h = hasard(ivec3(i, P.c.x, 5)), grain; float eau = debit();
    if (P.c.x >= 0)
    {
        vec4 t = E.e[2 + 2 * P.c.x], g = E.e[3 + 2 * P.c.x]; float dt = E.e[0].w, T = g.w; int k = i / TOUFFE; vec3 levre = E.e[int(g.x)].xyz;
        float x = hasard(ivec3(k, P.c.x, 1)) + C.taille.z / T; int tour = int(floor(x)); ivec3 q = ivec3(k, P.c.x, tour);
        float age = fract(x) * T - 0.9 * h * h; int l = int(hasard(q + 17) * t.y); if (age < 0.0) { rien(); return; }
        float u = age / dt; int j = min(int(u), int(t.z) - 2); vec4 A = E.e[int(t.x) + l * int(t.z) + j], B = E.e[int(t.x) + l * int(t.z) + j + 1]; if (A.w < 0.0 || B.w < 0.0) { rien(); return; }
        p = mix(A.xyz, B.xyz, u - float(j)); v = (B.xyz - A.xyz) / dt; float chute = max(levre.z - p.z, 0.0), contact = mix(A.w, B.w, u - float(j)), voile = step(0.80, hasard(ivec3(i, 3, tour)));
        // la touffe se défait dans l'air : plus large en bas, un cinquième des paquets part en voile
        float large = (g.z * 0.7 + 0.024 * min(chute, 180.0)) * mix(1.0, 0.55, contact) * mix(1.0, 2.6, voile) * sqrt(t.w); p += gausse(ivec3(i, 7, tour)) * large + vec3(0.0, 0.0, -1.5 * h);
        p.z = max(p.z, solA(p.xy) + 0.15);
        r = mix(0.45, 1.25, smoothstep(0.0, 160.0, chute)) * (0.6 + 0.8 * h) * mix(1.0, 1.9, voile) * mix(1.0, 0.75, contact) * mix(0.7, 1.0, t.w); a = mix(0.40, 0.17, smoothstep(0.0, 170.0, chute)) * mix(1.0, 0.34, voile) * (0.25 + 1.5 * pow(hasard(q + 23), 1.6)); grain = 1.0 - voile;
        // moins d'eau : moins de paquets, à peine plus clairs
        if (hasard(ivec3(k, 9, tour)) > pow(eau, 0.62)) { rien(); return; }
        blanc = 0.80;
    }
    else
    {
        int n = int(E.e[0].z), f = i % n; vec4 m = E.e[2 + 2 * int(E.e[0].x) + int(E.e[0].y) + f]; float T = 11.0, x = hasard(ivec3(i, 2, 1)) + C.taille.z / T; int tour = int(floor(x)); float age = fract(x); vec3 g = gausse(ivec3(i, 31, tour));
        p = m.xyz + g * vec3(7.0, 7.0, 5.0) * m.w + vec3(4.0, 5.0, 3.5) * age * (0.6 + h) * m.w * 2.2; p.z = max(p.z, solA(p.xy) + 0.8); v = vec3(0.0, 0.0, -1.0);
        r = (2.5 + 9.0 * age) * (0.7 + 0.6 * h) * (0.35 + 0.65 * m.w); a = 0.075 * m.w * pow(eau, 0.8) * smoothstep(0.0, 0.12, age) * (1.0 - age) * (1.0 - 0.6 * C.eau.y); blanc = 0.85; grain = 0.0;
    }
    vec3 q = p - C.oeil.xyz; float d = length(q), px = d * C.oeil.w; float gros = max(r, 0.62 * px); a *= EAU * (r / gros);
    // couché le long du mouvement vu, étiré par la vitesse
    vec2 w = vec2(dot(v, C.droite.xyz), dot(v, C.haut.xyz)); float vite = length(w); w = vite > 0.1 ? w / vite : vec2(0.0, -1.0); vec3 y = C.droite.xyz * w.x + C.haut.xyz * w.y, X = C.droite.xyz * w.y - C.haut.xyz * w.x; float longueur = gros + (grain > 0.5 ? 0.085 : 0.03) * vite;
    vec3 o = q + X * e.x * gros * 1.7 + y * e.y * longueur * 1.7;
    vec3 vers = -q / d; float dessus = max(p.z - solA(p.xy), 0.0), face = dot(vers, C.lumiere.xyz);
    // une gerbe renvoie presque toute la lumière, de tous côtés ; à contre-jour elle en laisse passer davantage
    vec3 L = blanc / PI * (C.direct.rgb * jour(p.xy, dessus) * (0.62 + 0.30 * face + 0.75 * pow(max(-face, 0.0), 6.0)) + ambiante(p.xy, normalize(vers + vec3(0.0, 0.0, 0.8)), 0.16));
    vec3 T, S; air(q, 0.5, 6, T, S); vL = (L * T + S) * C.lumiere.w; vU = e * 1.7; vG = vec4(a, grain, h * 91.0, longueur / gros); gl_Position = projette(o);
}
