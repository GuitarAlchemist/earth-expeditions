"""Lecture d'une fenêtre d'un GeoTIFF COG par plages d'octets (Deflate, prédicteur 1/2). Rien d'autre n'est téléchargé."""
import urllib.request,struct,zlib,numpy as np,hashlib
def rng(u,a,b): 
    r=urllib.request.Request(u,headers={'Range':f'bytes={a}-{b}'}); return urllib.request.urlopen(r,timeout=120).read()
class Cog:
    def __init__(s,u):
        s.u=u; s.n=0; h=s.get(0,65535); assert h[:2]==b'II' and struct.unpack('<H',h[2:4])[0]==42
        o=struct.unpack('<I',h[4:8])[0]; k=struct.unpack('<H',h[o:o+2])[0]; s.t={}
        sz={1:1,2:1,3:2,4:4,5:8,12:8}; fm={1:'B',3:'H',4:'I',12:'d'}
        for i in range(k):
            tag,ty,c,v=struct.unpack('<HHII',h[o+2+12*i:o+14+12*i]); L=sz.get(ty,1)*c
            if ty not in fm: continue
            raw=h[o+10+12*i:o+14+12*i][:L] if L<=4 else (h[v:v+L] if v+L<=len(h) else s.get(v,v+L-1))
            s.t[tag]=struct.unpack('<%d%s'%(c,fm[ty]),raw)
        t=s.t; s.w,s.h,s.tw,s.th=t[256][0],t[257][0],t[322][0],t[323][0]; s.bits=t[258][0]
        s.px=t[33550][0]; s.x0,s.y0=t[33922][3],t[33922][4]; assert t[259][0] in(8,32946),t[259]
        s.pred=t.get(317,(1,))[0]
    def get(s,a,b): d=rng(s.u,a,b); s.n+=len(d); return d
    def fen(s,c0,r0,c1,r1):
        dt='<u%d'%(s.bits//8); out=np.zeros((r1-r0,c1-c0),dt); nx=(s.w+s.tw-1)//s.tw
        for ty in range(r0//s.th,(r1-1)//s.th+1):
            for tx in range(c0//s.tw,(c1-1)//s.tw+1):
                i=ty*nx+tx; a,l=s.t[324][i],s.t[325][i]
                if l==0: continue
                q=np.frombuffer(zlib.decompress(s.get(a,a+l-1)),dt).reshape(s.th,s.tw)
                if s.pred==2: q=np.cumsum(q,axis=1,dtype=dt)
                yy0,yy1=max(r0,ty*s.th),min(r1,(ty+1)*s.th); xx0,xx1=max(c0,tx*s.tw),min(c1,(tx+1)*s.tw)
                out[yy0-r0:yy1-r0,xx0-c0:xx1-c0]=q[yy0-ty*s.th:yy1-ty*s.th,xx0-tx*s.tw:xx1-tx*s.tw]
        return out
