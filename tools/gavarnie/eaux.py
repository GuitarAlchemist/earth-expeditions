"""Chutes d'eau : la trajectoire de paquets d'eau lâchés à la lèvre, calculée sur le relief mesuré.
Mesuré : le relief. Lu sur une photo libre : les points de passage de chaque chute, ramenés sur le relief par la pose retrouvée de l'appareil.
Calculé : la chute, avec le frein de l'air, et le glissement là où l'eau touche la roche ; un rappel la garde, de côté, près du tracé vu sur la photo. Supposé : la vitesse à la lèvre, la turbulence, le débit de chaque chute.

  python3 eaux.py DOSSIER_DES_CARTES
Écrit eaux.f32, des vec4 : [0] nombre de chutes, de passages, d'embruns, pas de temps ; [1] emprise ; puis deux par chute ; les passages ; les embruns ; les trajectoires.
"""
import sys, numpy as np
O = sys.argv[1]; N = 5001; H = np.fromfile(f'{O}/hauteur.r32f', '<f4').reshape(N, N); G = 9.81; LIMITE = 34.0; PAS = .02; DT = .25   # vitesse limite d'une gerbe dans l'air, m/s
def lit(A, x, y):
    a = np.clip(x + 2500, 0, N - 1.01); b = np.clip(2500 - y, 0, N - 1.01); i = a.astype(int); j = b.astype(int); u = a - i; v = b - j
    return (A[j, i] * (1 - u) + A[j, i + 1] * u) * (1 - v) + (A[j + 1, i] * (1 - u) + A[j + 1, i + 1] * u) * v
def pente(x, y, d): return np.stack([(lit(H, x + d, y) - lit(H, x - d, y)) / (2 * d), (lit(H, x, y + d) - lit(H, x, y - d)) / (2 * d)], 1)
# l'appareil de la photo libre, pose retrouvée sur les crêtes ; points en pixels d'une image large de 2000
R = np.pi / 180; OEIL = np.array([719.97, 2060.01, 1433.78]); AZ, EL, RO, T = 178.721 * R, 10.437 * R, 1.587 * R, np.tan(26.17 * R / 2)
AV = np.array([np.cos(EL) * np.sin(AZ), np.cos(EL) * np.cos(AZ), np.sin(EL)]); D0 = np.array([np.cos(AZ), -np.sin(AZ), 0.]); H0 = np.cross(D0, AV); DR, HA = D0 * np.cos(RO) + H0 * np.sin(RO), H0 * np.cos(RO) - D0 * np.sin(RO)
def vue(p): q = p - OEIL; z = q @ AV; return (q @ DR / z / T + 1) * 1000, 666.7 - q @ HA / z / T * 1000
def touche(x, y): d = AV + DR * T * (x / 1000 - 1) + HA * T * (666.7 - y) / 1000; q = OEIL + d * np.arange(500, 4200, .5)[:, None]; return q[np.nonzero(q[:, 2] < lit(H, q[:, 0], q[:, 1]))[0][0]]
# nom : tracé sur la photo, débit relatif, trajectoires, demi-largeur à la lèvre, altitude du pied
CHUTES = [
    ("grande", [(593, 225), (600, 245), (608, 330), (612, 390), (616, 460), (619, 530), (621, 590), (619, 650), (624, 688), (640, 710), (645, 745), (644, 850)], 1.0, 56, 1.2, 1812),
    ("milieu", [(1190, 620), (1183, 680), (1179, 720), (1154, 732), (1166, 790)], .10, 12, .5, 1868),
    ("droite", [(1605, 565), (1580, 610), (1577, 660), (1562, 700), (1556, 760), (1555, 815)], .12, 14, .7, 1850),
    ("droite, second filet", [(1617, 612), (1600, 650), (1597, 700), (1590, 780)], .07, 10, .6, 1866),
    ("fine", [(937, 590), (937, 680)], .03, 6, .4, 1950),
]
g = np.random.default_rng(11); tetes, passages, trajets, embruns = [], [], [], []
for nom, trace, debit, n, large, pied in CHUTES:
    trace = np.array(trace, float); P = np.array([q for q in (touche(*c) for c in trace) if q[2] > pied - 3 and q[1] < 0]); face = P[-1, :2] - P[0, :2]; face /= np.linalg.norm(face); cote = np.array([-face[1], face[0]])
    p = np.empty((n, 3)); e = g.normal(0, large * .6, n); p[:, :2] = P[0, :2] + cote * e[:, None] + face * g.uniform(0, 1, n)[:, None]; p[:, 2] = np.maximum(P[0, 2], lit(H, p[:, 0], p[:, 1])) + .3
    v = np.concatenate([face * g.uniform(2.0, 4.2, n)[:, None] + cote * g.normal(0, .35, n)[:, None], np.zeros((n, 1))], 1); vif = np.ones(n, bool); S = []; choc = np.zeros(n); r = np.zeros((n, 2)); t = 0
    while vif.any() and t < 40:
        if round(t / PAS) % round(DT / PAS + .001) == 0 or not S: S.append(np.concatenate([p, np.where(vif, choc, -1.)[:, None]], 1))
        r = r * .995 + g.normal(0, .05, (n, 2)); w = np.linalg.norm(v, axis=1, keepdims=True); a = -G * v * w / LIMITE ** 2; a[:, 2] -= G; a[:, :2] += r * np.clip(w / 12, 0, 1.6); X, Y = vue(p); a[:, :2] += D0[:2] * (((np.interp(Y, trace[:, 1], trace[:, 0]) - X) * .65 - e * np.minimum(1 + t / 3, 4)) * .22 - v[:, :2] @ D0[:2] * .45)[:, None]; q = v + a * PAS; m = p + q * PAS; sol = lit(H, m[:, 0], m[:, 1]) + .25; dedans = m[:, 2] < sol
        # au contact : l'eau suit la roche, vers le passage suivant de la photo quand la pente ne décide pas
        d = pente(m[:, 0], m[:, 1], 1.5); nz = 1 / np.sqrt((d ** 2).sum(1) + 1); nn = np.stack([-d[:, 0] * nz, -d[:, 1] * nz, nz], 1); vn = (q * nn).sum(1, keepdims=True); k = np.array([min(int((P[:, 2] > z - 1).sum()), len(P) - 1) for z in m[:, 2]]); but = P[k, :2] - m[:, :2]; but /= np.linalg.norm(but, axis=1, keepdims=True) + 1e-6
        ici = q - np.minimum(vn, 0) * nn * 1.12; ici *= 1 - PAS * (.55 + .06 * w); ici[:, :2] += but * (3.0 * PAS * np.maximum(1, 3 - w)); lent = np.linalg.norm(ici[:, :2], axis=1) < 1.5; ici[lent, :2] = but[lent] * 1.5
        q = np.where(dedans[:, None], ici, q); m = np.where(dedans[:, None], p + q * PAS, m); sol = lit(H, m[:, 0], m[:, 1]) + .25; h = m[:, 2] < sol
        # une marche plus haute que l'eau : elle la contourne vers le passage suivant
        m[:, 2] = np.where(h, np.minimum(sol, p[:, 2] + .02), m[:, 2]); choc = choc * .97 + .03 * dedans
        q[:, 2] = np.where(h, np.maximum(q[:, 2], -np.linalg.norm(q[:, :2], axis=1) * 6), q[:, 2]); p = np.where(vif[:, None], m, p); v = np.where(vif[:, None], q, v); vif &= (p[:, 2] > pied) & (p[:, 1] < 0); t += PAS
    S = np.array(S, 'f4'); duree = (S[..., 3] >= 0).sum(0) * DT; print(f'{nom} : {len(S)} pas, durée {np.percentile(duree, [5, 50, 95])}, vitesse la plus grande {np.linalg.norm(np.diff(S[:, :, :3], axis=0), axis=2).max() / DT:.0f} m/s, part au contact {S[..., 3][S[..., 3] >= 0].mean():.2f}')
    trajets.append(S); tetes.append((debit, n, len(S), large)); passages.append(P)
    fin = S.reshape(-1, 4)
    for z0, f in ((pied + 4, 1.0),) if debit < .5 else ((pied + 4, 1.0), (1945, .7)):   # embruns au pied, et à la première vire de la grande chute
        q = fin[(fin[:, 3] >= 0) & (np.abs(fin[:, 2] - z0) < 6)]; embruns.append((*q[:, :3].mean(0), f * debit ** .5))
nc = len(CHUTES); np_ = sum(len(P) for P in passages); base = 2 + 2 * nc + np_ + len(embruns); T_ = np.concatenate(passages); V = [(nc, np_, len(embruns), DT), (*(T_[:, :2].min(0) - 60), *(T_[:, :2].max(0) + 60))]; pp = 2 + 2 * nc; at = base
for (debit, n, m, large), S, P in zip(tetes, trajets, passages): V += [(at, n, m, debit), (pp, len(P), large, (m - 1) * DT)]; at += n * m; pp += len(P)
for P, t in zip(passages, tetes): V += [(*q, t[3]) for q in P]
V += embruns; V = np.concatenate([np.array(V, '<f4')] + [S.transpose(1, 0, 2).reshape(-1, 4) for S in trajets]).astype('<f4'); V.tofile(f'{O}/eaux.f32'); print(len(V), 'vec4')
