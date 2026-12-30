#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
layout(location=0) in vec3 vP; layout(location=1) in vec3 vN; layout(location=2) flat in vec3 vF; layout(location=3) in vec4 vC; layout(location=4) flat in vec4 vS;
layout(location=0) out vec4 couleur;
void main()
{
    // un calcaire cassé : faces planes aux arêtes usées, grain, petites veines claires, base salie
    float d = length(vP - C.oeil.xyz), px = max(d * C.oeil.w, 0.0004), e = vS.z; vec3 q = vP + vS.w;
    vec3 b = vec3(motif(q, 0.9 * e, px, 5), motif(q.yzx + 3.0, 0.9 * e, px, 5), motif(q.zxy + 7.0, 0.9 * e, px, 5)), n = normalize(mix(vF, normalize(vN), 0.38) + 0.75 * b);
    float veine = smoothstep(0.93, 0.99, 1.0 - abs(motif(q * vec3(1.0, 1.0, 2.5), 1.6 * e, px, 3))), sale = 1.0 - smoothstep(0.05, 0.45, vC.w + 0.4 * b.x);
    vec3 a = vC.rgb * (1.0 + 0.9 * motif(q + 11.0, 0.35 * e, px, 4) + 0.35 * b.y); a = mix(a, vec3(0.30, 0.29, 0.27), 0.35 * veine); a = mix(a, a * vec3(0.66, 0.60, 0.52), 0.8 * sale);
    float s = jour(vS.xy, e * vC.w), l = max(dot(n, C.lumiere.xyz), 0.0), creux = clamp(0.8 + 0.7 * b.z, 0.35, 1.1);
    vec3 na = normalize(vec3(n.xy, max(n.z, -0.05)) + vec3(0.0, 0.0, 0.25)); couleur = vec4(a / PI * (C.direct.rgb * s * (l + 0.05 * (1.0 - vC.w)) + ambiante(vS.xy, na, 0.25) * creux * mix(0.45, 1.0, vC.w)) * C.lumiere.w, 1.0);
}
