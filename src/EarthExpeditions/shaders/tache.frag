#version 450
layout(location=0) in vec2 vU; layout(location=1) in vec3 vL; layout(location=2) flat in vec4 vG;   // hasard, densité, numéro, rayon en pixels (négatif : aiguilles)
layout(location=0) out vec4 couleur;
float h2(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
// Transparence sans tri : chaque échantillon du pixel tire au sort s'il garde la tache, différemment pour chaque tache. La profondeur du moteur suffit.
void main()
{
    float a = vG.y * exp(-1.25 * dot(vU, vU)) * 1.5, ton = 1.0, gros = smoothstep(2.2, 7.0, abs(vG.w)); int m = 0;
    if (gros > 0.0)
    {
        // assez près pour voir des feuilles : la tache devient un bouquet, de même densité
        float n = 5.5 + 3.0 * vG.x, an = vG.x * 6.28; vec2 u = mat2(cos(an), sin(an), -sin(an), cos(an)) * vU * n, k = floor(u); float f = 0.0;
        for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
        {
            vec2 c = k + vec2(i, j), g = vec2(h2(c + vG.z), h2(c + vG.z + 91.0)); if (h2(c + vG.z + 37.0) > a * 1.25) continue; float t = 6.28 * h2(c + vG.z + 53.0); vec2 o = mat2(cos(t), sin(t), -sin(t), cos(t)) * (u - c - g); o *= vG.w < 0.0 ? vec2(0.75, 4.5) : vec2(1.15, 2.1);
            float e = 1.0 - smoothstep(0.62, 0.78, length(o)); if (e > f) { f = e; ton = 0.62 + 0.76 * g.x; }
        }
        a = mix(a, f, gros); ton = mix(1.0, ton, gros);
    }
    for (int i = 0; i < 8; i++) if (a > h2(gl_FragCoord.xy + vec2(vG.z * 7.13 + float(i) * 41.7, vG.x * 911.0 + float(i) * 17.3))) m |= 1 << i;
    if (m == 0) discard; gl_SampleMask[0] = m; couleur = vec4(vL * ton, 1.0);
}
