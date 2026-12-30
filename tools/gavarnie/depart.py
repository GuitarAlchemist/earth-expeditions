"""Le lieu de départ : le même relief mesuré, sans le grain de la photo aérienne, avec un point de feuillage sur quatre à plus de 900 m de Bellevue.

  python3 depart.py DOSSIER_DU_LIEU DOSSIER_NEUF

Rien n'est refait ni dégradé : chaque fichier gardé est identique, sauf les deux listes de la forêt, qui sont coupées carré par carré.
"""
import hashlib, json, os, shutil, sys
import numpy as np
source, to = sys.argv[1:3]; os.makedirs(to); BELLEVUE, REACH, SHARE, COTE, N = (-281.0, 1824.0), 900.0, 0.25, 64.0, 79 # les deux premiers nombres sont aussi dans Pack.cs
m = json.load(open(f"{source}/pack.json", encoding="utf-8")); files = []
squares = np.fromfile(f"{source}/foret-carres.bin", "<f4").reshape(N * N, 4); spots = np.fromfile(f"{source}/foret.bin", "u1").reshape(-1, 12)
row, col = np.divmod(np.arange(N * N), N); x, y = (col + .5) * COTE - 2500, 2500 - (row + .5) * COTE; near = np.hypot(x - BELLEVUE[0], y - BELLEVUE[1]) < REACH
first, count = squares[:, 0].astype(np.int64), squares[:, 1].astype(np.int64); count = np.where(near, count, np.ceil(count * SHARE).astype(np.int64)) # chaque carré est déjà mélangé : le début suffit
kept = np.concatenate([spots[first[i]:first[i] + count[i]] for i in np.flatnonzero(count > 0)]); out = squares.copy(); out[:, 1] = count; out[:, 0] = np.concatenate([[0], np.cumsum(out[:, 1].astype(np.int64))[:-1]])
made = {"foret.bin": kept.tobytes(), "foret-carres.bin": out.astype("<f4").tobytes()}
for f in m["files"]:
    if f["name"] == "detail.rgba8": continue
    if f["name"] in made: b = made[f["name"]]; open(f"{to}/{f['name']}", "wb").write(b); f = f | {"bytes": len(b), "sha256": hashlib.sha256(b).hexdigest()}
    else: shutil.copyfile(f"{source}/{f['name']}", f"{to}/{f['name']}")
    files.append(f)
used = {s for f in files for s in f["sources"]}; m = dict(format=1, place=m["place"], frame=m["frame"], files=files, sources={k: v for k, v in m["sources"].items() if k in used}, edition="starter")
raw = (json.dumps(m, indent=1, ensure_ascii=False) + "\n").encode(); open(f"{to}/pack.json", "wb").write(raw); print(len(kept), "taches gardées sur", len(spots), ";", hashlib.sha256(raw).hexdigest())
