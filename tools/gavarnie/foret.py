"""Forêt en taches : chaque tache est un point laser de végétation du LiDAR HD, à sa place mesurée.
Inventé : la taille de la tache. Déduit : la normale (pente du dessus de la canopée), la profondeur sous la canopée, l'espèce (CoSIA).

  python3 foret.py DOSSIER_DES_CARTES [MAILLE_M]
Écrit foret.bin (12 octets par tache, rangées par carrés de 64 m, puis dans un ordre tiré au sort : en prendre une part suffit de loin)
et foret-carres.bin (début et nombre par carré).
"""
import sys, numpy as np
from numpy.lib.stride_tricks import sliding_window_view as fen
O = sys.argv[1]; M = float(sys.argv[2]) if len(sys.argv) > 2 else 1.1
N = 5001; H = np.fromfile(f'{O}/hauteur.r32f', '<f4').reshape(N, N); K = np.fromfile('data/cosia.u8', 'u1').reshape(2501, 2501)
P = np.fromfile('data-ign/vegetation-points.f32', '<f4').reshape(-1, 4)
def sol(x, y):
    a = np.clip(x + 2500, 0, N - 1.01); b = np.clip(2500 - y, 0, N - 1.01); i = a.astype(int); j = b.astype(int); u = a - i; v = b - j
    return (H[j, i] * (1 - u) + H[j, i + 1] * u) * (1 - v) + (H[j + 1, i] * (1 - u) + H[j + 1, i + 1] * u) * v
P = P[(np.abs(P[:, 0]) < 2495) & (np.abs(P[:, 1]) < 2495)]; x, y, z = P[:, 0], P[:, 1], P[:, 2]; h = z - sol(x, y); k = (h > .4) & (h < 45); x, y, z, h = x[k], y[k], z[k], h[k]; print(len(x), 'points de végétation')
# dessus de la canopée à 1 m, puis lissé
i = np.clip((x + 2500).astype(int), 0, N - 1); j = np.clip((2500 - y).astype(int), 0, N - 1); D = np.zeros((N, N), 'f4'); np.maximum.at(D, (j, i), h)
def glisse(a, r, f): return f(fen(np.pad(a, r, mode='edge'), (2 * r + 1, 2 * r + 1)), axis=(2, 3))
haut = np.maximum.reduce([np.roll(np.roll(D, a, 0), b, 1) for a in (-1, 0, 1) for b in (-1, 0, 1)])
def flou(a, n):
    for _ in range(n): a = (np.roll(a, 1, 0) + 2 * a + np.roll(a, -1, 0)) / 4; a = (np.roll(a, 1, 1) + 2 * a + np.roll(a, -1, 1)) / 4
    return a
S = flou(haut, 2) + H; gy, gx = np.gradient(S); prof = haut[j, i] - h
# ce qui est caché sous la canopée ne se voit pas : gardé en lisière seulement
bord = np.minimum.reduce([np.roll(np.roll(flou(D, 3), a, 0), b, 1) for a in (-4, 0, 4) for b in (-4, 0, 4)])[j, i] < 2
k = (prof < 4.5) | (bord & (prof < 14)); x, y, z, h, prof, i, j = (v[k] for v in (x, y, z, h, prof, i, j)); print(len(x), 'après retrait du dessous')
# près du sol, un point sur sol nu ou en pente raide est plus souvent une pierre qu'un buisson
nz = 1 / np.sqrt(1 + ((H[j, np.minimum(i + 3, N - 1)] - H[j, np.maximum(i - 3, 0)]) / 6) ** 2 + ((H[np.maximum(j - 3, 0), i] - H[np.minimum(j + 3, N - 1), i]) / 6) ** 2); ek = K[np.clip(((2500 - y) / 2 + .5).astype(int), 0, 2500), np.clip(((x + 2500) / 2 + .5).astype(int), 0, 2500)]
k = ~((h < 3) & ((nz < .74) | np.isin(ek, (0, 1, 6, 7)) | (z > 2150))) & ~((h < 1.0) & (ek == 2)); x, y, z, h, prof, i, j = (v[k] for v in (x, y, z, h, prof, i, j))
# un point haut sur une paroi, là où la carte ne voit que de la roche, est une vire ou un surplomb plus souvent qu'un arbre ; et rien ne pousse si haut
A, B = (np.fromfile(f'{O}/masque-{c}.rgba8', 'u1', count=N * N * 4).reshape(N, N, 4) for c in 'ab'); jj, ii = (np.round(np.round(v / 5000 * 65535) / 65535 * 5000).astype(int) for v in (2500 - y, x + 2500))
nu = (A[jj, ii, 0] > 127) & (A[jj, ii, 1] == 0) & (A[jj, ii, 2] == 0) & (B[jj, ii, 3] == 0); k = ~nu & (z - h < 2300); print(int((~k).sum()), 'points retirés, sur roche nue ou au-dessus de 2300 m'); x, y, z, h, prof, i, j = (v[k] for v in (x, y, z, h, prof, i, j))
c = np.floor(np.stack([x + 2500, y + 2500, z - 1300], 1) / M).astype('i8'); q = np.unique(c[:, 0] * 10**8 + c[:, 1] * 10**4 + c[:, 2], return_index=True)[1]; x, y, z, h, prof, i, j = (v[q] for v in (x, y, z, h, prof, i, j)); n = len(x); print(n, f'à la maille de {M} m,', round(n * 12 / 1e6, 1), 'Mo')
nx, ny = -gx[j, i], gy[j, i]; cote = np.clip(prof / 5, 0, 1); l = np.hypot(nx, ny) + 1e-3; w = np.clip(l, 0, 2.2) / l * (1 + 1.5 * cote); nx, ny = nx * w, ny * w; l = np.sqrt(nx * nx + ny * ny + 1); nx, ny = nx / l, ny / l
# espèce : la case CoSIA, sinon la plus présente autour
e = K[np.clip(((2500 - y) / 2 + .5).astype(int), 0, 2500), np.clip(((x + 2500) / 2 + .5).astype(int), 0, 2500)]
def part(c): return flou((K == c).astype('f4'), 6)[np.clip(((2500 - y) / 2 + .5).astype(int), 0, 2500), np.clip(((x + 2500) / 2 + .5).astype(int), 0, 2500)]
feu = np.where(e == 3, 0, np.where(e == 4, 1, part(4) > part(3))); bas = h < 2.2; g = np.random.default_rng(7)
genre = np.where(bas, 2, feu).astype('u4')   # 0 conifère, 1 feuillu, 2 buisson
# le tronc le plus probable : le sommet d'arbre le plus proche, compté en largeurs de houppier. Il donne l'attache des branches ; 127 : aucun
T = np.fromfile(f'{O}/arbres.f32', '<f4').reshape(-1, 4); cases = {}
for k, (tx, ty) in enumerate(T[:, :2]): cases.setdefault((int(tx // 8), int(ty // 8)), []).append(k)
vers = np.full((n, 2), 127, 'u4'); cl = np.stack([x // 8, y // 8], 1).astype(int); rang = np.lexsort((cl[:, 1], cl[:, 0])); cu, deb = np.unique(cl[rang], axis=0, return_index=True)
for (cx, cy), g0 in zip(cu, np.split(rang, deb[1:])):
    v = [k for a in (-1, 0, 1) for b in (-1, 0, 1) for k in cases.get((cx + a, cy + b), ())]
    if not v: continue
    v = np.array(v); dx, dy = T[v, 0] - x[g0, None], T[v, 1] - y[g0, None]; m = (np.hypot(dx, dy) / (1.2 + .22 * T[v, 2])).argmin(1); l = np.arange(len(g0)); dx, dy = dx[l, m], dy[l, m]; bon = (np.maximum(np.abs(dx), np.abs(dy)) < 7.8) & (h[g0] < T[v[m], 2] + 3) & (genre[g0] < 2)
    vers[g0[bon]] = np.round(np.stack([dx, dy], 1)[bon] * 8 + 63).astype('u4')
C = (np.clip((x + 2500) // 64, 0, 78) + 79 * np.clip((2500 - y) // 64, 0, 78)).astype(int); o = np.lexsort((g.random(n), C)); u16 = lambda a: np.clip(np.round(a), 0, 65535).astype('u4')
a0 = u16((x + 2500) / 5000 * 65535) | u16((2500 - y) / 5000 * 65535) << 16; a1 = u16((z - 1300) / 2100 * 65535) | genre << 16 | vers[:, 0] << 18 | vers[:, 1] << 25
a2 = (np.round(nx * 127 + 128).astype('u4')) | np.round(ny * 127 + 128).astype('u4') << 8 | np.clip(prof * 12, 0, 255).astype('u4') << 16 | np.clip(h * 5, 0, 255).astype('u4') << 24
np.stack([a0, a1, a2], 1)[o].astype('<u4').tofile(f'{O}/foret.bin'); nb = np.bincount(C, minlength=79 * 79); zz = z[o]; dep = np.concatenate([[0], np.cumsum(nb)[:-1]])
lo = np.array([zz[d:d + m].min() if m else 0 for d, m in zip(dep, nb)]); hi = np.array([zz[d:d + m].max() if m else 0 for d, m in zip(dep, nb)])
np.stack([dep.astype('f8'), nb, lo, hi], 1).astype('<f4').tofile(f'{O}/foret-carres.bin'); print('conifères, feuillus, buissons :', np.bincount(genre))
