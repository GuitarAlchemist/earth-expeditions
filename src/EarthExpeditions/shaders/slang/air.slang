import commun;
import meteo;
// Air clair de la Terre : Rayleigh et Mie, marché jusqu'au point, avec l'ombre des montagnes. C.brume ajoute une brume de fond de vallée, supposée.
static const float3 bR = float3(7.13e-6, 13.8e-6, 32.9e-6);   // les mêmes que Sky.cs
float pR(float c) { return 3.0 / (16.0 * PI) * (1.0 + c * c); }
float pM(float c) { static const float g = 0.78; return 3.0 / (8.0 * PI) * (1.0 - g * g) * (1.0 + c * c) / ((2.0 + g * g) * pow(1.0 + g * g - 2.0 * g * c, 1.5)); }
// Ce que l'air laisse passer (T) et ce qu'il ajoute (S) jusqu'au point q, depuis l'œil. g : décalage des pas, entre 0 et 1.
void air(float3 q, float g, int n, out float3 T, out float3 S)
{
    float D = length(q), c = dot(q / D, C.lumiere.xyz), fr = pR(c), fm = pM(c), avant = 0.0; T = float3(1.0); S = float3(0.0);
    float cloud = 1.0;
    if (C.dynamique > 0.0 && C.soleil.w > 0.0)
    {
        float3 middle = C.oeil.xyz + q * 0.5;
        cloud = lerp(1.0, nuageOmbre(middle.xy, middle.z, C.soleil.xyz, C.taille.z), C.dynamique);
    }
    for (int i = 0; i < n; i++)
    {
        // pas plus courts près de l'œil
        float b = float(i + 1) / float(n); b *= b; float dt = (b - avant) * D; float3 p = C.oeil.xyz + q * lerp(avant, b, g); avant = b;
        float h = max(p.z, 0.0), r = exp(-h / 8000.0), m = exp(-h / 1300.0) * C.direct.w, sol = p.z - solA(p.xy), s = jourRelief(p.xy, sol, 0.0) * cloud;
        float v = C.brume * C.eau.w * 8.5e-4 * exp(-max(p.z - 1450.0, 0.0) / 85.0) * exp(-max(sol, 0.0) / 120.0);
        // entre les parois, l'air ne reçoit que la part de ciel qu'il voit
        float libre = dedans(p.xy) ? lerp(tCielVu.SampleLevel((float2(p.x + DEMI, DEMI - p.y) / 5.0 + 0.5) / 1001.0, 0.0).x, 1.0, clamp(sol / 700.0, 0.0, 1.0)) : 1.0;
        float3 k = bR * r, e = k + m * 1.1 + v, pas = exp(-e * dt);
        float3 j = (k * fr + m * fm + v * lerp(0.0796, fm, 0.35)) * C.direct.rgb * s + (k + m + v) * C.ciel[0].rgb * 0.8 * libre;
        S += T * j * (1.0 - pas) / max(e, float3(1e-9)); T *= pas;
    }
    T = lerp(float3(1.0), T, C.air); S *= C.air;
}
