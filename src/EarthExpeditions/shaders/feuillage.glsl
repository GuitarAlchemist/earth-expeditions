// Lumière d'une touffe de feuilles ou d'aiguilles : soleil avec ombre du relief et de la canopée, un peu de lumière au travers,
// ciel moins présent sous la canopée. Tout est calculé une fois par touffe.
vec3 feuillage(vec3 p, vec3 n, vec3 a, float dessus, float prof, float travers)
{
    float l = dot(n, C.lumiere.xyz), s = jour(p.xy, dessus); vec3 v = normalize(C.oeil.xyz - p);
    vec3 dir = C.direct.rgb * s * (max(l * 0.75 + 0.25, 0.0) + travers * max(-l, 0.0) * (0.4 + 0.6 * pow(max(dot(-v, C.lumiere.xyz), 0.0), 2.0)));
    // sous les feuilles, la lumière du ciel baisse sans s'éteindre : elle entre aussi par les côtés, et les feuilles éclairées en renvoient
    return a / PI * (dir * exp(-0.22 * prof) + ambiante(p.xy, n, 0.22) * mix(0.24, 1.0, exp(-0.40 * prof)) * (0.62 + 0.38 * n.z) + C.direct.rgb * 0.035 * max(C.lumiere.z, 0.0));
}
// Neige posée sur le feuillage : supposée, l'hiver seulement, sur le dessus.
float poudre(vec3 p, float dessus, float prof) { float j = C.saison.x; return NEIGE * smoothstep(70.0, 85.0, j) * (1.0 - smoothstep(135.0, 160.0, j)) * exp(-1.1 * prof) * smoothstep(1350.0, 1700.0, p.z) * 0.55; }
