#version 450
#extension GL_GOOGLE_include_directive : require
#include "commun.glsl"
#include "bruit.glsl"
layout(location=0) in vec3 vP; layout(location=1) in vec3 vL; layout(location=2) in float vA;
layout(location=0) out vec4 couleur;
void main() { float px = length(vP - C.oeil.xyz) * C.oeil.w, b = 0.5 + 0.9 * motif(vP, 1.1, px, 4); if (b > vA) discard; couleur = vec4(vL * (0.75 + 0.6 * (vA - b)), 1.0); }
