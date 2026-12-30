import sys,numpy as np
from geo import *
w=np.load('src/dem/W001.npy');e=np.load('src/dem/E000.npy'); H=np.concatenate([w,e],1).astype('f8')
def cub(t):
    # Catmull-Rom : passe par les valeurs mesurées
    return np.stack([-.5*t+t*t-.5*t**3,1-2.5*t*t+1.5*t**3,.5*t+2*t*t-1.5*t**3,-.5*t*t+.5*t**3])
def lire(lon,lat):
    r=(43-lat)*3600; c=(lon+1)*3600       # centre de pixel = origine (AREA_OR_POINT=Point, décalage d'un demi-pixel contrôlé dans le LISEZMOI)
    r=r-OFF; c=c-OFF
    r0=np.floor(r).astype(int); c0=np.floor(c).astype(int); wr=cub(r-r0); wc=cub(c-c0); s=0
    for i in range(4):
        for j in range(4): s=s+wr[i]*wc[j]*H[r0+i-1,c0+j-1]
    return s
OFF=0.0
def grille(x0,y1,n,pas):
    x=x0+np.arange(n)*pas; y=y1-np.arange(n)*pas; X,Y=np.meshgrid(x,y); lo,la=l93_inv(X,Y); return lire(lo,la)
