struct Ecran { float4 e; };
[[vk::push_constant]] ConstantBuffer<Ecran> P;
struct Passage
{
    [[vk::location(0)]] float2 u;
    [[vk::location(1)]] float4 t;
    [[vk::location(2)]] nointerpolation int genre;
};
// Lettres, logo et fonds : un rectangle par entrée, en pixels.
struct Case { float4 place, coin, teinte, genre; };
[[vk::binding(0, 0)]] StructuredBuffer<Case> cases;
[[vk::binding(1, 0)]] Sampler2D tLettres;
[[vk::binding(2, 0)]] Sampler2D tLogo;
[shader("vertex")] Passage montre(int sommet : SV_VulkanVertexID, int copie : SV_VulkanInstanceID, out float4 position : SV_Position)
{
    Passage sortie = {};
    Case k = cases[copie]; int s = sommet; float2 v = float2(s == 1 || s == 4 || s == 5 ? 1.0 : 0.0, s == 2 || s == 3 || s == 5 ? 1.0 : 0.0);
    sortie.u = lerp(k.coin.xy, k.coin.zw, v); sortie.t = k.teinte; sortie.genre = int(k.genre.x + 0.5); position = float4((k.place.xy + k.place.zw * v) / P.e.xy * 2.0 - 1.0, 0.0, 1.0);
    return sortie;
}
// genre 0 : lettre ; 1 : logo, sans aucune retouche ; 2 : fond uni ; 3 : tube de la lunette, ouvert au centre
[shader("fragment")] float4 peint(Passage recu) : SV_Target
{
    float2 u = recu.u; float4 t = recu.t; int genre = recu.genre;
    if (genre == 3) { float r = length(u), l = fwidth(r), a = smoothstep(0.92 - l, 0.92 + l, r), bord = smoothstep(0.92, 0.925, r) * (1.0 - smoothstep(0.935, 0.945, r)); return float4(t.rgb + bord * float3(0.05, 0.034, 0.017), 1.0) * a; }
    float4 l = tLogo.Sample(u); float a = t.a * tLettres.Sample(u).a; return genre == 1 ? float4(l.rgb * l.a, l.a) * t.a : genre == 2 ? float4(t.rgb * t.a, t.a) : float4(t.rgb * a, a);
}
