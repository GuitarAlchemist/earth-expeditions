"""Projections, sans dépendance : Lambert-93 (RGF93/GRS80) et UTM 30N (WGS84).
RGF93 et WGS84 sont confondus ici (écart de l'ordre du décimètre à la dizaine de cm, ignoré et déclaré)."""
import numpy as np
A=6378137.0
F_GRS=1/298.257222101; F_WGS=1/298.257223563
_e=np.sqrt(2*F_GRS-F_GRS**2)
def _t(p): return np.tan(np.pi/4-p/2)/((1-_e*np.sin(p))/(1+_e*np.sin(p)))**(_e/2)
def _m(p): return np.cos(p)/np.sqrt(1-(_e*np.sin(p))**2)
_p1,_p2,_p0=np.radians([44.0,49.0,46.5]); _l0=np.radians(3.0)
_n=(np.log(_m(_p1))-np.log(_m(_p2)))/(np.log(_t(_p1))-np.log(_t(_p2)))
_F=_m(_p1)/(_n*_t(_p1)**_n); _r0=A*_F*_t(_p0)**_n
def l93(lon,lat):
    p=np.radians(lat); r=A*_F*_t(p)**_n; th=_n*(np.radians(lon)-_l0)
    return 700000+r*np.sin(th), 6600000+_r0-r*np.cos(th)
def l93_inv(x,y):
    dx=np.asarray(x)-700000.0; dy=_r0-(np.asarray(y)-6600000.0)
    r=np.hypot(dx,dy); t=(r/(A*_F))**(1/_n); th=np.arctan2(dx,dy)
    p=np.pi/2-2*np.arctan(t)
    for _ in range(8): p=np.pi/2-2*np.arctan(t*((1-_e*np.sin(p))/(1+_e*np.sin(p)))**(_e/2))
    return np.degrees(th/_n+_l0), np.degrees(p)
def convergence(lon): return np.degrees(_n*(np.radians(lon)-_l0))  # nord grille -> nord géographique
def utm(lon,lat,lon0=-3.0):
    n=F_WGS/(2-F_WGS); a=[n/2-2*n**2/3+5*n**3/16,13*n**2/48-3*n**3/5,61*n**3/240]
    AA=A/(1+n)*(1+n**2/4+n**4/64); e=2*np.sqrt(n)/(1+n)
    p=np.radians(lat); l=np.radians(np.asarray(lon)-lon0)
    t=np.sinh(np.arctanh(np.sin(p))-e*np.arctanh(e*np.sin(p)))
    xi=np.arctan2(t,np.cos(l)); et=np.arctanh(np.sin(l)/np.sqrt(1+t*t))
    E=et.copy() if hasattr(et,'copy') else et; N=xi+0
    for j,aj in enumerate(a,1):
        E=E+aj*np.cos(2*j*xi)*np.sinh(2*j*et); N=N+aj*np.sin(2*j*xi)*np.cosh(2*j*et)
    return 500000+0.9996*AA*E, 0.9996*AA*N
if __name__=='__main__':
    print('origine',l93(3.0,46.5)); x,y=l93(-0.021944,42.715833); print('Bellevue L93',x,y,'retour',l93_inv(x,y)); print('UTM30',utm(-0.021944,42.715833),'conv',convergence(-0.021944))
