// Grille de hauteurs et rayons sur cette grille, exacts sur chaque case. Aucune dépendance.
#pragma once
#include "bruit.h"
#include <cstring>
#include <map>
typedef std::map<std::string,std::string> Args;
struct Rng{uint64_t s;Rng(uint64_t a):s(a*0x9E3779B97F4A7C15ull+0x1234567ull){f();f();}float f(){s^=s<<13;s^=s>>7;s^=s<<17;return ((s*0x2545F4914F6CDD1Dull)>>40)*(1.f/16777216.f);}};
const float PI=3.14159265f;
// ---------- grille de hauteurs + pyramide de maxima
struct Grille{int n;float pas,x0,y1;std::vector<float>h;std::vector<std::vector<float>>mx;std::vector<int>mn;float tx0=1,tx1=-1,ty0=1,ty1=-1;
 float at(int i,int j)const{return h[(size_t)j*n+i];}
 void bati(){int m=n-1;std::vector<float>a((size_t)m*m);for(int j=0;j<m;j++)for(int i=0;i<m;i++){float v=std::max(std::max(at(i,j),at(i+1,j)),std::max(at(i,j+1),at(i+1,j+1)));if(tx1>tx0&&i*pas+x0>=tx0-.1f&&(i+1)*pas+x0<=tx1+.1f&&y1-j*pas<=ty1+.1f&&y1-(j+1)*pas>=ty0-.1f)v=-1e9f;a[(size_t)j*m+i]=v;}mx.push_back(a);mn.push_back(m);
  while(m>1){int k=(m+1)/2;std::vector<float>b((size_t)k*k,-1e9f);auto&p=mx.back();for(int j=0;j<m;j++)for(int i=0;i<m;i++){float&q=b[(size_t)(j/2)*k+i/2];q=std::max(q,p[(size_t)j*m+i]);}mx.push_back(b);mn.push_back(k);m=k;}}
 float haut(float x,float y)const{float a=(x-x0)/pas,b=(y1-y)/pas;int i=std::min(std::max((int)a,0),n-2),j=std::min(std::max((int)b,0),n-2);float u=a-i,v=b-j;return mix(mix(at(i,j),at(i+1,j),u),mix(at(i,j+1),at(i+1,j+1),u),v);}
 V nor(float x,float y,float e)const{float gx=(haut(x+e,y)-haut(x-e,y))/(2*e),gy=(haut(x,y+e)-haut(x,y-e))/(2*e);return norm(V(-gx,-gy,1));}
 bool tir(V o,V d,float tmin,float tmax,float&th)const{ // repere grille : u=(x-x0)/pas, w=(y1-y)/pas
  float ox=(o.x-x0)/pas,oy=(y1-o.y)/pas,dx=d.x/pas,dy=-d.y/pas;if(std::fabs(dx)<1e-5f)dx=dx<0?-1e-5f:1e-5f;if(std::fabs(dy)<1e-5f)dy=dy<0?-1e-5f:1e-5f;float ix=1/dx,iy=1/dy;int m=n-1;
  float t0=tmin,t1=tmax;{float a=(0-ox)*ix,b=(m-ox)*ix;if(a>b)std::swap(a,b);t0=std::max(t0,a);t1=std::min(t1,b);a=(0-oy)*iy;b=(m-oy)*iy;if(a>b)std::swap(a,b);t0=std::max(t0,a);t1=std::min(t1,b);}
  if(t0>=t1)return false;int L=std::min((int)mx.size()-1,6);float t=t0;int sx=dx>0,sy=dy>0;
  int it=0;while(t<t1&&it++<6000){float e=1e-5f*(1+t);float px=ox+dx*(t+e),py=oy+dy*(t+e);int i=(int)std::floor(px),j=(int)std::floor(py);if(i<0||j<0||i>=m||j>=m)return false;
   int ci=i>>L,cj=j>>L;float ex=((ci+sx)<<L),ey=((cj+sy)<<L);float te=std::min((ex-ox)*ix,(ey-oy)*iy);te=std::min(std::max(te,t+e),t1);
   float zt=o.z+d.z*(d.z<0?te:t);float mxv=mx[L][(size_t)cj*mn[L]+ci];
   if(zt>mxv){t=te;if(L<(int)mx.size()-1&&L<9)L++;continue;}
   if(L>0){L--;continue;}
   {float a=at(i,j),b=at(i+1,j)-a,cc=at(i,j+1)-a,dd=at(i+1,j+1)-a-b-cc;float u0=(ox-i)+dx*t,v0=(oy-j)+dy*t;
    float A=-dd*dx*dy,Bq=d.z-b*dx-cc*dy-dd*(u0*dy+v0*dx),Cq=(o.z-a)+d.z*t-b*u0-cc*v0-dd*u0*v0;float r=-2e30f;
    float lo=std::max(-2*e,tmin-t),hi=te-t+2*e;auto ok=[&](float q){return q>=lo&&q<=hi;};
    if(std::fabs(A)<1e-9f){float q=-Cq/(Bq==0?1e-12f:Bq);if(ok(q))r=q;}else{float di=Bq*Bq-4*A*Cq;if(di>=0){float s=std::sqrt(di);float q=-.5f*(Bq+(Bq<0?-s:s));float q1=q/A,q2=Cq/(q==0?1e-20f:q);if(q1>q2)std::swap(q1,q2);if(ok(q1))r=q1;else if(ok(q2))r=q2;}}
    if(r>-1e30f&&mxv>-1e8f){th=t+r;return true;}}
   t=te;if(L<2)L++;}
  return false;}
};
static void base(V n,V&a,V&b){V u=std::fabs(n.z)<.9f?V(0,0,1):V(1,0,0);a=norm(cross(u,n));b=cross(n,a);}
