#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
layout(location=0) out vec3 vD;
void main()
{
    vec2 c = vec2(float((gl_VertexIndex << 1) & 2), float(gl_VertexIndex & 2)) * 2.0 - 1.0;
    vD = C.avant.xyz + C.droite.xyz * (c.x / C.droite.w) - C.haut.xyz * (c.y / C.haut.w); gl_Position = vec4(c, 0.0, 1.0);
}
