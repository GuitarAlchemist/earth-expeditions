"""Relief IGN : MNT LiDAR HD 1 m tel quel ; seuls les trous (Espagne, sud) reçoivent Copernicus, et un masque le dit."""
import sys,json,numpy as np; from relief import grille,lire; from geo import *; from PIL import Image; Image.MAX_IMAGE_PIXELS=None
D='data-ign/'; O='data/'; N=5001
def flou(a,r):
    for ax in(0,1):
        p=np.concatenate([np.repeat(np.take(a,[0],ax),r+1,ax),a,np.repeat(np.take(a,[-1],ax),r,ax)],ax); c=np.cumsum(p,ax,dtype='f8'); n=a.shape[ax]; a=((np.take(c,np.arange(2*r+1,2*r+1+n),ax)-np.take(c,np.arange(0,n),ax))/(2*r+1)).astype('f4')
    return a
h=np.fromfile(D+'mnt-1m.bil','<f4').reshape(N,N).copy(); trou=h<1300   # -9999, et mélanges au bord
for _ in range(2):
    t=trou.copy(); t[1:]|=trou[:-1]; t[:-1]|=trou[1:]; t[:,1:]|=trou[:,:-1]; t[:,:-1]|=trou[:,1:]; trou=t   # deux points de marge
cop=np.empty((N,N),'f4')
for i in range(0,N,500): 
    X,Y=np.meshgrid(450000+np.arange(N)*1.,6185000-np.arange(i,min(N,i+500))*1.); lo,la=l93_inv(X,Y); cop[i:i+500]=lire(lo,la)
# aucun fondu, aucun décalage : dans les trous, Copernicus tel quel ; la couture reste ce qu'elle est
f=np.where(trou,cop,h).astype('<f4'); f.tofile(O+'mesure_h.f32'); trou.astype('u1').tofile(O+'trou.u8'); cop.astype('<f4').tofile(O+'cop_1m.f32')
m=(~trou); q=(cop-h)[m]; gy,gx=np.gradient(f); s=np.degrees(np.arctan(np.hypot(gx,gy)))
st=dict(trous_pct=round(100*float(trou.mean()),2),copernicus_moins_ign=dict(mediane=round(float(np.median(q)),2),ecart_type=round(float(q.std()),1),abs_95=round(float(np.percentile(np.abs(q[::9]),95)),1),paroi_plus_60deg_abs_median=round(float(np.median(np.abs((cop-h)[m&(s>60)]))),1)),pente_plus_60_pct=round(100*float((s[m]>60).mean()),2),pente_plus_75_pct=round(100*float((s[m]>75).mean()),2),max_m=float(h.max()),min_m=float(h[m].min()))
# RGE ALTI, pour comparaison seulement
r=np.fromfile(D+'rge-5m.bil','<f4').reshape(1041,1041)[20:1021,20:1021]; a=h[::5,::5]; k=~trou[::5,::5]; e=(r-a)[k]; st['rge_alti_moins_lidar']=dict(mediane=round(float(np.median(e)),2),ecart_type=round(float(e.std()),1),abs_95=round(float(np.percentile(np.abs(e),95)),1))
# loin : 15 m
l=np.fromfile(D+'mnt-loin-15m.bil','<f4').reshape(2001,2001).copy(); t=l<500; t[1:]|=t[:-1].copy(); t[:-1]|=t[1:].copy(); t[:,1:]|=t[:,:-1].copy(); t[:,:-1]|=t[:,1:].copy(); c=grille(452500-15000,6182500+15000,2001,15.); l[t]=c[t]; R=np.hypot(*np.meshgrid(np.arange(2001)*15.-15000,np.arange(2001)*15.-15000)); (l-R*R/(2*6371000)*.87).astype('<f4').tofile(O+'loin_15m.f32'); st['loin_couvert_ign_pct']=round(100*float((~t).mean()),1)
# ortho : détail de clarté, hors ombres portées
o=np.array(Image.open(D+'ortho-1m.jpg').convert('RGB')).astype('f4')/255; lin=o**2.2; L=lin@np.array([.3,.59,.11],'f4'); B=flou(flou(L,7),7); lum=np.clip((B-.028)/.05,0,1)*(L<.93)
for c in range(3): lin[...,c]=1+(np.clip(lin[...,c]/np.maximum(flou(flou(lin[...,c],7),7),.004),.3,2.4)-1)*lum   # couleur au metre, rapportee a sa moyenne sur 15 m
np.clip(lin*100,0,255).astype('u1').tofile(O+'ortho_detail.u8'); np.clip(lum*255,0,255).astype('u1').tofile(O+'ortho_lum.u8')
# CoSIA -> classes
im=np.array(Image.open(D+'cosia-2m-2021.png').convert('RGB')).astype('i2'); P=[(187,176,150),(255,255,255),(140,215,106),(18,100,33),(76,145,41),(181,195,53),(233,239,254),(51,117,161),(206,112,121),(166,170,183),(152,119,82)]; dd=np.stack([np.abs(im-np.array(p)).sum(-1) for p in P],-1); cl=dd.argmin(-1).astype('u1'); cl.tofile(O+'cosia.u8'); st['cosia_pct']={n:round(100*float((cl==i).mean()),2) for i,n in enumerate(['sol nu','hors France','pelouse','conifère','feuillu','broussaille','neige','eau','bâti','imperméable','perméable'])}
# hauteurs d'arbres : sommets locaux du MNH
v=np.fromfile(D+'mnh-2m.bil','<f4').reshape(2501,2501).copy(); v[v<0]=0; s2=s[::2,::2]; mx=v.copy()
for a in(-1,0,1):
    for b in(-1,0,1): mx=np.maximum(mx,np.roll(np.roll(v,a,0),b,1))
ar=(v>=mx)&(v>2.5)&(v<38)&(s2<58)&((cl==3)|(cl==4)|(cl==5)|((cl==2)&(v>3)&(s2<45))); y,x=np.nonzero(ar); 
# houppiers mesurés mais sans sommet propre : un arbre de plus là où la canopée est haute et le sommet le plus proche à plus de 4 m
oc=np.zeros_like(ar); 
for a in(-2,-1,0,1,2):
    for b in(-2,-1,0,1,2): oc|=np.roll(np.roll(ar,a,0),b,1)
g0=np.random.default_rng(5).random(v.shape)<.16; ex=(~oc)&(v>3)&(v<38)&(s2<58)&((cl==3)|(cl==4))&g0; st['arbres_ajoutes_dans_la_canopee_mesuree']=int(ex.sum()); y,x=np.concatenate([y,np.nonzero(ex)[0]]),np.concatenate([x,np.nonzero(ex)[1]])
T=np.stack([x*2.-2500,2500-y*2.,v[y,x],cl[y,x]],1).astype('<f4'); T.tofile(O+'arbres.f32'); st['arbres_mesures']=int(ar.sum()); st['hauteur_arbres_mediane_95']=[round(float(k),1) for k in np.percentile(T[:,2],[50,95])]
json.dump(st,open(O+'bilan-ign.json','w'),indent=1,ensure_ascii=False); print(json.dumps(st,indent=1,ensure_ascii=False))
