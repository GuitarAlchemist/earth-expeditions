import commun;
import bruit;
// État de la saison en un point. Calendriers supposés ; les lieux viennent des cartes : altitude, pente, exposition,
// neige encore là le 24 juin 2023 (Sentinel-2) et sur la photo aérienne d'été (IGN).
// Rend la part couverte de neige, et sa fraîcheur dans y.
float2 neigeAu(float3 p, float3 n, float3 large, float tardive, float px)
{
    float j = C.saison.x, nord = large.y / max(length(large.xy), 0.15), plat = large.z, z = p.z + 90.0 * motif(p, 420.0, px, 3) + 45.0 * motif(p + 9.0, 38.0, px, 3);
    // premiers et derniers jours de neige, en jours depuis le 1er octobre
    float debut = lerp(75.0, 20.0, smoothstep(1350.0, 3000.0, z)) - 8.0 * nord, fin = lerp(176.0, 292.0, smoothstep(1350.0, 3050.0, z)) + 17.0 * nord * (1.0 - 0.4 * plat);
    fin = lerp(fin, max(fin, 292.0), smoothstep(0.15, 0.6, tardive)); fin = lerp(fin, 400.0, smoothstep(0.72, 0.95, tardive));
    float a = smoothstep(-6.0, 7.0, j - debut) * (1.0 - smoothstep(-9.0, 9.0, j - fin)); if (j < 60.0) a = max(a, smoothstep(0.72, 0.95, tardive));
    // la neige ne tient pas sur la paroi raide : elle se pose sur les vires
    float tient = smoothstep(0.50, 0.72, n.z + 0.10 * motif(p + 31.0, 7.0, px, 3)), givre = 0.35 * smoothstep(0.30, 0.55, n.z) * smoothstep(90.0, 115.0, j) * (1.0 - smoothstep(150.0, 175.0, j));
    float f = smoothstep(0.0, 25.0, j - debut) * (1.0 - smoothstep(-45.0, 0.0, j - fin));
    return float2(a * max(tient, givre), f);
}
float3 herbeAu(float vert, float3 p, float px)
{
    float v = clamp(C.saison.w + 0.35 * motif(p + 57.0, 60.0, px, 4), 0.0, 1.0);
    float3 sec = float3(0.205, 0.155, 0.078), frais = float3(0.046, 0.068, 0.019);
    return lerp(float3(0.185, 0.165, 0.130), lerp(sec, frais, v), smoothstep(0.1, 0.75, vert)) * (1.0 + 0.45 * motif(p, 0.8, px, 4) + 0.28 * motif(p + 21.0, 11.0, px, 3));
}
// Hêtres : bourgeons, vert d'été, cuivre, puis branches nues. h : hasard de l'arbre, 0 à 1.
float3 hetreAu(float h)
{
    float f = C.saison.y, a = clamp(C.saison.z * 1.35 - 0.35 * h, 0.0, 1.0);
    float3 vert = lerp(float3(0.080, 0.118, 0.018), float3(0.029, 0.050, 0.0070), smoothstep(230.0, 262.0, C.saison.x)), or = lerp(float3(0.235, 0.105, 0.022), float3(0.150, 0.050, 0.016), h);
    return lerp(float3(0.088, 0.076, 0.066), lerp(vert, or, a), clamp(f * 1.3 - 0.3 * h, 0.0, 1.0));
}
float3 sapin(float h) { return lerp(float3(0.0080, 0.0145, 0.0052), float3(0.016, 0.026, 0.0075), h); }
