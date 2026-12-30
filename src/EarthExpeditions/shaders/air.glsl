// Air clair de la Terre : Rayleigh et Mie, marché jusqu'au point, avec l'ombre des montagnes. BRUME ajoute une brume de fond de vallée, supposée.
const vec3 bR = vec3(5.8e-6, 13.56e-6, 33.1e-6);
float pR(float c) { return 3.0 / (16.0 * PI) * (1.0 + c * c); }
float pM(float c) { const float g = 0.78; return 3.0 / (8.0 * PI) * (1.0 - g * g) * (1.0 + c * c) / ((2.0 + g * g) * pow(1.0 + g * g - 2.0 * g * c, 1.5)); }
float grainEcran() { return fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(0.06711056, 0.00583715)))); }
vec3 dansLAir(vec3 L, vec3 q)
{
    float D = length(q), c = dot(q / D, C.lumiere.xyz), g = grainEcran(); vec3 T = vec3(1.0), S = vec3(0.0); const int n = 10;
    float fr = pR(c), fm = pM(c), avant = 0.0;
    for (int i = 0; i < n; i++)
    {
        // pas plus courts près de l'œil
        float b = float(i + 1) / float(n); b *= b; float dt = (b - avant) * D; vec3 p = C.oeil.xyz + q * mix(avant, b, g); avant = b;
        float h = max(p.z, 0.0), r = exp(-h / 8000.0), m = exp(-h / 1300.0) * C.direct.w, sol = p.z - solA(p.xy), s = jour(p.xy, sol);
        float v = BRUME * C.eau.w * 5.5e-4 * exp(-max(p.z - 1450.0, 0.0) / 85.0) * exp(-max(sol, 0.0) / 120.0);
        vec3 k = bR * r, e = k + m * 1.1 + v, pas = exp(-e * dt);
        vec3 j = (k * fr + m * fm + v * mix(0.0796, fm, 0.35)) * C.direct.rgb * s + (k + m + v) * C.ciel[0].rgb * 0.8;
        S += T * j * (1.0 - pas) / max(e, vec3(1e-9)); T *= pas;
    }
    return mix(L, L * T + S, AIR);
}
