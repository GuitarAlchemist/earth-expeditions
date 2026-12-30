import commun;
import saison;
// Lumière d'une touffe de feuilles ou d'aiguilles : soleil avec ombre du relief et de la canopée, un peu de lumière au travers,
// ciel moins présent sous la canopée. "clair" : 0 pour une tache, qui porte toute l'ombre d'un houppier ; 1 pour une branche dessinée, dont les creux se voient déjà. Tout est calculé une fois par touffe.
float3 feuillage(float3 p, float3 n, float3 a, float dessus, float prof, float travers, float clair)
{
    float l = dot(n, C.lumiere.xyz), s = jour(p.xy, dessus); float3 v = normalize(C.oeil.xyz - p);
    float3 dir = C.direct.rgb * s * (max(l * 0.75 + 0.25, 0.0) + clair * travers * 0.35 + travers * max(-l, 0.0) * (0.4 + 0.6 * pow(max(dot(-v, C.lumiere.xyz), 0.0), 2.0)));
    // sous les feuilles, la lumière du ciel baisse sans s'éteindre : elle entre aussi par les côtés, et les feuilles éclairées en renvoient
    return a / PI * (dir * exp(-0.22 * prof) + ambiante(p.xy, n, 0.22) * lerp(lerp(0.15, 0.42, clair), 1.0, exp(-0.40 * prof)) * (0.62 + 0.38 * n.z) + C.direct.rgb * lerp(0.020, 0.060, clair) * max(C.lumiere.z, 0.0));
}
// Neige posée sur le feuillage : supposée, l'hiver seulement, sur le dessus.
float poudre(float3 p, float dessus, float prof) { float j = C.saison.x; return C.neige * smoothstep(70.0, 85.0, j) * (1.0 - smoothstep(135.0, 160.0, j)) * exp(-1.1 * prof) * smoothstep(1350.0, 1700.0, p.z) * 0.55; }
