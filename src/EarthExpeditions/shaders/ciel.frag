#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
layout(location=0) in vec3 vD;
layout(location=0) out vec4 couleur;
void main()
{
    vec3 d = normalize(vD), L = cielVers(d);
    // disque du soleil, assombri au bord, et de la lune avec sa phase
    float s = acos(clamp(dot(d, C.soleil.xyz), -1.0, 1.0)), r = 0.00465, f = max(C.oeil.w, 1e-4);
    L += C.direct.rgb * (dot(C.soleil.xyz, C.lumiere.xyz) > 0.999 ? 1.0 : 0.0) * 1.2e4 * (1.0 - smoothstep(r - f, r + f, s)) * (1.0 - 0.6 * (1.0 - sqrt(max(1.0 - s * s / (r * r), 0.0))));
    float m = acos(clamp(dot(d, C.lune.xyz), -1.0, 1.0)), q = 0.00452; if (m < q + f && C.lune.z > -0.01)
    {
        vec3 x = normalize(cross(C.lune.xyz, vec3(0, 0, 1))), y = cross(x, C.lune.xyz); vec2 e = vec2(dot(d, x), dot(d, y)) / q; vec3 nn = x * e.x + y * e.y - C.lune.xyz * sqrt(max(1.0 - dot(e, e), 0.0));
        L += vec3(1.0, 0.96, 0.88) * (0.10 * smoothstep(0.0, 0.08, dot(nn, C.soleil.xyz)) * (1.0 + 0.3 * bruit(nn * 2.6))) * 0.31 * (1.0 - smoothstep(q - f, q + f, m)) * 0.8;
    }
    couleur = vec4(L * C.lumiere.w, 1.0);
}
