import commun;
import meteo;
import bruit;
// Une tache de forêt : un point laser. Mesuré : sa place. Déduit : sa normale, son espèce, son tronc. Le hasard vient de son numéro.
struct Tache { float3 p, n; uint genre; float h, prof, dessus; float2 tronc; bool attache; };
Tache tache(int i)
{
    uint a = F[i * 3], b = F[i * 3 + 1], c = F[i * 3 + 2]; Tache t; uint2 v = uint2(b >> 18, b >> 25) & 127u;
    t.p = float3(float(a & 65535u) / 65535.0 * 5000.0 - DEMI, DEMI - float(a >> 16) / 65535.0 * 5000.0, 1300.0 + float(b & 65535u) / 65535.0 * 2100.0);
    t.genre = (b >> 16) & 3u; t.h = hasard(int3(i, 11, 3)); t.prof = float((c >> 16) & 255u) / 12.0; t.dessus = float(c >> 24) / 5.0; t.attache = v.x < 127u; t.tronc = t.p.xy + (float2(v) - 63.0) / 8.0;
    t.n = float3(float(c & 255u) - 128.0, float((c >> 8) & 255u) - 128.0, 0.0) / 127.0; t.n.z = sqrt(max(1.0 - dot(t.n.xy, t.n.xy), 0.04)); return t;
}
// Près de l'œil, une tache devient de vraies feuilles : vrai si c'est le cas pour elle. Le passage est tiré au sort, tache par tache.
// The shared measured trunk anchor avoids branch/splat/leaf divergence on a slope.
float3 racine(Tache k) { return k.attache ? float3(k.tronc, solA(k.tronc)) : float3(k.p.xy, k.p.z - k.dessus); }
float2 poussee(Tache k) { float3 a = racine(k); return flexion(a.xy, k.p.z - a.z, C.taille.z); }
bool depres(float d, float h, float rayon) { return d < rayon * (0.84 + 0.16 * h); }
float nudite(uint genre, float arbre) { return genre == 1u ? 1.0 - clamp(C.saison.y * 1.3 - 0.3 * arbre, 0.0, 1.0) : 0.0; }
