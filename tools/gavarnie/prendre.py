import sys,json,numpy as np,hashlib
from cog import Cog; from geo import *
from PIL import Image
S='https://sentinel-cogs.s3.us-west-2.amazonaws.com/sentinel-s2-l2a-cogs/30/T/YN/2023/6/S2A_30TYN_20230624_0_L2A/'
E0,N0=utm(-0.012,42.700); R=6000; man={}
for b in ('B02','B03','B04','B08'):
    c=Cog(S+b+'.tif'); c0=int((E0-R-c.x0)/c.px); r0=int((c.y0-N0-R)/c.px); n=int(2*R/c.px)
    a=c.fen(c0,r0,c0+n,r0+n); np.save(f'src/meta/s2_{b}.npy',a)
    man[b]=dict(url=S+b+'.tif',fenetre=[c0,r0,n,n],x0=c.x0+c0*c.px,y0=c.y0-r0*c.px,pas=c.px,octets=c.n,sha256_fenetre=hashlib.sha256(a.tobytes()).hexdigest()); print(b,man[b],a.mean())
c=Cog('https://esa-worldcover.s3.eu-central-1.amazonaws.com/v200/2021/map/ESA_WorldCover_10m_2021_v200_N42W003_Map.tif')
print(c.w,c.h,c.px,c.x0,c.y0,c.bits)
c2=None
l0,l1,p0,p1=-0.09,0.0,42.645,42.755
a=c.fen(int((l0-c.x0)/c.px),int((c.y0-p1)/c.px),c.w,int((c.y0-p0)/c.px)); np.save('src/meta/wc_w.npy',a)
man['wc_w']=dict(url=c.u,lon0=c.x0+int((l0-c.x0)/c.px)*c.px,lat0=c.y0-int((c.y0-p1)/c.px)*c.px,pas=c.px,octets=c.n,sha256_fenetre=hashlib.sha256(a.tobytes()).hexdigest())
print(np.unique(a,return_counts=True))
try:
    c=Cog(c.u.replace('N42W003','N42E000')); a=c.fen(0,int((c.y0-p1)/c.px),int(0.07/c.px),int((c.y0-p0)/c.px)); np.save('src/meta/wc_e.npy',a)
    man['wc_e']=dict(url=c.u,lon0=c.x0,lat0=c.y0-int((c.y0-p1)/c.px)*c.px,pas=c.px,octets=c.n,sha256_fenetre=hashlib.sha256(a.tobytes()).hexdigest())
except Exception as e: print('E000',e)
json.dump(man,open('src/meta/prises.json','w'),indent=1)
rgb=np.stack([np.load(f'src/meta/s2_{b}.npy').astype(float) for b in('B04','B03','B02')],-1)
Image.fromarray((np.clip((rgb-0)/4500,0,1)**(1/2.2)*255).astype('u1')).save('src/meta/s2.png'); print('total Mo',sum(m['octets'] for m in man.values())/1e6)
