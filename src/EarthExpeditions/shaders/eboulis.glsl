// BRIQUE earth-scree@1 : éboulis calcaire. Mesuré : la pente et la place du sol nu. Inventé : chaque pierre.
// Pierres en cellules, à quatre tailles ; celles plus fines que le pixel ne laissent que leur teinte moyenne.
vec4 pierres(vec2 p, float e, int g, out float ton)   // normale xy, creux, bord
{
    vec2 u = p / e, k = floor(u); float d1 = 9.0, d2 = 9.0; vec2 q = vec2(0.0); ivec3 id = ivec3(0);
    for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
    {
        ivec3 c = ivec3(ivec2(k) + ivec2(i, j), g); vec2 o = vec2(i, j) + vec2(hasard(c), hasard(c + ivec3(0, 0, 101))) - (u - k); float a = 0.6 + 0.8 * hasard(c + ivec3(0, 0, 211)), d = length(o * vec2(a, 1.0 / a));
        if (d < d1) { d2 = d1; d1 = d; q = -o; id = c; } else d2 = min(d2, d);
    }
    ton = hasard(id + ivec3(0, 0, 307)); float bord = smoothstep(0.02, 0.28, d2 - d1); vec2 face = vec2(hasard(id + ivec3(0, 0, 401)), hasard(id + ivec3(0, 0, 503))) - 0.5;
    return vec4(q * 0.9 * (1.0 - bord * 0.4) + face * 0.9, 1.0 - bord, 0.0);
}
void briqueEboulis(vec3 p, float d, float part, inout vec3 n, inout vec3 a, inout float ciel)
{
    part *= EBOULIS * smoothstep(0.62, 0.74, n.z); if (part < 0.01) return; float px = max(d * C.oeil.w, 0.004);
    const float E[4] = float[4](2.6, 0.85, 0.28, 0.09); float pente = 1.0 - n.z, grossier = smoothstep(-0.3, 0.4, motif(p + 17.0, 70.0, px, 3)), ton = 0.0, creux = 0.0; vec2 m = vec2(0.0);
    for (int i = 0; i < 4; i++)
    {
        float vu = 1.0 - smoothstep(0.22, 0.6, px / E[i]), w = i == 0 ? 0.55 * grossier : i == 1 ? mix(0.45, 1.0, grossier) : 0.8; creux += (1.0 - vu) * w * 0.22; if (vu <= 0.0) continue;
        float t; vec4 q = pierres(p.xy + 0.3 * E[i] * vec2(bruit(p / E[i] * 0.7), bruit(p.yxz / E[i] * 0.7)), E[i], i * 13 + 1, t); m += q.xy * w * vu * 0.55; ton += (t - 0.5) * w * vu * 0.55; creux += q.z * w * vu * 0.5;
    }
    // couloirs plus clairs, dans le sens de la pente
    vec2 bas = n.xy / max(length(n.xy), 0.05), trav = vec2(-bas.y, bas.x); float coul = motif(vec3(dot(p.xy, trav), dot(p.xy, bas) * 0.09, 3.0), 26.0, px, 4) * smoothstep(0.06, 0.2, pente);
    vec3 b = mix(vec3(0.195, 0.188, 0.176), vec3(0.262, 0.248, 0.224), clamp(0.5 + ton + 0.9 * coul + 0.4 * motif(p, 130.0, px, 3), 0.0, 1.0));
    a = mix(a, b, part); n = normalize(mix(n, normalize(n + vec3(m, 0.0)), part)); ciel *= mix(1.0, clamp(1.0 - 0.6 * creux, 0.25, 1.0), part);
}
