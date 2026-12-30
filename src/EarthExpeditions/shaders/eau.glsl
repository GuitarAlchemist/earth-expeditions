// BRIQUE earth-water@1. Liste des chutes : E.e[0] nombres ; [1] emprise ; puis deux vec4 par chute ; les passages ; les embruns ; les trajectoires.
layout(set=0,binding=15,std430) readonly buffer Eaux { vec4 e[]; } E;
// Part de l'eau de juin : la chute reste blanche avec peu d'eau, elle s'amincit surtout.
float debit() { return C.eau.x; }
// Roche mouillée autour des chutes (x), et place où la glace tient l'hiver (y).
vec2 mouille(vec3 p, float px)
{
    if (EAU <= 0.0 || p.x < E.e[1].x || p.y < E.e[1].y || p.x > E.e[1].z || p.y > E.e[1].w) return vec2(0.0);
    vec2 r = vec2(0.0); float b = motif(vec3(p.xy, p.z * 0.25), 16.0, px, 5);
    for (int f = 0; f < int(E.e[0].x); f++)
    {
        vec4 g = E.e[3 + 2 * f]; float part = sqrt(E.e[2 + 2 * f].w); vec3 haut = E.e[int(g.x)].xyz;
        for (int i = int(g.x); i + 1 < int(g.x + g.y); i++)
        {
            vec3 a = E.e[i].xyz, s = E.e[i + 1].xyz - a, q = p - a; float t = clamp(dot(q, s) / dot(s, s), 0.0, 1.0), d = length(q - s * t), chute = haut.z - (a.z + s.z * t), l = (4.0 + 0.055 * chute) * (0.35 + 0.65 * part) + 3.0;
            r = max(r, vec2(1.0 - smoothstep(0.35, 1.6, d / l - 0.8 * b), (1.0 - smoothstep(0.5, 1.15, d / (l * 0.62) - 0.7 * b)) * mix(0.55, 1.0, part)));
        }
    }
    return r * EAU;
}
