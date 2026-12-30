#version 450
layout(location=0) in vec3 vL; layout(location=1) in vec2 vU; layout(location=2) flat in vec4 vG;
layout(location=0) out vec4 couleur;
float h2(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
// Un rameau dessiné dans son rectangle. Feuillu : des feuilles pointues, une à gauche, une à droite. Conifère : un axe, des rameaux de côté, des aiguilles.
void main()
{
    vec2 u = vec2(vU.x, vU.y * 0.62); vec2 g = fwidth(u); float px = max(max(g.x, g.y), 1e-4), a = 0.0, ton = 1.0, y = u.y - 0.05 * sin(2.6 * u.x + 6.28 * vG.x);
    if (vG.y > 0.5)
    {
        for (int c = 0; c < 2; c++)
        {
            float cote = c == 0 ? 1.0 : -1.0, pas = 0.36, k0 = floor((u.x + 1.0 - 0.5 * float(c) * pas) / pas);
            for (int j = -1; j <= 0; j++)
            {
                float k = k0 + float(j); if (k < 0.0 || k > 4.0) continue; float r = h2(vec2(k * 2.0 + float(c), vG.z)), r2 = h2(vec2(k * 2.0 + float(c) + 17.0, vG.z)); if (r < 0.16) continue;
                float an = 0.70 + 0.9 * (r2 - 0.5), le = 0.44 + 0.30 * r; vec2 dir = vec2(cos(an), sin(an) * cote), q = vec2(u.x, y) - vec2(-1.0 + (k + 0.5 * float(c)) * pas, 0.0); float t = dot(q, dir) / le, s = (q.x * -dir.y + q.y * dir.x) / le; if (t < 0.0 || t > 1.0) continue;
                float bord = 0.27 * sin(3.1416 * pow(t, 0.78)) * (1.0 - 0.35 * t), e = clamp((bord - abs(s)) * le / px + 0.5, 0.0, 1.0); if (e > a) { a = e; ton = (0.66 + 0.62 * r2) * (s > 0.0 ? 1.10 : 0.90) * (1.0 + 0.25 * smoothstep(0.03, 0.0, abs(s))); }
            }
        }
        float tige = clamp((0.012 - abs(y)) / px + 0.5, 0.0, 1.0) * step(u.x, 0.55); if (tige > a) { a = tige; ton = 0.55; }
        a = mix(a, 0.52 * smoothstep(1.0, 0.7, length(vU)), smoothstep(0.05, 0.22, px)); ton = mix(ton, 1.0, smoothstep(0.05, 0.22, px));
    }
    else
    {
        // les rameaux de côté partent en épi ; le brin s'amincit vers le bout
        float v = abs(y), large = 0.60 * (0.35 + 0.65 * smoothstep(1.0, -0.5, u.x)) * smoothstep(-1.02, -0.8, u.x), pas = 0.27, z = u.x - v * 0.85 + (y > 0.0 ? 0.13 : 0.0), k = floor(z / pas), r = h2(vec2(k + (y > 0.0 ? 40.0 : 0.0), vG.z));
        float dq = abs(fract(z / pas) - 0.5) * pas * 0.76, brosse = 0.070 * (1.0 - 0.5 * v / max(large, 0.01)); if (v > large * (0.75 + 0.35 * r)) dq = 9.0; float axe = v < 0.075 ? v : 9.0; float dd = min(dq, axe);
        float aig = 0.5 + 0.5 * sin((dq < axe ? z * 0.5 + v * 2.2 : u.x + v * 1.4) * 95.0); float fin = smoothstep(0.012, 0.045, px); float e = clamp((brosse - dd) / px + 0.5, 0.0, 1.0);
        a = e * mix(smoothstep(0.25, 0.60, aig + smoothstep(0.03, 0.0, dd)), 0.72, fin); ton = mix(0.70, 1.20, smoothstep(0.0, 0.06, dd)) * (0.75 + 0.5 * r); if (dd < 0.010) ton = 0.55;
        a = mix(a, 0.42 * smoothstep(1.0, 0.6, length(vU)), smoothstep(0.08, 0.25, px)); ton = mix(ton, 1.0, smoothstep(0.08, 0.25, px));
    }
    int m = 0; for (int i = 0; i < 8; i++) if (a > (a >= 0.99 ? 0.5 : h2(gl_FragCoord.xy + vec2(vG.z * 7.13 + float(i) * 41.7, vG.x * 911.0 + float(i) * 17.3)))) m |= 1 << i;
    if (m == 0) discard; gl_SampleMask[0] = m; couleur = vec4(vL * ton, 1.0);
}
