#!/usr/bin/env python3
"""Prend les données IGN de l'emprise de Gavarnie sur data.geopf.fr, sans dépendance autre que numpy.

Les prises réellement faites pour Gavarnie sont dans tirer_ign.py, qui s'appuie sur ce fichier.
Les noms de couches ne sont pas supposés : ils sont cherchés dans GetCapabilities, et le script s'arrête s'il ne trouve pas.

  python3 prendre_ign.py lister  DOSSIER   # couches, formats, dalles LiDAR HD ; aucune donnée
  python3 prendre_ign.py prendre DOSSIER   # environ 60 Mo : MNT 2 m sur 5 km, 0,5 m sur 512 m, ortho 1 m, CoSIA
  python3 prendre_ign.py essai   DOSSIER   # contrôle l'assemblage hors ligne, avec un faux serveur
Rien n'est comblé : les trous restent des trous et sont comptés, notamment côté espagnol.
"""
import sys,os,re,json,hashlib,time,urllib.request,urllib.parse,numpy as np
WMS='https://data.geopf.fr/wms-r/wms'; WFS='https://data.geopf.fr/wfs/ows'
GRAND=(450000,6180000,455000,6185000); PETIT=(451963,6184068,452475,6184580)   # L93 : xmin,ymin,xmax,ymax
LICENCE='Licence Ouverte / Open Licence 2.0 (Etalab), IGN'
VOULU={'mnt_lidar_hd':r'LIDAR-?HD.*MNT.*(LAMB93|L93)|LIDAR-?HD_MNT','rge_alti':r'ELEVATIONGRIDCOVERAGE\.HIGHRES(\.MNT)?$','ortho':r'^(HR\.)?ORTHOIMAGERY\.ORTHOPHOTOS(\.BDORTHO)?$','cosia':r'COSIA'}
def lire(u):
    for k in range(3):
        try:
            with urllib.request.urlopen(urllib.request.Request(u,headers={'User-Agent':'prototype-relief/1'}),timeout=120) as r: return r.read(),r.headers.get('Content-Type','')
        except urllib.error.HTTPError as e:
            if e.code in(400,401,403,404): raise
            time.sleep(2+3*k)
    raise SystemExit('échec : '+u)
def capacites(lire=lire):
    x=lire(WMS+'?SERVICE=WMS&VERSION=1.3.0&REQUEST=GetCapabilities')[0].decode('utf8','replace')
    return sorted(set(re.findall(r'<Name>([^<]+)</Name>',x))),sorted(set(re.findall(r'<Format>([^<]+)</Format>',x)))
def carte(couche,b,w,h,fmt): return WMS+'?'+urllib.parse.urlencode(dict(SERVICE='WMS',VERSION='1.3.0',REQUEST='GetMap',LAYERS=couche,STYLES='',CRS='EPSG:2154',BBOX=','.join(map(str,b)),WIDTH=w,HEIGHT=h,FORMAT=fmt))
def relief(couche,b,pas,lire=lire,bloc=1000,rec=8):
    """Assemble par blocs qui se recouvrent de `rec` points ; renvoie grille, prises, plus grand écart de raccord."""
    n=int(round((b[2]-b[0])/pas)); g=np.full((n,n),np.nan,'f4'); pr=[]; ec=0.
    for j in range(0,n,bloc):
        for i in range(0,n,bloc):
            i0,j0=max(0,i-rec),max(0,j-rec); i1,j1=min(n,i+bloc),min(n,j+bloc)
            bb=(b[0]+i0*pas,b[3]-j1*pas,b[0]+i1*pas,b[3]-j0*pas); u=carte(couche,bb,i1-i0,j1-j0,'image/x-bil;bits=32'); d,ty=lire(u)
            if len(d)!=4*(i1-i0)*(j1-j0): raise SystemExit(f'réponse inattendue ({ty}, {len(d)} octets) : {d[:200]!r}')
            a=np.frombuffer(d,'<f4').reshape(j1-j0,i1-i0).copy(); a[(a<-500)|(a>9000)|~np.isfinite(a)]=np.nan
            v=g[j0:j1,i0:i1]; m=np.isfinite(v)&np.isfinite(a)
            if m.any(): ec=max(ec,float(np.abs(v[m]-a[m]).max()))
            v[np.isfinite(a)]=a[np.isfinite(a)]; pr.append(dict(url=u,date=time.strftime('%FT%TZ',time.gmtime()),octets=len(d),sha256=hashlib.sha256(d).hexdigest()))
    return g,pr,ec
def bilan(n,g,pr,ec,pas,couche):
    t=int(np.isnan(g).sum()); q=dict(couche=couche,pas_m=pas,forme=list(g.shape),crs='EPSG:2154 (RGF93 Lambert-93)',altitudes='NGF-IGN69, à confirmer dans la fiche du produit',licence=LICENCE,trous=t,trous_pct=round(100*t/g.size,3),min=float(np.nanmin(g)) if t<g.size else None,max=float(np.nanmax(g)) if t<g.size else None,ecart_max_raccord_m=ec,sha256=hashlib.sha256(g.tobytes()).hexdigest(),prises=pr); print(n,{k:v for k,v in q.items() if k!='prises'}); return q
def trouver(noms,k):
    c=[n for n in noms if re.search(VOULU[k],n,re.I)]; print(f'{k} :',c or 'AUCUNE COUCHE'); return c
def main(ordre,D):
    os.makedirs(D,exist_ok=True)
    if ordre=='essai': return essai()
    noms,fm=capacites(); print(len(noms),'couches ; format BIL 32 bits :','image/x-bil;bits=32' in fm); c={k:trouver(noms,k) for k in VOULU}
    if ordre=='lister':
        x=lire(WFS+'?SERVICE=WFS&VERSION=2.0.0&REQUEST=GetCapabilities')[0].decode('utf8','replace'); t=[n for n in re.findall(r'<Name>([^<]+)</Name>',x) if re.search('lidar',n,re.I) and re.search('dalle',n,re.I)]; print('WFS dalles :',t)
        for n in t:
            u=WFS+'?'+urllib.parse.urlencode(dict(SERVICE='WFS',VERSION='2.0.0',REQUEST='GetFeature',TYPENAMES=n,SRSNAME='EPSG:2154',BBOX=','.join(map(str,GRAND))+',EPSG:2154',OUTPUTFORMAT='application/json',COUNT=100)); d=lire(u)[0]; open(f'{D}/dalles-{re.sub("[^A-Za-z0-9]","_",n)}.json','wb').write(d); print(n,len(json.loads(d).get('features',[])),'dalles sur 25')
        return
    M={}
    for k,b,pas in(('mnt_lidar_hd',GRAND,2.0),('mnt_lidar_hd',PETIT,.5),('rge_alti',GRAND,2.0)):
        if not c[k]: print('ARRÊT pour',k,': aucune couche, aucune substitution'); continue
        n=f'{k}-{int((b[2]-b[0]))}m'; g,pr,ec=relief(c[k][0],b,pas); g.tofile(f'{D}/{n}.f32'); M[n]=bilan(n,g,pr,ec,pas,c[k][0])
    for k,f,e in(('ortho','image/jpeg','jpg'),('cosia','image/png','png')):
        if not c[k]: continue
        for j in range(2):
            for i in range(2):
                b=(GRAND[0]+2500*i,GRAND[1]+2500*j,GRAND[0]+2500*(i+1),GRAND[1]+2500*(j+1)); u=carte(c[k][0],b,2500,2500,f); d,ty=lire(u); n=f'{k}-{i}{j}.{e}'
                if 'image' not in ty: raise SystemExit(f'{n} : {ty} {d[:200]!r}')
                open(f'{D}/{n}','wb').write(d); M[n]=dict(couche=c[k][0],bbox=b,url=u,date=time.strftime('%FT%TZ',time.gmtime()),octets=len(d),sha256=hashlib.sha256(d).hexdigest(),licence=LICENCE)
    json.dump(M,open(f'{D}/manifeste-ign.json','w'),indent=1,ensure_ascii=False)
def essai():
    vrai=lambda x,y:1400+.31*(x-450000)*.5+.2*(y-6180000)*.3
    def faux(u,saut=0,trou=False):
        q=dict(urllib.parse.parse_qsl(urllib.parse.urlparse(u).query)); b=list(map(float,q['BBOX'].split(','))); w,h=int(q['WIDTH']),int(q['HEIGHT']); X=b[0]+(np.arange(w)+.5)*(b[2]-b[0])/w; Y=b[3]-(np.arange(h)+.5)*(b[3]-b[1])/h
        a=vrai(*np.meshgrid(X,Y)).astype('<f4'); 
        if saut and b[0]>GRAND[0]: a+=saut
        if trou: a[np.meshgrid(X,Y)[1]<6180500]=-99999
        return a.tobytes(),'image/x-bil;bits=32'
    g,p,e=relief('X',GRAND,5.0,faux,bloc=400); X,Y=np.meshgrid(GRAND[0]+(np.arange(1000)+.5)*5,GRAND[3]-(np.arange(1000)+.5)*5); assert np.abs(g-vrai(X,Y)).max()<.01 and e<.01,'assemblage'
    e=relief('X',GRAND,5.0,lambda u:faux(u,saut=3.),bloc=400)[2]; assert e>2.9,'marche non vue'
    t=np.isnan(relief('X',GRAND,5.0,lambda u:faux(u,trou=True),bloc=400)[0]).mean(); assert abs(t-.1)<.002,'trous'
    try: relief('X',GRAND,5.0,lambda u:(b'<ServiceException/>','text/xml')); assert 0,'erreur du service non vue'
    except SystemExit: pass
    print('essai hors ligne : 4 sur 4 (assemblage exact, marche de 3 m vue au raccord, trous comptés, réponse d’erreur refusée)')
if __name__=='__main__':
    if len(sys.argv)!=3 or sys.argv[1] not in('lister','prendre','essai'): raise SystemExit(__doc__)
    main(*sys.argv[1:])
