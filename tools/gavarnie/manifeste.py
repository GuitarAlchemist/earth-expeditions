"""Écrit pack.json : chaque carte du lieu, sa taille, son SHA-256, et si c'est un relevé ou une carte qui en est tirée.

  python3 manifeste.py DOSSIER_DES_CARTES
"""
import hashlib, json, os, sys
SOURCES = {
    "ign-lidar-hd": "IGN, LiDAR HD, modèles de terrain et de hauteur, vols d'août 2021. Licence Ouverte 2.0",
    "ign-bd-ortho": "IGN, BD ORTHO. Licence Ouverte 2.0",
    "ign-cosia": "IGN, CoSIA 2021-2023. Licence Ouverte 2.0",
    "copernicus-dem": "Copernicus DEM GLO-30, hors de France. Produced using Copernicus WorldDEM-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved",
    "sentinel-2": "Contient des données Copernicus Sentinel modifiées, 24 juin 2023",
    "photo-gavarnie": "Tracé des chutes d'eau lu sur la photo d'A. Komarov, Wikimedia Commons, CC BY-SA 4.0 ; aucune image n'en est reprise",
}
RELIEF = ["ign-lidar-hd", "copernicus-dem"]
CARTES = {
    "hauteur.r32f": ("survey", RELIEF), "loin.r32f": ("derived", RELIEF), "ciel-vu.rgba16f": ("derived", RELIEF),
    "masque-a.rgba8": ("derived", RELIEF + ["ign-cosia", "sentinel-2"]), "masque-b.rgba8": ("derived", RELIEF + ["ign-cosia", "sentinel-2"]),
    "detail.rgba8": ("derived", RELIEF + ["ign-bd-ortho"]), "loin-masque.rgba8": ("derived", ["sentinel-2"]), "canopee.r8": ("derived", ["ign-lidar-hd", "ign-cosia"]),
    "foret.bin": ("derived", ["ign-lidar-hd", "ign-cosia"]), "foret-carres.bin": ("derived", ["ign-lidar-hd", "ign-cosia"]), "arbres.f32": ("derived", ["ign-lidar-hd", "ign-cosia"]), "eaux.f32": ("derived", ["ign-lidar-hd", "photo-gavarnie"]),
}
d = sys.argv[1]; files = []
for name, (origin, sources) in CARTES.items():
    h = hashlib.sha256()
    with open(os.path.join(d, name), "rb") as f:
        while b := f.read(1 << 22): h.update(b)
    files.append(dict(name=name, bytes=os.path.getsize(os.path.join(d, name)), sha256=h.hexdigest(), origin=origin, sources=sources))
m = dict(format=1, place="Cirque de Gavarnie", frame="Lambert-93, altitudes NGF-IGN69 en France, EGM2008 hors de France ; centre 452500, 6182500", files=files, sources=SOURCES)
raw = (json.dumps(m, indent=1, ensure_ascii=False) + "\n").encode(); open(os.path.join(d, "pack.json"), "wb").write(raw); print(hashlib.sha256(raw).hexdigest())
