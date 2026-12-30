// Air clair de la Terre : Rayleigh et Mie, marché jusqu'au point, avec l'ombre des montagnes. BRUME ajoute une brume de fond de vallée, supposée.
const vec3 bR = vec3(7.13e-6, 13.8e-6, 32.9e-6);   // les mêmes que Sky.cs
float pR(float c) { return 3.0 / (16.0 * PI) * (1.0 + c * c); }
float pM(float c) { const float g = 0.78; return 3.0 / (8.0 * PI) * (1.0 - g * g) * (1.0 + c * c) / ((2.0 + g * g) * pow(1.0 + g * g - 2.0 * g * c, 1.5)); }
// Ce que l'air laisse passer (T) et ce qu'il ajoute (S) jusqu'au point q, depuis l'œil. g : décalage des pas, entre 0 et 1.
void air(vec3 q, float g, int n, out vec3 T, out vec3 S)
{
    float D = length(q), c = dot(q / D, C.lumiere.xyz), fr = pR(c), fm = pM(c), avant = 0.0; T = vec3(1.0); S = vec3(0.0);
    for (int i = 0; i < n; i++)
    {
        // pas plus courts près de l'œil
        float b = float(i + 1) / float(n); b *= b; float dt = (b - avant) * D; vec3 p = C.oeil.xyz + q * mix(avant, b, g); avant = b;
        float h = max(p.z, 0.0), r = exp(-h / 8000.0), m = exp(-h / 1300.0) * C.direct.w, sol = p.z - solA(p.xy), s = jour(p.xy, sol);
        float v = BRUME * C.eau.w * 8.5e-4 * exp(-max(p.z - 1450.0, 0.0) / 85.0) * exp(-max(sol, 0.0) / 120.0);
        // entre les parois, l'air ne reçoit que la part de ciel qu'il voit
        float libre = dedans(p.xy) ? mix(textureLod(tCielVu, (vec2(p.x + DEMI, DEMI - p.y) / 5.0 + 0.5) / 1001.0, 0.0).x, 1.0, clamp(sol / 700.0, 0.0, 1.0)) : 1.0;
        vec3 k = bR * r, e = k + m * 1.1 + v, pas = exp(-e * dt);
        vec3 j = (k * fr + m * fm + v * mix(0.0796, fm, 0.35)) * C.direct.rgb * s + (k + m + v) * C.ciel[0].rgb * 0.8 * libre;
        S += T * j * (1.0 - pas) / max(e, vec3(1e-9)); T *= pas;
    }
    T = mix(vec3(1.0), T, AIR); S *= AIR;
}
