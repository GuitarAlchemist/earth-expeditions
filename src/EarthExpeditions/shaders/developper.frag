#version 450
// De la lumière à l'écran : un halo mesuré autour de ce qui éblouit, puis une courbe douce. L'écran fait l'encodage sRGB.
layout(location=0) in vec2 u;
layout(location=0) out vec4 couleur;
layout(set=0,binding=0) uniform sampler2D tLumiere;
layout(push_constant) uniform Reglage { vec4 r, blanc; } P;   // nuit 0..1, halo, fondu, contraste ; balance des blancs
vec3 courbe(vec3 x) { x = max(x, vec3(0.0)); return clamp((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0); }
void main()
{
    vec2 px = 1.0 / vec2(textureSize(tLumiere, 0)); vec3 L = min(textureLod(tLumiere, u, 0.0).rgb, vec3(64.0)), h = vec3(0.0); float w = 0.0;
    for (int i = 0; i < 16; i++) { float a = float(i) * 2.39996, r = 3.0 + 1.9 * float(i), k = exp(-float(i) * 0.12); vec3 c = min(textureLod(tLumiere, u + px * r * vec2(cos(a), sin(a)), 0.0).rgb, vec3(24.0)); h += k * max(c - 1.0, 0.0); w += k; }
    L += P.r.y * h / w;
    // comme un appareil : blancs réglés sur la lumière du moment, ombres un peu plus denses que la mesure
    L *= P.blanc.rgb; float y = max(dot(L, vec3(0.2126, 0.7152, 0.0722)), 1e-6); L *= pow(y / 0.75, y < 0.75 ? P.r.w - 1.0 : 0.0);
    // de nuit, l'œil perd les couleurs et voit bleuté
    float g = dot(L, vec3(0.2126, 0.7152, 0.0722)); L = mix(L, g * vec3(0.72, 0.92, 1.25), 0.55 * P.r.x);
    couleur = vec4(courbe(L) * P.r.z, 1.0);
}
