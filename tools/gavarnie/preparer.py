"""Prépare les grilles d'entrée en Lambert-93 : relief Copernicus GLO-30, teintes Sentinel-2, classes WorldCover."""
import json; from relief import *
PR=json.load(open('src/meta/prises.json'))
X0,Y1=450000.0,6185000.0       # coin nord-ouest de l'emprise 5 x 5 km
def ecrire(n,a): a.astype('<f4').tofile(f'data/{n}'); print(n,a.shape,float(a.min()),float(a.max()))
m=100                          # marge 100 m
g=grille(X0-m,Y1+m,1041,5.0); ecrire('proche_5m.f32',g)
far=grille(452500-15000,6182500+15000,1001,30.0); 
d=np.hypot(*np.meshgrid(np.arange(1001)*30-15000,np.arange(1001)*30-15000)); ecrire('loin_30m.f32',far-d*d/(2*6371000)*0.87)
def bil(a,r,c):
    r=np.clip(r,0,a.shape[0]-1.001); c=np.clip(c,0,a.shape[1]-1.001); i=r.astype(int); j=c.astype(int); u=r-i; v=c-j
    return a[i,j]*(1-u)*(1-v)+a[i+1,j]*u*(1-v)+a[i,j+1]*(1-u)*v+a[i+1,j+1]*u*v
def s2(x0,y1,n,pas):
    X,Y=np.meshgrid(x0+np.arange(n)*pas,y1-np.arange(n)*pas); lo,la=l93_inv(X,Y); E,N=utm(lo,la); o=[]
    for b in('B04','B03','B02','B08'):
        p=PR[b]; a=np.load(f'src/meta/s2_{b}.npy').astype('f8')/1e4
        o.append(bil(a,(p['y0']-N)/10-.5,(E-p['x0'])/10-.5))
    return np.stack(o,-1),lo,la
q,lo,la=s2(X0-m,Y1+m,521,10.0); ecrire('s2_10m.f32',q)
def wc(lo,la):
    o=np.zeros(lo.shape,'u1')
    for k in('wc_w','wc_e'):
        p=PR[k]; a=np.load(f'src/meta/{k}.npy'); r=((p['lat0']-la)/p['pas']).astype(int); c=np.floor((lo-p['lon0'])/p['pas']).astype(int)
        ok=(c>=0)&(c<a.shape[1]); o[ok]=a[np.clip(r,0,a.shape[0]-1)[ok],c[ok]]
    return o
c=wc(lo,la); c.tofile('data/wc_10m.u8'); print(dict(zip(*[v.tolist() for v in np.unique(c,return_counts=True)])))
q,lo,la=s2(452500-15000,6182500+15000,1001,30.0); ecrire('s2_loin.f32',q)
