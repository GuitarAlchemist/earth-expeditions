"""Prises IGN limitées à l'emprise : une requête par couche, reçue telle quelle, SHA-256 notés."""
import sys,json,time,hashlib,numpy as np,concurrent.futures as cf; from prendre_ign import lire,carte,LICENCE
D='data-ign/'; P='IGNF_LIDAR-HD_%s_ELEVATION.ELEVATIONGRIDCOVERAGE.LAMB93'
def boite(x0,y0,x1,y1,p): return (x0-p/2,y0-p/2,x1+p/2,y1+p/2),int(round((x1-x0)/p))+1
Q=[('mnt-1m',P%'MNT',(450000,6180000,455000,6185000),1,'bil'),('mnh-2m',P%'MNH',(450000,6180000,455000,6185000),2,'bil'),('mnt-bellevue-05',P%'MNT',(451963,6184068,452475,6184580),.5,'bil'),('rge-5m','ELEVATION.ELEVATIONGRIDCOVERAGE.HIGHRES',(449900,6179900,455100,6185100),5,'bil'),('densite-10m','IGNF_LIDAR-HD_DENSITE-SOL',(450000,6180000,455000,6185000),10,'png'),
('ortho-1m','ORTHOIMAGERY.ORTHOPHOTOS.BDORTHO',(450000,6180000,455000,6185000),1,'jpg'),('ortho-bellevue-02','ORTHOIMAGERY.ORTHOPHOTOS.BDORTHO',(451963,6184068,452475,6184580),.2,'jpg'),('cosia-2m-2021','IGNF_COSIA_2021-2023',(450000,6180000,455000,6185000),2,'png'),('cosia-2m-2024','IGNF_COSIA_2024-2026',(450000,6180000,455000,6185000),2,'png'),('irc-5m','ORTHOIMAGERY.ORTHOPHOTOS.IRC',(450000,6180000,455000,6185000),5,'jpg')]
F={'bil':'image/x-bil;bits=32','png':'image/png','jpg':'image/jpeg'}
def f(q):
    n,c,b,p,e=q; bb,k=boite(*b,p); u=carte(c,bb,k,k,F[e])
    try: d,t=lire(u)
    except Exception as x: return n,dict(erreur=str(x),url=u)
    if (e=='bil' and len(d)!=4*k*k) or 'xml' in t: return n,dict(erreur=d[:300].decode('utf8','replace'),url=u)
    open(D+n+'.'+e,'wb').write(d); return n,dict(couche=c,bbox_l93=bb,cote=k,pas_m=p,url=u,date=time.strftime('%FT%TZ',time.gmtime()),octets=len(d),sha256=hashlib.sha256(d).hexdigest(),licence=LICENCE)
with cf.ThreadPoolExecutor(4) as ex: M=dict(ex.map(f,Q))
json.dump(M,open(D+'prises-ign.json','w'),indent=1,ensure_ascii=False)
for n,m in M.items(): print(n,m.get('octets'),m.get('erreur',''))
