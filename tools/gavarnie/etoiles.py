"""Étoiles brillantes pour src/EarthExpeditions/shaders/etoiles.glsl. Demande PyEphem (pip install ephem, licence MIT). Aucun téléchargement."""
import math, sys, ephem, ephem.stars as S
d = ephem.Date('2026/7/1'); T = {'O': (.75, .86, 1), 'B': (.78, .88, 1), 'A': (.88, .94, 1), 'F': (1, .98, .94), 'G': (1, .94, .82), 'K': (1, .84, .62), 'M': (1, .72, .48)}
L, vues = [], set()
for s in S.stars.values():
    s.compute(d, epoch=d); k = (round(float(s.g_ra), 4), round(float(s.g_dec), 4))
    if k not in vues: vues.add(k); L.append((float(s.mag), float(s.g_ra), float(s.g_dec), (s._spect or 'A')[0]))
L.sort(); n = len(L)
print(f"// Les étoiles les plus brillantes, au 1er juillet 2026 : places et éclats du catalogue Hipparcos, repris de la bibliothèque PyEphem {ephem.__version__} (licence MIT). Fait par tools/gavarnie/etoiles.py.\nconst int BRILLANTES = {n};\nconst vec4 ETOILE[{n}] = vec4[{n}](")
print(',\n'.join('vec4(%.5f, %.5f, %.5f, %.2f)' % (math.cos(b)*math.cos(a), math.cos(b)*math.sin(a), math.sin(b), m) for m, a, b, _ in L) + ');')
print(f'const vec3 COULEUR_ETOILE[{n}] = vec3[{n}](' + ', '.join('vec3(%g, %g, %g)' % T.get(c, (1, 1, 1)) for *_, c in L) + ');')
