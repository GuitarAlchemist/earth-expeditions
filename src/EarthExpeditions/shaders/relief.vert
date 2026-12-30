#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
// Un carré du relief, sans tampon de sommets : les hauteurs sont lues dans la carte de l'IGN. Le bord descend en jupe.
layout(push_constant) uniform Carre { ivec4 c; vec4 d; } P; // x, y, pas, cases ; jupe, lointain
layout(location=0) out vec3 vQ;
void main()
{
    int n = P.c.w, l = n + 2, k = gl_VertexIndex / 6, s = gl_VertexIndex % 6;
    ivec2 g = ivec2(k % l, k / l) - 1 + ivec2(s == 1 || s == 4 || s == 5 ? 1 : 0, s == 2 || s == 3 || s == 5 ? 1 : 0);
    bool loin = P.d.y > 0.5; ivec2 a = clamp(g, 0, n), p = min(a * P.c.z + P.c.xy, ivec2(loin ? 2000 : 5000));
    float z = loin ? texelFetch(tLoin, p, 0).r : texelFetch(tHauteur, p, 0).r;
    if (a != g) z -= P.d.x;
    vec3 w = loin ? vec3(p.x * 15.0 - 15000.0, 15000.0 - p.y * 15.0, z) : vec3(p.x - DEMI, DEMI - p.y, z);
    vQ = w - C.oeil.xyz; gl_Position = projette(vQ);
}
