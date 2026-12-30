[[vk::binding(0, 0)]] Sampler2D tLumiere;
float2 taille(Sampler2D t) { uint l, h; t.GetDimensions(l, h); return float2(l, h); }
struct Reglage { float4 r, blanc; };
[[vk::push_constant]] ConstantBuffer<Reglage> P;   // nuit 0..1, halo, fondu, contraste ; balance des blancs
struct Passage
{
    [[vk::location(0)]] float2 u;
};
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, out float4 position : SV_Position) { Passage sortie = {}; sortie.u = float2(float((sommet << 1) & 2), float(sommet & 2)); position = float4(sortie.u * 2.0 - 1.0, 0.0, 1.0); return sortie; }
// De la lumière à l'écran : un halo mesuré autour de ce qui éblouit, puis une courbe douce. L'écran fait l'encodage sRGB.
float3 courbe(float3 x) { x = max(x, float3(0.0)); return clamp((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0); }
[shader("fragment")] float4 peint(Passage recu) : SV_Target
{
    float2 px = 1.0 / taille(tLumiere); float3 L = min(tLumiere.SampleLevel(recu.u, 0.0).rgb, float3(64.0)), h = float3(0.0); float w = 0.0;
    for (int i = 0; i < 16; i++) { float a = float(i) * 2.39996, r = 3.0 + 1.9 * float(i), k = exp(-float(i) * 0.12); float3 c = min(tLumiere.SampleLevel(recu.u + px * r * float2(cos(a), sin(a)), 0.0).rgb, float3(24.0)); h += k * max(c - 1.0, 0.0); w += k; }
    L += P.r.y * h / w;
    // comme un appareil : blancs réglés sur la lumière du moment, ombres un peu plus denses que la mesure
    L *= P.blanc.rgb; float y = max(dot(L, float3(0.2126, 0.7152, 0.0722)), 1e-6); L *= pow(y / 0.75, y < 0.75 ? P.r.w - 1.0 : 0.0);
    // de nuit, l'œil perd les couleurs et voit bleuté
    float g = dot(L, float3(0.2126, 0.7152, 0.0722)); L = lerp(L, g * float3(0.72, 0.92, 1.25), 0.55 * P.r.x);
    // un bleu très pur paraît violet à l'écran : on lui rend sa teinte en ôtant du rouge, un peu dans les ombres, davantage dans le ciel. Réglé sur une photo libre du 10 août 2019.
    float pur = L.b / max(L.r, 1e-6); L.r *= 1.0 - (0.12 * smoothstep(1.2, 1.9, pur) * (1.0 - smoothstep(0.25, 0.80, g)) + 0.13 * smoothstep(3.4, 4.6, pur)) * (1.0 - P.r.x);
    // dans l'ombre, la courbe agit sur la clarté : appliquée couleur par couleur, son pied double le bleu. Dans la lumière, couleur par couleur : l'orange y va vers le jaune et la neige vers le blanc.
    float3 teinte = min(L * (courbe(float3(g)).x / max(g, 1e-6)), float3(1.0));
    float vif = (max(L.r, L.g) - L.b) / max(max(L.r, L.g), 1e-6);   // les verts et les ocres n'ont pas ce défaut : ils gardent leur force dans le sombre
    return float4(lerp(teinte, courbe(L), max(smoothstep(0.06, 0.45, g), 0.85 * smoothstep(0.0, 0.30, vif))) * P.r.z, 1.0);
}
