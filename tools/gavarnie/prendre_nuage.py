"""Points LiDAR HD de végétation, à la maille d'environ 0,7 m, sur les dalles boisées. Lecture partielle (COPC) : seuls les niveaux utiles sont pris."""
import sys, numpy as np,json,time,hashlib
from laspy import CopcReader,Bounds
D='https://data.geopf.fr/telechargement/download/LiDARHD-NUALID/NUALHD_1-0__LAZ_LAMB93_GR_2025-04-03/'; M={}; T=[]; PAS=float(sys.argv[1])
for tx,ty in((452,6185),(453,6185),(452,6184),(453,6184),(452,6183),(453,6183)):
    n=f'LHD_FXX_0{tx}_{ty}_PTS_LAMB93_IGN69.copc.laz'; t=time.time()
    try:
        with CopcReader.open(D+n) as r:
            p=r.query(Bounds(mins=np.array([tx*1000,(ty-1)*1000]),maxs=np.array([tx*1000+1000,ty*1000])),resolution=PAS)
            c=np.array(p.classification); k=(c>=3)&(c<=5); X=np.floor(np.stack([np.array(p.x)[k]-tx*1000,np.array(p.y)[k]-(ty-1)*1000,np.array(p.z)[k]-1300],1)/PAS).astype('i8'); q=np.unique(X[:,0]*4000003+X[:,1]*2003+X[:,2],return_index=True)[1]; k=np.nonzero(k)[0][q]; T.append(np.stack([np.array(p.x)[k]-452500,np.array(p.y)[k]-6182500,np.array(p.z)[k],c[k]],1).astype('<f4')); M[n]=dict(points_lus=len(c),vegetation_gardee=len(k),classes={int(a):int(b) for a,b in zip(*np.unique(c,return_counts=True))}); print(n,M[n],round(time.time()-t),'s',flush=True)
    except Exception as e: print(n,repr(e)[:200],flush=True)
a=np.concatenate(T); a.tofile('data-ign/vegetation-points.f32'); json.dump(M,open('data-ign/vegetation-points.json','w'),indent=1); print(a.shape)
