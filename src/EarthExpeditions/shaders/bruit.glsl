// Bruit de valeur entier, sans table : le meme sur toutes les cartes. Rendu entre -1 et 1.
uint brasse(uint x) { x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16; return x; }
float hasard(ivec3 i) { return float(brasse(uint(i.x) * 73856093u ^ brasse(uint(i.y) * 19349663u ^ brasse(uint(i.z) * 83492791u + 77u))) >> 8) / 16777216.0; }
float bruit(vec3 p)
{
    ivec3 i = ivec3(floor(p)); vec3 f = p - floor(p), w = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    vec4 a = vec4(hasard(i), hasard(i + ivec3(1,0,0)), hasard(i + ivec3(0,1,0)), hasard(i + ivec3(1,1,0)));
    vec4 b = vec4(hasard(i + ivec3(0,0,1)), hasard(i + ivec3(1,0,1)), hasard(i + ivec3(0,1,1)), hasard(i + ivec3(1,1,1)));
    a = mix(a, b, w.z); a.xy = mix(a.xz, a.yw, w.x); return mix(a.x, a.y, w.y) * 2.0 - 1.0;
}
// Plusieurs octaves ; celles plus fines que le pixel s'effacent. pas : metres du plus grand motif ; px : metres par pixel.
float motif(vec3 p, float pas, float px, int octaves)
{
    float s = 0.0, a = 0.5; p /= pas; float t = pas;
    for (int k = 0; k < octaves; k++) { float w = 1.0 - smoothstep(0.25, 0.7, px / t); if (w <= 0.0) break; s += a * w * bruit(p); p = vec3(1.62 * p.x - 1.2 * p.y + 3.1, 1.2 * p.x + 1.62 * p.y + 7.7, 2.03 * p.z + 1.7); a *= 0.5; t *= 0.5; }
    return s;
}
