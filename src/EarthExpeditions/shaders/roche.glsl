// BRIQUE earth-rock@1 : parois calcaires en bancs.
// Mesuré : la forme de la paroi et ses grandes vires, à 1 m. Lu sur une photo libre : bancs fins, presque plats, d'épaisseur
// inégale, joints verticaux, coulures sombres. Inventé : la place de chaque banc, de chaque joint et de chaque coulure.
// Aucune hauteur n'est déplacée : seuls changent la teinte, la normale et la part de ciel vue.
struct Banc { float ton, saillie, pente; };   // ton du banc -1..1 ; saillie 0..1 ; dérivée de la saillie par mètre de hauteur
// Une pile de bancs d'épaisseur moyenne e, à la cote s. px : mètres par pixel le long de la paroi.
Banc pile(float s, float e, int g, float px, float joint)
{
    float k = floor(s / e), a = 0.0, b = 0.0, n = 0.0;
    float bas = k + 0.42 * (hasard(ivec3(int(k), g, 5)) - 0.5), haut = k + 1.0 + 0.42 * (hasard(ivec3(int(k) + 1, g, 5)) - 0.5);
    float f = s / e; if (f < bas) { haut = bas; k -= 1.0; bas = k + 0.42 * (hasard(ivec3(int(k), g, 5)) - 0.5); } else if (f > haut) { bas = haut; k += 1.0; haut = k + 1.0 + 0.42 * (hasard(ivec3(int(k) + 1, g, 5)) - 0.5); }
    float t = (f - bas) / max(haut - bas, 0.1), l = clamp(px / e, 0.04, 0.6);
    // le banc avance, son pied est creusé, son dos est arrondi
    float r = smoothstep(0.0, 0.16 + l, t), q = 1.0 - smoothstep(0.80 - 0.4 * l, 1.0, t);
    Banc o; o.ton = hasard(ivec3(int(k), g, 11)) * 2.0 - 1.0; float dur = 0.35 + 0.65 * hasard(ivec3(int(k), g, 17));
    o.saillie = dur * r * q; o.pente = dur * ((r < 1.0 && r > 0.0 ? 1.0 / (0.16 + l) : 0.0) * q - (q < 1.0 && q > 0.0 ? 1.0 / (0.2 + 0.4 * l) : 0.0) * r) / max(e * (haut - bas), 0.05);
    return o;
}
// L'eau suinte des vires : une coulure part d'une rupture de pente au-dessus, mince, de longueur inégale, puis s'efface.
float coulures(vec3 p, vec3 large, float px)
{
    float h = length(large.xy); if (h < 0.35) return 0.0; vec2 amont = -large.xy / h, trav = vec2(-amont.y, amont.x); float par = large.z / h, x = dot(p.xy, trav), r = 0.0;
    float la = 1.0 + 0.6 * motif(vec3(x, p.z * 0.02, 5.0), 60.0, px, 2);
    for (int i = 0; i < 3; i++)
    {
        float chute = i == 0 ? 9.0 : i == 1 ? 24.0 : 52.0; vec2 q = p.xy + amont * (chute * par + 2.0); vec2 m = textureLod(tNormale, uvPres(q), 1.5).rg; float vire = smoothstep(0.55, 0.85, sqrt(max(1.0 - dot(m, m), 0.0)));
        // chaque coulure a sa source et sa longueur
        float k = floor((x + 3.0 * bruit(vec3(p.z * 0.03, x * 0.05, 8.0))) / (3.1 * la)), l = 12.0 + 70.0 * pow(hasard(ivec3(int(k), i, 3)), 2.5); r = max(r, vire * (1.0 - smoothstep(0.4, 1.0, chute / l)) * step(0.72, hasard(ivec3(int(k), i, 9))) * (0.35 + 0.65 * hasard(ivec3(int(k), i, 15))));
    }
    float f = motif(vec3(x + 0.35 * bruit(vec3(p.z * 0.11, x * 0.2, 1.0)), p.z * 0.03, 2.0), 1.9, px, 3); return r * smoothstep(-0.05, 0.40, f) * smoothstep(0.62, 0.30, large.z);
}
void briqueRoche(vec3 p, float d, float roche, vec3 large, inout vec3 n, inout vec3 a, inout float ciel)
{
    float part = roche * ROCHE; if (roche > 0.01) a = mix(a, vec3(0.205, 0.197, 0.185), roche); if (part < 0.01) return;
    float px = max(d * C.oeil.w, 0.02);
    // cote dans la pile : la pente générale, des plis amples, de petites failles qui décalent les bancs, puis un tremblé
    vec2 bloc = p.xy / 130.0 + 0.45 * vec2(motif(p, 210.0, px, 2), motif(p.yxz + 3.0, 210.0, px, 2)); ivec2 kb = ivec2(floor(bloc)); vec2 fb = smoothstep(0.46, 0.54, fract(bloc));
    float faille = mix(mix(hasard(ivec3(kb, 1)), hasard(ivec3(kb + ivec2(1, 0), 1)), fb.x), mix(hasard(ivec3(kb + ivec2(0, 1), 1)), hasard(ivec3(kb + ivec2(1, 1), 1)), fb.x), fb.y) - 0.5;
    float plis = motif(vec3(p.xy, p.z * 1.3) + 40.0, 620.0, px, 2), s = p.z + 0.035 * p.x - 0.05 * p.y + 95.0 * plis + 15.0 * faille + 5.0 * motif(p + 71.0, 90.0, px, 3) + 0.5 * motif(p * vec3(1, 1, 0.3), 9.0, px, 2);
    const float E[4] = float[4](17.0, 5.2, 1.7, 0.55);
    const float T[4] = float[4](0.16, 0.20, 0.22, 0.18), R[4] = float[4](1.5, 0.65, 0.26, 0.09);
    // les grands ensembles sont tantôt massifs, tantôt feuilletés
    float feuille = smoothstep(-0.35, 0.35, bruit(vec3(3.7, 1.3, s / 31.0)) + 0.35 * motif(p, 160.0, px, 2));
    vec3 h = vec3(n.xy, 0.0); h /= max(length(h), 1e-3); float ton = 0.0, creux = 0.0, tire = 0.0;
    for (int i = 0; i < 4; i++)
    {
        float vu = 1.0 - smoothstep(0.35, 0.95, px / E[i]), poids = i < 2 ? mix(1.0, 0.7, feuille) : mix(0.25, 1.0, feuille);
        if (vu <= 0.0) { creux += poids * T[i] * 0.42; continue; }
        // les bancs s'interrompent : joints et blocs tombés
        float le = E[i] * 3.5, trou = smoothstep(0.10, 0.38, motif(vec3(p.xy, floor(s / E[i]) * 3.1), le, px, 2));
        Banc b = pile(s, E[i], i * 7 + 3, px, 0.0); ton += vu * poids * T[i] * b.ton * 1.7; b.saillie *= 1.0 - 0.6 * trou;
        creux += poids * T[i] * mix(0.42, 1.0 - b.saillie, vu); tire += vu * poids * R[i] * b.pente * (1.0 - trou);
    }
    float raide = smoothstep(0.80, 0.35, n.z);
    vec3 m = normalize(n + vec3(0, 0, -1.0) * clamp(tire, -1.6, 1.6) * 0.55 * raide);
    // joints verticaux et pans : la paroi se tourne un peu, bloc par bloc
    vec3 v = vec3(motif(p * vec3(1, 1, 0.55), 11.0, px, 4), motif(p.yxz * vec3(1, 1, 0.55) + 37.0, 11.0, px, 4), 0.7 * motif(p + 13.0, 5.0, px, 3));
    m = normalize(m + v * (0.50 + 0.3 * raide));
    float fente = smoothstep(0.52, 0.88, 1.0 - abs(motif(p * vec3(1, 1, 0.16) + 9.0, 34.0, px, 4)) * 5.0) * raide;
    // teinte de la roche seule : gris calcaire, bancs clairs, bancs sombres, ocres rares ; coulures d'eau
    float grand = motif(p * vec3(1, 1, 1.6) + 5.0, 240.0, px, 3), grain = motif(p, 3.0, px, 4);
    // écarts de teinte relevés sur l'orthophoto IGN d'été, rapportés à la neige : rouge sur vert de 0,94 à 1,18, bleu sur vert de 1,02 à 0,80, le plus ocre entre 2 100 et 2 500 m
    float ocre = smoothstep(2030.0, 2180.0, p.z + 40.0 * grand) * (1.0 - smoothstep(2450.0, 2620.0, p.z + 40.0 * grand)), bande = bruit(vec3(9.1, 4.7, s / 13.0)) + 0.6 * bruit(vec3(2.1, 8.7, s / 4.1)) + 0.7 * motif(p + 29.0, 85.0, px, 3);
    vec3 pierre = mix(vec3(0.196, 0.186, 0.172), vec3(0.272, 0.250, 0.212), smoothstep(-0.25, 0.45, ton + 0.5 * grand));
    pierre = mix(pierre, vec3(0.262, 0.212, 0.148), smoothstep(-0.05, 0.60, bande + 0.45 * ocre - 0.15) * mix(0.55, 0.9, ocre));
    pierre = mix(pierre, vec3(0.118, 0.119, 0.121), smoothstep(0.02, -0.42, ton + 0.35 * grand));
    pierre = mix(pierre, vec3(0.31, 0.205, 0.112), 0.75 * smoothstep(0.26, 0.50, motif(p * vec3(1, 1, 0.5) + 151.0, 46.0, px, 3)) * raide);
    float coule = coulures(p, large, px);
    pierre *= mix(0.50, 1.0, smoothstep(1935.0, 2010.0, p.z + 20.0 * motif(p + 2.0, 120.0, px, 2))); // lu sur la photo : la muraille du bas est plus sombre que les étages du haut
    pierre *= mix(1.0, 0.80, coule); pierre *= 1.0 + 0.7 * grain;
    float vide = clamp(1.0 - 1.35 * creux - 0.35 * fente, 0.16, 1.0);
    a = mix(a, pierre * mix(1.0, 0.75, fente), part * mix(0.55, 1.0, raide)); n = normalize(mix(n, m, part)); ciel *= mix(1.0, vide, part);
}
