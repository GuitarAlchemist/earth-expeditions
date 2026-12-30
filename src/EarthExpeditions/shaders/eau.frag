#version 450
layout(location=0) in vec2 vU; layout(location=1) in vec3 vL; layout(location=2) flat in vec4 vG;   // densité, grain, hasard, allongement
layout(location=0) out vec4 couleur;
float h1(float x) { return fract(sin(x * 12.9898) * 43758.5453); }
float n1(float x) { float i = floor(x), f = x - i; return mix(h1(i), h1(i + 1.0), f * f * (3.0 - 2.0 * f)); }
void main()
{
    float a = vG.x * exp(-1.6 * dot(vU, vU));
    // de près, un paquet se lit comme un faisceau de filets
    float fin = vG.y * clamp(0.35 / max(fwidth(vU.x), 1e-4) - 1.2, 0.0, 1.0); a *= mix(1.0, 0.35 + 1.3 * n1(vU.x * 5.0 + vG.z) * n1(vU.y * 2.2 * vG.w + vG.z * 3.1 + vU.x), fin);
    if (a < 0.002) discard; couleur = vec4(vL * a, a);
}
