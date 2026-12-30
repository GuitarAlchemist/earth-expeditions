// Rendu logiciel independant : lancer de rayons sur le relief, arbres et herbe en triangles instancies,
// ciel de Rayleigh/Mie/ozone, brume et cascade en volume. Aucune dependance.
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
// ---------- triangles, BVH, instances
struct Tri{V a,b,c;uint32_t m;};
struct Bo{V lo{1e9f},hi{-1e9f};void p(V q){lo={std::min(lo.x,q.x),std::min(lo.y,q.y),std::min(lo.z,q.z)};hi={std::max(hi.x,q.x),std::max(hi.y,q.y),std::max(hi.z,q.z)};}void b(const Bo&o){p(o.lo);p(o.hi);}float sa()const{V d=hi-lo;return d.x<0?0:d.x*d.y+d.y*d.z+d.z*d.x;}};
struct Noeud{Bo b;int g,n;}; // n>0 feuille [g,g+n) ; sinon enfants g,g+1
struct Bvh{std::vector<Noeud>N;std::vector<int>id;
 void bati(const std::vector<Bo>&P){int n=P.size();id.resize(n);for(int i=0;i<n;i++)id[i]=i;N.reserve(2*n+2);N.push_back({});if(n)rec(0,0,n,P);}
 void rec(int k,int s,int e,const std::vector<Bo>&P){Bo b,cb;for(int i=s;i<e;i++){b.b(P[id[i]]);cb.p((P[id[i]].lo+P[id[i]].hi)*.5f);}N[k].b=b;if(e-s<=3){N[k].g=s;N[k].n=e-s;return;}
  float best=1e30f;int ax=-1,bs=0;for(int a=0;a<3;a++){float lo=(&cb.lo.x)[a],hi=(&cb.hi.x)[a];if(hi-lo<1e-7f)continue;Bo bb[12];int c[12]={};for(int i=s;i<e;i++){float q=((&P[id[i]].lo.x)[a]+(&P[id[i]].hi.x)[a])*.5f;int j=std::min(11,(int)(12*(q-lo)/(hi-lo)));bb[j].b(P[id[i]]);c[j]++;}
   float ra[12];int rc[12];Bo r;int cc=0;for(int j=11;j>0;j--){r.b(bb[j]);cc+=c[j];ra[j]=r.sa();rc[j]=cc;}Bo l;cc=0;for(int j=0;j<11;j++){l.b(bb[j]);cc+=c[j];if(!cc||!rc[j+1])continue;float co=l.sa()*cc+ra[j+1]*rc[j+1];if(co<best){best=co;ax=a;bs=j;}}}
  int m;if(ax<0)m=(s+e)/2;else{float lo=(&cb.lo.x)[ax],hi=(&cb.hi.x)[ax];m=std::partition(id.begin()+s,id.begin()+e,[&](int i){float q=((&P[i].lo.x)[ax]+(&P[i].hi.x)[ax])*.5f;return std::min(11,(int)(12*(q-lo)/(hi-lo)))<=bs;})-id.begin();if(m==s||m==e)m=(s+e)/2;}
  int g=N.size();N.push_back({});N.push_back({});N[k].g=g;N[k].n=0;rec(g,s,m,P);rec(g+1,m,e,P);}
 template<class F>void tir(V o,V d,float tmin,float&tm,F f)const{if(N.empty()||id.empty())return;V iv(1/(std::fabs(d.x)<1e-12f?1e-12f:d.x),1/(std::fabs(d.y)<1e-12f?1e-12f:d.y),1/(std::fabs(d.z)<1e-12f?1e-12f:d.z));
  auto bx=[&](const Bo&b){float a=(b.lo.x-o.x)*iv.x,c=(b.hi.x-o.x)*iv.x;float t0=std::min(a,c),t1=std::max(a,c);a=(b.lo.y-o.y)*iv.y;c=(b.hi.y-o.y)*iv.y;t0=std::max(t0,std::min(a,c));t1=std::min(t1,std::max(a,c));a=(b.lo.z-o.z)*iv.z;c=(b.hi.z-o.z)*iv.z;t0=std::max(t0,std::min(a,c));t1=std::min(t1,std::max(a,c));t0=std::max(t0,tmin);return t0<=std::min(t1,tm)?t0:1e30f;};
  int st[64],sp=0;float sd[64];int k=0;if(bx(N[0].b)>1e29f)return;
  while(1){const Noeud&q=N[k];if(q.n){for(int i=q.g;i<q.g+q.n;i++)if(f(id[i]))return;}else{float a=bx(N[q.g].b),b=bx(N[q.g+1].b);int c=q.g,e=q.g+1;if(b<a){std::swap(a,b);std::swap(c,e);}if(a<1e29f){if(b<1e29f){st[sp]=e;sd[sp++]=b;}k=c;continue;}}
   do{if(!sp)return;k=st[--sp];}while(sd[sp]>tm);}}
};
struct Proto{std::vector<Tri>t;Bvh b;Bo bo;void fin(){std::vector<Bo>P;for(auto&q:t){Bo x;x.p(q.a);x.p(q.b);x.p(q.c);bo.b(x);P.push_back(x);}b.bati(P);}};
struct Inst{V o;float s,c,si;int p;float te;V up;};// rotation z, echelle, puis inclinaison (cisaillement par la pente)
struct Foret{std::vector<Proto>P;std::vector<Inst>I;Bvh b;
 void fin(){std::vector<Bo>B;for(auto&i:I){Bo x,p=P[i.p].bo;for(int k=0;k<8;k++)x.p(monde(i,V(k&1?p.hi.x:p.lo.x,k&2?p.hi.y:p.lo.y,k&4?p.hi.z:p.lo.z)));B.push_back(x);}b.bati(B);}
 static V monde(const Inst&i,V q){V r(i.s*(q.x*i.c-q.y*i.si),i.s*(q.x*i.si+q.y*i.c),i.s*q.z);r.z+=i.up.x*r.x+i.up.y*r.y;return r+i.o;} // up.x/up.y = pente locale
 bool tir(V o,V d,float tmin,float&tm,int&in,int&tr,bool any)const{bool h=false;b.tir(o,d,tmin,tm,[&](int k){const Inst&i=I[k];V p=o-i.o,e=d;p.z-=i.up.x*p.x+i.up.y*p.y;e.z-=i.up.x*e.x+i.up.y*e.y;float is=1/i.s;V q((p.x*i.c+p.y*i.si)*is,(-p.x*i.si+p.y*i.c)*is,p.z*is),f((e.x*i.c+e.y*i.si)*is,(-e.x*i.si+e.y*i.c)*is,e.z*is);
   const Proto&P0=P[i.p];P0.b.tir(q,f,tmin,tm,[&](int t){const Tri&T=P0.t[t];V e1=T.b-T.a,e2=T.c-T.a,pv=cross(f,e2);float de=dot(e1,pv);if(std::fabs(de)<1e-14f)return false;float id=1/de;V tv=q-T.a;float u=dot(tv,pv)*id;if(u<0||u>1)return false;V qv=cross(tv,e1);float v=dot(f,qv)*id;if(v<0||u+v>1)return false;float t0=dot(e2,qv)*id;if(t0>tmin&&t0<tm){tm=t0;in=k;tr=t;h=true;return any;}return false;});return h&&any;});return h;}
 V nor(int in,int tr)const{const Inst&i=I[in];const Tri&T=P[i.p].t[tr];return norm(cross(monde(i,T.b)-monde(i,T.a),monde(i,T.c)-monde(i,T.a)));}
};
// materiaux des triangles : 1 ecorce, 2 aiguilles, 3 feuilles, 4 herbe, 5 pierre, 6 fleur jaune, 7 fleur blanche, 8 iris, 9 genevrier, 10 herbe seche
static void feuille(Proto&p,Rng&r,V c,V dir,float l,float w,uint32_t m){V s=norm(cross(dir,norm(V(r.f()-.5f,r.f()-.5f,r.f()-.3f))));p.t.push_back({c-s*w,c+s*w,c+dir*l,m});}
Proto sapin(int g,bool crochet,float fi=1){Rng r(g*97+5);Proto p;float H=1,R=crochet?.25f+.08f*r.f():.17f+.05f*r.f();V ax(.03f*(r.f()-.5f),.03f*(r.f()-.5f),1);
 for(int k=0;k<6;k++){float a=k*PI/3,b=a+PI/3,q=.013f;V A(q*std::cos(a),q*std::sin(a),-.03f),B(q*std::cos(b),q*std::sin(b),-.03f);p.t.push_back({A,B,ax*H,1});}
 float z=crochet?.14f:.05f;int et=0;while(z<.985f){float f=1-(z-.05f)/.95f;float L0=R*std::pow(f,crochet?.6f:.85f)*(crochet?.75f+.5f*r.f():.88f+.24f*r.f())+.012f;int nb=crochet?4+(int)(3*r.f()):6+(int)(4*r.f());float ph=r.f()*6.28f;
  for(int k=0;k<nb;k++){if(r.f()<(crochet?.2f:.06f))continue;float a=ph+k*6.2832f/nb+.5f*(r.f()-.5f),L=L0*(.7f+.45f*r.f());V d(std::cos(a),std::sin(a),0);float tomb=crochet?.15f-.25f*(r.f()):-.38f*f-.05f;float leve=crochet?.45f:.35f;V b0=ax*z;int ns=std::max(3,(int)(L/.013f*fi));
   for(int s=0;s<ns;s++){float t=(s+.4f)/ns;if(crochet&&t<.25f)continue;V q=b0+d*(L*t)+V(0,0,L*(tomb*t+leve*t*t*.8f));float w=(crochet?.33f:.36f)*L*(1-t*.75f)*(t<.2f?t*5:1)+.008f;int nn=(int)(5*fi);for(int m=0;m<nn;m++){float sd=(m&1)?1:-1;V la=V(-d.y,d.x,0)*sd;V di=norm(la*(.7f+.5f*r.f())+d*(.5f+.5f*r.f())+V(0,0,(crochet?.5f:-.22f)+.45f*(r.f()-.5f)));V o=q+la*(w*.45f*r.f())+V(0,0,.008f*(r.f()-.5f));feuille(p,r,o,di,(w*(.45f+.45f*r.f())+.006f)/std::sqrt(fi),(.0052f+.003f*r.f())/(fi*1.25f-.25f),2);}}}
  z+=(crochet?.05f:.031f)*(.75f+.5f*r.f())*(.55f+.6f*f);et++;}
 p.fin();return p;}
Proto feuillu(int g,float fi=1){Rng r(g*131+9);Proto p;for(int k=0;k<6;k++){float a=k*PI/3,b=a+PI/3,q=.018f;p.t.push_back({V(q*std::cos(a),q*std::sin(a),-.03f),V(q*std::cos(b),q*std::sin(b),-.03f),V(0,0,.75f),1});}
 int nl=26;for(int l=0;l<nl;l++){float z=.3f+.62f*std::pow(r.f(),.8f);float am=.30f*std::sqrt(std::max(0.f,1-std::pow((z-.52f)/.46f,2.f)));float a=r.f()*6.28f,q=am*std::sqrt(r.f());V c(q*std::cos(a),q*std::sin(a),z);float R=.075f+.065f*r.f();
  for(int k=0;k<520*fi*fi;k++){V d=norm(V(r.f()-.5f,r.f()-.5f,r.f()-.5f));float e=R*(.62f+.42f*std::pow(r.f(),.5f))*(1+.35f*vn(d.x*3+l*9,d.y*3,d.z*3));V o=c+V(d.x,d.y,d.z*.72f)*e;V di=norm(d+V(r.f()-.5f,r.f()-.5f,r.f()-.8f)*1.3f);feuille(p,r,o,di,(.012f+.01f*r.f())/fi,(.0055f+.003f*r.f())/fi,3);}}
 p.fin();return p;}
Proto touffe(int g){Rng r(g*71+3);Proto p; // 1 m x 1 m, hauteur en metres
 int nb=2600;for(int k=0;k<nb;k++){float x=(r.f()-.5f)*1.15f,y=(r.f()-.5f)*1.15f;float n=vn(x*4+g*11,y*4,3);if(r.f()>.62f+.5f*n)continue;float h=(.045f+.075f*r.f()*r.f()+.05f*std::max(0.f,n))*(1);float a=r.f()*6.28f;V le(std::cos(a),std::sin(a),0);float pen=.25f+.8f*r.f();V s(-le.y,le.x,0);float w=.0016f+.0014f*r.f();V b(x,y,-.01f),m=b+V(le.x*h*pen*.35f,le.y*h*pen*.35f,h*.62f),t=b+V(le.x*h*pen,le.y*h*pen,h*(1-.25f*pen));uint32_t mt=r.f()<.07f?10:4;p.t.push_back({b-s*w,b+s*w,m+s*w*.8f,mt});p.t.push_back({b-s*w,m+s*w*.8f,m-s*w*.8f,mt});p.t.push_back({m-s*w*.8f,m+s*w*.8f,t,mt});}
 // plantes basses a feuilles larges
 for(int k=0;k<26;k++){float x=(r.f()-.5f),y=(r.f()-.5f);for(int q=0;q<7;q++){float a=r.f()*6.28f;feuille(p,r,V(x,y,.008f),norm(V(std::cos(a),std::sin(a),.35f+.5f*r.f())),.03f+.03f*r.f(),.008f,4);}}
 int nf=g%4==0?9:(g%4==1?5:0);uint32_t mf=g%4==0?6:7;for(int k=0;k<nf;k++){float x=(r.f()-.5f),y=(r.f()-.5f),h=.07f+.08f*r.f();for(int q=0;q<6;q++){float a=q*1.047f;feuille(p,r,V(x,y,h),V(std::cos(a),std::sin(a),.25f),.009f,.0038f,mf);}p.t.push_back({V(x-.001f,y,0),V(x+.001f,y,0),V(x,y,h),4});}
 p.fin();return p;}
Proto iris(int g){Rng r(g*31+3);Proto p;for(int k=0;k<9;k++){float x=.35f*(r.f()-.5f),y=.35f*(r.f()-.5f),h=.28f+.15f*r.f();p.t.push_back({V(x-.003f,y,0),V(x+.003f,y,0),V(x+.01f,y,h),4});for(int q=0;q<3;q++){float a=r.f()*6.28f;feuille(p,r,V(x,y,0),norm(V(std::cos(a)*.25f,std::sin(a)*.25f,1)),.22f+.1f*r.f(),.0045f,4);}for(int q=0;q<6;q++){float a=q*1.047f+r.f();feuille(p,r,V(x+.01f,y,h),norm(V(std::cos(a),std::sin(a),q&1?.9f:-.25f)),.036f,.011f,8);}}p.fin();return p;}
Proto pierre(int g,bool bloc){Rng r(g*53+1);Proto p;int n=44,m=28;auto P=[&](int i,int j){float a=(i%n)*2*PI/n,b=PI*j/m;V d(std::sin(b)*std::cos(a),std::sin(b)*std::sin(a),std::cos(b));
  float e=1;for(int k=0;k<(bloc?16:13);k++){Rng q(g*1000+k*17+1);V nn=norm(V(q.f()-.5f,q.f()-.5f,(q.f()-.5f)*.8f));if(k<2)nn=V(0,0,k?1:-1);float h=k<2?.42f+.2f*q.f():.55f+.35f*q.f();float c=dot(d,nn);if(c>.05f)e=std::min(e,h/c);}
  e*=1+.22f*fbm(d.x*1.7f+g,d.y*1.7f,d.z*1.7f,4)+.05f*fbm(d.x*11+g,d.y*11,d.z*11,2);return V(d.x*e,d.y*e*(.75f+.1f*(g%4)),d.z*e);};
 for(int j=0;j<m;j++)for(int i=0;i<n;i++){V a=P(i,j),b=P(i+1,j),c=P(i,j+1),d=P(i+1,j+1);if(j)p.t.push_back({a,c,b,5});if(j<m-1)p.t.push_back({b,c,d,5});}p.fin();return p;}
Proto genevrier(int g){Rng r(g*41+3);Proto p;for(int l=0;l<9;l++){float a=r.f()*6.28f,q=.62f*std::sqrt(r.f());V c(q*std::cos(a),q*std::sin(a),.08f);float R=.24f+.2f*r.f();for(int k=0;k<900;k++){V d=norm(V(r.f()-.5f,r.f()-.5f,r.f()*.6f));V o=c+V(d.x*R,d.y*R,d.z*R*.62f)*(.75f+.3f*r.f());feuille(p,r,o,norm(d+V(r.f()-.5f,r.f()-.5f,r.f()-.2f)),.035f+.02f*r.f(),.008f,9);}}p.fin();return p;}
// ---------- atmosphere
namespace Air{const float Rg=6371e3f,Rt=6371e3f+90e3f;const V bR(5.8e-6f,13.56e-6f,33.1e-6f);float bM=3.2e-6f;const V bO(.65e-6f,1.881e-6f,.085e-6f);
 void dens(float h,float&r,float&m,float&o){h=std::max(h,0.f);r=std::exp(-h/8000);m=std::exp(-h/1300);o=std::max(0.f,1-std::fabs(h-25000)/15000);}
 V ext(float h){float r,m,o;dens(h,r,m,o);return bR*r+V(bM*1.1f*m)+bO*o;}
 float sortie(float r,float mu,bool&sol){float d=r*r*(mu*mu-1)+Rg*Rg;sol=mu<0&&d>=0;if(sol)return -r*mu-std::sqrt(d);return -r*mu+std::sqrt(std::max(0.f,r*r*(mu*mu-1)+Rt*Rt));}
 V trans(float h,float mu){float r=Rg+h;bool s;float L=sortie(r,mu,s);if(s)return V(0);V o(0);int n=48;for(int i=0;i<n;i++){float a=(float)i/n,b=(i+1.f)/n;a*=a;b*=b;float t=(a+b)*.5f*L;float hh=std::sqrt(r*r+t*t+2*r*mu*t)-Rg;o+=ext(hh)*((b-a)*L);}return vexp(o*-1.f);}
 const int TW=128,TH=64;V T[TH][TW],MS[32][32];
 V tl(float h,float mu){float a=sat((mu+.25f)/1.25f)*(TW-1),b=std::sqrt(sat(h/90e3f))*(TH-1);int i=std::min((int)a,TW-2),j=std::min((int)b,TH-2);return mix(mix(T[j][i],T[j][i+1],a-i),mix(T[j+1][i],T[j+1][i+1],a-i),b-j);}
 V ml(float h,float mu){float a=sat(mu*.5f+.5f)*31,b=std::sqrt(sat(h/90e3f))*31;int i=std::min((int)a,30),j=std::min((int)b,30);return mix(mix(MS[j][i],MS[j][i+1],a-i),mix(MS[j+1][i],MS[j+1][i+1],a-i),b-j);}
 float pR(float c){return 3/(16*PI)*(1+c*c);}float pM(float c){float g=.78f;return 3/(8*PI)*(1-g*g)*(1+c*c)/((2+g*g)*std::pow(1+g*g-2*g*c,1.5f));}
 V marche(V o,V d,V s,int n,bool ms){float r=o.z+Rg;V p(0,0,r);bool sol;float L=sortie(r,d.z,sol);V thr(1),S(0);float c=dot(d,s);for(int i=0;i<n;i++){float a=(float)i/n,b=(i+1.f)/n;a*=a;b*=b;float dt=(b-a)*L,t=(a+b)*.5f*L;V q=p+d*t;float R=len(q),h=R-Rg,mu=dot(q,s)/R;float x,y,z;dens(h,x,y,z);V e=ext(h),tt=vexp(e*-dt);V sc=(bR*(x*pR(c))+V(bM*y*pM(c)))*tl(h,mu);if(ms)sc+=(bR*x+V(bM*y))*ml(h,mu);V in(sc.x*(1-tt.x)/e.x,sc.y*(1-tt.y)/e.y,sc.z*(1-tt.z)/e.z);S+=thr*in;thr=thr*tt;}
  if(sol){V q=p+d*L;float mu=dot(q,s)/len(q);if(mu>0)S+=thr*tl(0,mu)*(.15f*mu/PI);}return S;}
 void init(){for(int j=0;j<TH;j++)for(int i=0;i<TW;i++){float b=(float)j/(TH-1);T[j][i]=trans(b*b*90e3f*.999f,(float)i/(TW-1)*1.25f-.25f);}
  par(32,[&](int j){for(int i=0;i<32;i++){float b=j/31.f,h=b*b*90e3f*.99f+1,mu=i/31.f*2-1;V s(std::sqrt(std::max(0.f,1-mu*mu)),0,mu);V L2(0),F(0);int nd=64;for(int k=0;k<nd;k++){float z=1-2*(k+.5f)/nd,ph=k*2.39996f,q=std::sqrt(1-z*z);V d(q*std::cos(ph),q*std::sin(ph),z);float r=Rg+h;bool sol;float L=sortie(r,z,sol);V thr(1);int n=20;for(int m=0;m<n;m++){float dt=L/n,t=(m+.5f)*dt;V p=V(0,0,r)+d*t;float R=len(p),hh=R-Rg;float x,y,o;dens(hh,x,y,o);V e=ext(hh),tt=vexp(e*-dt),sc=bR*x+V(bM*y);V w((1-tt.x)/e.x,(1-tt.y)/e.y,(1-tt.z)/e.z);L2+=thr*sc*w*tl(hh,dot(p,s)/R)*(1/(4*PI)/nd);F+=thr*sc*w*(1.f/nd);thr=thr*tt;}if(sol){V p=V(0,0,r)+d*L;float m2=dot(p,s)/len(p);if(m2>0)L2+=thr*tl(0,m2)*(.15f*m2/PI/nd);}}
   MS[j][i]=V(L2.x/(1-F.x),L2.y/(1-F.y),L2.z/(1-F.z));}});}
 const int CW=256,CH=192;std::vector<V>ciel;V sol,Es;float h0=1700;
 void dome(V s){sol=s;ciel.assign(CW*CH,V());Es=tl(h0,s.z);par(CH,[&](int j){float v=j/(CH-1.f)*2-1;float el=(v<0?-v*v:v*v)*PI/2;for(int i=0;i<CW;i++){float az=i*2*PI/CW;V d(std::cos(el)*std::sin(az),std::cos(el)*std::cos(az),std::sin(el));ciel[j*CW+i]=marche(V(0,0,h0),d,s,40,true);}});}
 V voir(V d){float el=std::asin(std::max(-1.f,std::min(1.f,d.z)))/(PI/2);float v=el<0?-std::sqrt(-el):std::sqrt(el);float b=(v*.5f+.5f)*(CH-1),a=std::atan2(d.x,d.y)/(2*PI)*CW;if(a<0)a+=CW;int i=(int)a%CW,j=std::min((int)b,CH-2);float u=a-(int)a,w=b-j;int k=(i+1)%CW;return mix(mix(ciel[j*CW+i],ciel[j*CW+k],u),mix(ciel[(j+1)*CW+i],ciel[(j+1)*CW+k],u),w);}
}
// ---------- scene
struct Scene{Grille p,l;std::vector<uint8_t>C,M;std::vector<float>SL;Foret F;V sol;float seuil=.1f,brume=0,bz0=1400,bz1=1700,voile=0;V amb;std::vector<V>eau;float eauQ=1;bool nu=false;
 V tex(float x,float y,int k)const{float a=std::min(std::max(x+2500,0.f),4998.9f),b=std::min(std::max(2500-y,0.f),4998.9f);int i=(int)a,j=(int)b;float u=a-i,v=b-j;const uint8_t*q=(k?M:C).data();auto g=[&](int ii,int jj){const uint8_t*t=q+((size_t)jj*5001+ii)*4;V c(t[0]/255.f,t[1]/255.f,t[2]/255.f);return k?c:c*c;};return mix(mix(g(i,j),g(i+1,j),u),mix(g(i,j+1),g(i+1,j+1),u),v);}
 float m3(float x,float y)const{int i=std::min(std::max((int)(x+2500.5f),0),5000),j=std::min(std::max((int)(2500.5f-y),0),5000);return M[((size_t)j*5001+i)*4+3]/255.f;}
 int classe(float x,float y)const{int i=std::min(std::max((int)(x+2500.5f),0),5000),j=std::min(std::max((int)(2500.5f-y),0),5000);return C[((size_t)j*5001+i)*4+3];}
 // renvoie 0 rien, 1 relief proche, 2 relief lointain, 3 instance
 int tir(V o,V d,float tmin,float tmax,float&t,int&in,int&tr)const{int r=0;t=tmax;float q;if(p.tir(o,d,tmin,t,q)){t=q;r=1;}if(l.tir(o,d,tmin,t,q)){t=q;r=2;}if(!nu&&F.tir(o,d,tmin,t,in,tr,false))r=3;return r;}
 bool ombre(V o,V d,float tmin)const{float q,t=4e4f;int a,b;if(!nu&&F.tir(o,d,tmin,t,a,b,true))return true;return p.tir(o,d,tmin,4e4f,q)||l.tir(o,d,tmin,4e4f,q);}
 // densites (1/m)
 float dBrume(V q)const{if(brume<=0||q.z<bz0||q.z>bz1)return 0;float h=(q.z-bz0)/(bz1-bz0);float n=fbm(q.x/260+3,q.y/260,q.z/90,5);float n2=fbm(q.x/900,q.y/900,q.z/500,2);float e=n*1.5f+n2*1.2f+seuil-std::fabs(h-.4f)*.95f;return brume*ss(0,.5f,e);}
 float dEau(V q)const{if(eau.empty())return 0;float s=0;int k=-1;if(q.z<=eau.front().z&&q.z>=eau.back().z-12){int a=0,b=eau.size()-1;while(b-a>1){int m=(a+b)/2;if(eau[m].z>q.z)a=m;else b=m;}k=a;}
  if(k>=0){V c=eau[k];float f=(eau.front().z-q.z)/(eau.front().z-eau.back().z);float dx=q.x-c.x,dy=q.y-c.y;float R=1.5f+4.6f*f;float r2=(dx*dx+dy*dy)/(R*R);if(r2<9){float mu=fbm(dx/(.9f+1.5f*f)+k*.0f,dy/(.9f+1.5f*f),q.z/26,4);float pa=fbm(dx/3.5f,dy/3.5f,q.z/11,3);s+=std::exp(-r2*1.6f)*std::max(0.f,.55f+1.7f*mu+.9f*pa)*(.42f-.22f*f)*eauQ;}}
  V b=eau.back();V e=q-b;float g=(e.x*e.x+e.y*e.y)/(38.f*38.f)+(e.z-8)*(e.z-8)/(e.z>8?55.f*55.f:14.f*14.f);if(g<5)s+=.016f*eauQ*std::exp(-g*1.5f)*std::max(0.f,.7f+1.5f*fbm(q.x/14,q.y/14,q.z/18,4));return s;}
};
static void base(V n,V&a,V&b){V u=std::fabs(n.z)<.9f?V(0,0,1):V(1,0,0);a=norm(cross(u,n));b=cross(n,a);}
struct Surf{V p,n,ng,a;float tr;};
bool surface(const Scene&S,int k,V o,V d,float t,int in,int tr,Surf&s){s.p=o+d*t;s.tr=0;
 if(k==3){const Inst&I=S.F.I[in];uint32_t m=S.F.P[I.p].t[tr].m;V n=S.F.nor(in,tr);if(dot(n,d)>0)n=n*-1.f;s.ng=s.n=n;float v=I.te;
  switch(m){case 1:s.a=V(.12f,.095f,.075f);break;case 2:s.a=mix(V(.030f,.058f,.022f),V(.066f,.104f,.032f),v);s.tr=.4f;break;case 3:s.a=mix(V(.055f,.115f,.024f),V(.105f,.175f,.036f),v);s.tr=.65f;break;
   case 4:{V c=S.tex(s.p.x,s.p.y,0);float h=sat((s.p.z-I.o.z)/.12f);s.a=mix(c,mix(V(.062f,.112f,.028f),V(.105f,.165f,.045f),v),.55f)*(.75f+.5f*h);s.tr=.7f;break;}
   case 5:{float q=fbm(s.p.x*2,s.p.y*2,s.p.z*2,4),q2=fbm(s.p.x*9,s.p.y*9,s.p.z*9,3);s.a=mix(V(.17f,.165f,.152f),V(.27f,.258f,.235f),sat(.5f+q+.5f*q2));float li=ss(.12f,.32f,fbm(s.p.x*5+9,s.p.y*5,s.p.z*5,3));s.a=mix(s.a,V(.20f,.195f,.165f),li*.6f*sat(n.z+.4f));V b(fbm(s.p.x*14,s.p.y*14,s.p.z*14,3),fbm(s.p.x*14+7,s.p.y*14,s.p.z*14,3),fbm(s.p.x*14,s.p.y*14+7,s.p.z*14,3));s.n=norm(n+b*.35f);break;}
   case 6:s.a=V(.62f,.45f,.03f);s.tr=.5f;break;case 7:s.a=V(.62f,.6f,.55f);s.tr=.5f;break;case 8:s.a=V(.12f,.08f,.42f);s.tr=.5f;break;case 9:s.a=mix(V(.045f,.072f,.035f),V(.085f,.115f,.06f),v);s.tr=.3f;break;case 10:s.a=mix(V(.24f,.19f,.09f),V(.32f,.26f,.13f),v);s.tr=.6f;break;default:s.a=.3f;}
  return true;}
 if(k==1){float e=std::max(.6f,t*.0007f);s.ng=S.p.nor(s.p.x,s.p.y,.6f);s.n=S.p.nor(s.p.x,s.p.y,e);s.a=S.tex(s.p.x,s.p.y,0);V m=S.tex(s.p.x,s.p.y,1);float eb=S.m3(s.p.x,s.p.y);
  float x=s.p.x,y=s.p.y,z=s.p.z;{V nl=S.p.nor(x,y,3.f);float w=ss(.70f,.42f,nl.z);m.z*=1-ss(.62f,.5f,nl.z);if(w>0){float bz=z+34*fbm(x/600,y/600,1,3)+6*fbm(x/60,y/60,2,3);float t1=vn(3,7,bz/23)*.6f+vn(9,1,bz/61)*.7f;V ro=mix(V(.262f,.256f,.246f),V(.315f,.278f,.226f),ss(.05f,.65f,t1));ro=mix(ro,V(.195f,.196f,.197f),ss(-.1f,-.7f,t1));float co=ss(.0f,.55f,fbm(x/7,y/7,z/95,4)+.35f*fbm(x/50,y/50,z/130,2));ro=ro*mix(1.08f,.55f,co*ss(.45f,.25f,nl.z));ro=ro*(1+.30f*fbm(x/9,y/9,bz/2.6f,3)+.28f*fbm(x/3.5f,y/3.5f,z/3.5f,4));float bb=z+34*fbm(x/600,y/600,1,3)+3.5f*fbm(x/70,y/70,2,3)+.5f*fbm(x/9,y/9,4,2);float jo=0;for(int q=0;q<3;q++){float ep=(q==0?3.1f:(q==1?7.3f:16.f));float u=vn(4+q*9,2,bb/ep)*vn(1,7+q*5,bb/ep*1.37f+3);float li=1-ss(.0f,q==0?.11f:.08f,std::fabs(u));jo=std::max(jo,li*ss(-.15f,.35f,fbm(x/(18.f+20*q),y/(18.f+20*q),bb/ep/5+q*3,3)));}ro=ro*(1-.55f*jo*(1-.4f*ss(2500,5000,t)))*(1+.42f*vn(5,8,bb/4.6f)*ss(-.4f,.3f,vn(x/90,y/90,bb/12)));float v=ss(.18f,.4f,m.x+.35f*fbm(x/10,y/10,z/5,3));ro=mix(ro,V(.085f,.105f,.04f),v*.7f);s.ng=norm(mix(s.ng,nl,w));s.p=s.p+nl*(1.4f*w);s.a=mix(s.a,ro,w*(m.z>.1f?1:.93f));s.n=norm(mix(s.n,nl+V(fbm(x/5,y/5,z/4,3),fbm(x/5+9,y/5,z/4,3),.9f*fbm(x/14,y/14,bz/3.2f,3))*.75f,w*.8f));}}
  // grain fin, efface avec la distance
auto bos=[&](float f,float am,float dmax,float kz){float w=am*(1-ss(dmax*.4f,dmax,t));if(w<=.001f)return;V b(fbm(x*f,y*f,z*f*kz,3),fbm(x*f+17,y*f,z*f*kz,3),fbm(x*f,y*f+31,z*f*kz,3));s.n=norm(s.n+b*w);};
  float ro=std::max(m.y,eb);
  if(ro>.02f){float ra=mix(.28f,.8f,ss(.72f,.5f,s.ng.z));bos(.35f,ra*ro,2600,m.y>.5f?2.2f:1);bos(1.4f,ra*ro,700,1);bos(6,.7f*ro,120,1);float g=fbm(x*.5f,y*.5f,z*.9f,4)*(1-ss(900,2600,t))+.8f*fbm(x*3,y*3,z*3,3)*(1-ss(100,500,t));s.a=s.a*(1+(m.y>.5f?.55f:.3f)*g*ro);if(eb>.1f){float q=ridge(x*.45f,y*.45f,2,3)-.42f,q2=vn(x*1.1f,y*1.1f,4)*vn(x*.37f+5,y*.37f,8);s.a=s.a*(1+eb*(.45f*q+1.1f*q2)*(1-.6f*ss(1200,3000,t)));}}
  if(m.x>.02f){bos(.9f,.45f*m.x,400,1);bos(5,.8f*m.x,60,1);float g=fbm(x*.22f,y*.22f,3,4)+.8f*fbm(x*2.3f,y*2.3f,5,4)*(1-ss(80,400,t));s.a=s.a*(1+.5f*g*m.x);if(t<70)s.a=s.a*mix(.55f,1,ss(25,60,t));}
  if(m.z>.02f)bos(.3f,.18f*m.z,1500,1);
  if(dot(s.n,d)>0)s.n=s.ng;return true;}
 s.ng=s.n=S.l.nor(s.p.x,s.p.y,16);float a=(s.p.x+15000)/30,b=(15000-s.p.y)/30;a+=.9f*fbm(s.p.x/40,s.p.y/40,1,3);b+=.9f*fbm(s.p.x/40,s.p.y/40,5,3);int i=std::min(std::max((int)a,0),999),j=std::min(std::max((int)b,0),999);float u=sat(a-i),w=sat(b-j);auto q=[&](int ii,int jj){const float*c=&S.SL[((size_t)jj*1001+ii)*4];return V(c[0],c[1],c[2]);};s.a=mix(mix(q(i,j),q(i+1,j),u),mix(q(i,j+1),q(i+1,j+1),u),w)*(1+.25f*vn(s.p.x/90,s.p.y/90,(s.p.z+15*fbm(s.p.x/200,s.p.y/200,0,2))/6)*ss(.85f,.65f,s.n.z));if(s.a.x<.002f)s.a=s.p.z>2300?V(.3f,.28f,.25f):V(.07f,.09f,.04f);s.a=V(std::min(s.a.x,.8f),std::min(s.a.y,.8f),std::min(s.a.z,.8f));return true;}
V soleil(const Scene&S,Rng&r){V a,b;base(S.sol,a,b);float q=.00465f*std::sqrt(r.f()),p=6.2832f*r.f();return norm(S.sol+a*(q*std::cos(p))+b*(q*std::sin(p)));}
V eclaire(const Scene&S,const Surf&s,V d,Rng&r,int prof){V L(0);float eps=.015f+len(s.p)*1e-6f;V po=s.p+s.ng*eps;
 if(S.sol.z>-.02f){V l=soleil(S,r);float c=dot(s.n,l),cg=dot(s.ng,l);if(c>0&&cg>0){if(!S.ombre(po,l,.01f))L+=s.a*Air::Es*(c/PI);}else if(s.tr>0&&cg<0){if(!S.ombre(s.p-s.ng*eps,l,.01f))L+=s.a*Air::Es*(s.tr*-c/PI);}}
 V a,b;V n=s.n;bool tv=s.tr>0&&r.f()<.5f*s.tr;if(tv)n=n*-1.f;base(n,a,b);float u=r.f(),p=6.2832f*r.f(),q=std::sqrt(u);V w=norm(a*(q*std::cos(p))+b*(q*std::sin(p))+n*std::sqrt(1-u));if(!tv&&dot(w,s.ng)<0)w=w-s.ng*(2*dot(w,s.ng));V o=tv?s.p-s.ng*eps:po;
 float t;int in,tr;int k=S.tir(o,w,.01f,3e4f,t,in,tr);if(!k)L+=s.a*Air::voir(w);else{Surf q2;surface(S,k,o,w,t,in,tr,q2);V e=prof>0?eclaire(S,q2,w,r,prof-1):q2.a*S.amb*.35f;float m=std::max(e.x,std::max(e.y,e.z)),lim=6*S.amb.z;if(m>lim)e=e*(lim/m);L+=s.a*e;}
 return L;}
#ifndef SANS_MAIN
int main(int ac,char**av){Args A;for(int i=1;i+1<ac;i+=2)A[av[i]]=av[i+1];auto f=[&](const char*k,float d){return A.count(k)?(float)atof(A[k].c_str()):d;};
 int W=f("w",1920),Hh=f("h",1080),spp=f("spp",32);Scene S;S.nu=f("nu",0)>0;int lod=f("lod",0);
 S.p.n=5001;S.p.pas=1;S.p.x0=-2500;S.p.y1=2500;S.p.h=lire<float>("data/"+(A.count("relief")?A["relief"]:std::string("dessin"))+"_h.f32",5001*5001);
 if(lod>0){int k=1<<lod;int m=5000/k;Grille g;g.n=m+1;g.pas=k;g.x0=-2500;g.y1=2500;g.h.resize((size_t)(m+1)*(m+1));for(int j=0;j<=m;j++)for(int i=0;i<=m;i++)g.h[(size_t)j*(m+1)+i]=S.p.at(i*k,j*k);S.p=g;}
 S.l.n=2001;S.l.pas=15;S.l.x0=-15000;S.l.y1=15000;S.l.h=lire<float>("data/loin_15m.f32",2001*2001);S.l.tx0=-2490;S.l.tx1=2490;S.l.ty0=-2490;S.l.ty1=2490;
 S.C=lire<uint8_t>("data/dessin_teinte.u8",5001*(size_t)5001*4);S.M=lire<uint8_t>("data/dessin_matiere.u8",5001*(size_t)5001*4);S.SL=lire<float>("data/s2_loin.f32",1001*1001*4);
 S.p.bati();S.l.bati();
 float az=f("saz",140)*PI/180,el=f("sel",60)*PI/180;S.sol=V(std::cos(el)*std::sin(az),std::cos(el)*std::cos(az),std::sin(el));Air::bM*=f("trouble",1);Air::init();
 V o(f("x",0)+.37f,f("y",0)+.41f,0);float eye=f("oeil",1.7f);o.z=S.p.haut(o.x,o.y)+eye;Air::h0=o.z;Air::dome(S.sol);
 {Rng r(3);V s(0);for(int i=0;i<4000;i++){float u=r.f(),p=6.2832f*r.f(),q=std::sqrt(u);s+=Air::voir(V(q*std::cos(p),q*std::sin(p),std::sqrt(1-u)));}S.amb=s/4000.f;S.amb+=Air::Es*(std::max(0.f,S.sol.z)*.25f/PI);}
 S.brume=f("brume",0);S.seuil=f("seuil",.1f);S.bz0=f("bz0",1400);S.bz1=f("bz1",1700);
 // cascade : du haut vers le bas, le long de la plus grande pente, puis chute libre (jamais dans la roche)
 if(f("eau",1)>0){V A0(f("cx",0),f("cy",0),0),B0(f("fx",0),f("fy",0),0);V d=B0-A0;float Lg=len(d);d=d/Lg;std::vector<V>e;float z0=-1e9f;for(float s=-6;s<6;s+=.5f)z0=std::max(z0,S.p.haut(A0.x+d.x*s,A0.y+d.y*s));float z1=S.p.haut(B0.x,B0.y);float s=0;for(float z=z0;z>z1;z-=1){while(s<Lg&&S.p.haut(A0.x+d.x*s,A0.y+d.y*s)>z-.6f)s+=.25f;s+=.004f;V q=A0+d*(s+.8f);q.z=z;e.push_back(q);}S.eau=e;S.eauQ=f("debit",1);
  fprintf(stderr,"cascade %.0f m -> %.0f m (%.0f m)\n",z0,z1,z0-z1);}
 // --- vegetation et pierres
 int np=0;if(!S.nu){Foret&F=S.F;for(int i=0;i<4;i++)F.P.push_back(sapin(i,false));for(int i=0;i<4;i++)F.P.push_back(sapin(i+9,true));for(int i=0;i<3;i++)F.P.push_back(feuillu(i));for(int i=0;i<8;i++)F.P.push_back(touffe(i));for(int i=0;i<2;i++)F.P.push_back(iris(i));for(int i=0;i<8;i++)F.P.push_back(pierre(i,i>3));for(int i=0;i<3;i++)F.P.push_back(genevrier(i));for(int i=0;i<2;i++)F.P.push_back(sapin(i+30,false,2.6f));for(int i=0;i<2;i++)F.P.push_back(sapin(i+40,true,2.6f));F.P.push_back(feuillu(7,3));
  Rng r(11);auto pose=[&](float x,float y,int p,float s,float enf,bool pente){Inst i;float a=r.f()*6.2832f;i.c=std::cos(a);i.si=std::sin(a);i.s=s;i.p=p;i.te=r.f();i.o=V(x,y,S.p.haut(x,y)-enf);i.up=V(0);if(pente){V n=S.p.nor(x,y,.8f);i.up=V(-n.x/n.z,-n.y/n.z,0);}F.I.push_back(i);};
  // arbres : la ou WorldCover dit "arbres" ; place, taille et espece tirees au sort
  {FILE*f0=fopen("data/arbres.f32","rb");fseek(f0,0,SEEK_END);size_t n=ftell(f0)/16;fclose(f0);auto T=lire<float>("data/arbres.f32",n*4);for(size_t q=0;q<n;q++){float X=T[q*4]+1.2f*(r.f()-.5f),Y=T[q*4+1]+1.2f*(r.f()-.5f),hh0=T[q*4+2];int cl=(int)T[q*4+3];float dc=std::hypot(X-o.x,Y-o.y);if(dc<f("clair",14))continue;float z=S.p.haut(X,Y);bool feu=cl==4||(cl==5&&r.f()<.5f);int p;if(feu)p=8+(int)(3*r.f());else p=(z>1800?r.f()<.8f:r.f()<.25f)?4+(int)(4*r.f()):(int)(4*r.f());if(dc<260)p=p<4?30+(p&1):(p<8?32+(p&1):34);pose(X,Y,p,hh0,.15f,false);np++;}}
  // genevriers en taches
  for(float y=-2495;y<2495;y+=4)for(float x=-2495;x<2495;x+=4){float X=x+4*r.f(),Y=y+4*r.f();float dc=std::hypot(X-o.x,Y-o.y);if(dc>700||dc<6)continue;int c=S.classe(X,Y);if(c==3||c==4)continue;V m=S.tex(X,Y,1);if(m.x<.4f)continue;if(fbm(X/28+5,Y/28,1,3)<.2f||r.f()>.4f)continue;pose(X,Y,27+(int)(3*r.f()),.7f+1.1f*r.f(),.05f,true);}
  // pierres : par groupes, beaucoup de petites pour peu de grosses, enfoncees
  for(float y=-2495;y<2495;y+=3)for(float x=-2495;x<2495;x+=3){float dc=std::hypot(x-o.x,y-o.y);if(dc>150)continue;float X=x+3*r.f(),Y=y+3*r.f();V m=S.tex(X,Y,1);V no=S.p.nor(X,Y,3);float eb=S.m3(X,Y);float n=fbm(X/17+2,Y/17,7,3)+.5f*fbm(X/90,Y/90,3,2);float pr=eb>.6f&&no.z>.72f?.25f+1.1f*n:(m.x>.3f?ss(.38f,.6f,n)*.05f:0);if(m.y>.4f||m.z>.3f)pr=0;int nb=dc<120?3:1;for(int k=0;k<nb;k++){if(r.f()>pr)continue;float ta=.11f*std::pow(1-r.f()*.998f,-.62f);if(dc<120&&k)ta*=.5f;ta=std::min(ta,.42f);if(dc>250&&ta<.3f)continue;float a=X+3*r.f()*(k>0),b=Y+3*r.f()*(k>0);if(std::hypot(a-o.x,b-o.y)<2.5f+ta*2)continue;pose(a,b,19+(int)(8*r.f()),ta,ta*(.12f+.25f*r.f()),true);}}
  // herbe pres de l'oeil
  float Rh=f("herbe",70);for(float y=-Rh;y<Rh;y+=.62f)for(float x=-Rh;x<Rh;x+=.62f){float X=o.x+x+.3f*r.f(),Y=o.y+y+.3f*r.f(),dc=std::hypot(X-o.x,Y-o.y);if(dc>Rh)continue;V m=S.tex(X,Y,1);if(m.x<.25f+.4f*r.f())continue;float n=fbm(X/6,Y/6,4,3);int p=11+(int)(8*r.f());if((p==11||p==15)&&n<.05f)p=13;pose(X,Y,p,(.55f+.4f*r.f()+.6f*n)*(1-.55f*ss(Rh*.6f,Rh,dc)),0,true);if(n>.24f&&r.f()<.05f&&dc>3)pose(X,Y,17+(int)(2*r.f()),.8f+.4f*r.f(),0,true);}
  F.fin();size_t tt=0;for(auto&p:F.P)tt+=p.t.size();fprintf(stderr,"%d arbres, %zu instances, %zu triangles de modeles\n",np,F.I.size(),tt);}
 // --- camera
 float ca=f("az",170)*PI/180,ce=f("el",5)*PI/180,fv=std::tan(f("fov",60)*PI/360);V D(std::cos(ce)*std::sin(ca),std::cos(ce)*std::cos(ca),std::sin(ce)),Rr=norm(cross(D,V(0,0,1))),U=cross(Rr,D);{float ro=f("roulis",0)*PI/180;V a=Rr*std::cos(ro)+U*std::sin(ro);U=U*std::cos(ro)-Rr*std::sin(ro);Rr=a;}
 std::vector<V>img(W*(size_t)Hh);std::vector<float>dep(W*(size_t)Hh,0),aZ(W*(size_t)Hh),aV(W*(size_t)Hh);std::vector<V>aA(W*(size_t)Hh),aN(W*(size_t)Hh),aT(W*(size_t)Hh),aL(W*(size_t)Hh);
 par(Hh,[&](int j){for(int i=0;i<W;i++){V s(0),sa(0),sn(0),sT(0),sV(0);float l2=0,dd=0;Rng r((uint64_t)j*W+i+1);
  for(int k=0;k<spp;k++){float fx=(k%8+r.f())/8,fy=((k/8)%std::max(1,spp/8)+r.f())/std::max(1,spp/8);float x=(i+fx)/W*2-1,y=1-(j+fy)/Hh*2;V d=norm(D+Rr*(x*fv)+U*(y*fv*Hh/W));V L,alb(1),nn(0);float t;int in,tr;int q=S.tir(o,d,.05f,4e4f,t,in,tr);if(k==0)dep[(size_t)j*W+i]=q?t:0;
   // volumes : transmission calculee en entier, lumiere diffusee estimee en un point tire au sort (couche a part, lissee a part)
   float te=q?t:4e4f;V Tv(1),Lv(0);
   if(S.brume>0||!S.eau.empty()){float ta=0,wt=0;V ps(0);int pt=0;
    auto pas=[&](float a,float b,int n,int ty){float dt=(b-a)/n,j0=r.f();for(int m=0;m<n;m++){float u=a+(m+j0)*dt;V p=o+d*u;float x=(ty?S.dEau(p):S.dBrume(p))*dt;if(x<=0)continue;float w=std::exp(-ta)*(1-std::exp(-x));ta+=x;wt+=w;if(r.f()*wt<w){ps=p;pt=ty;}}};
    float ea=1e30f,eb=0;if(!S.eau.empty()){V lo=S.eau.back()-V(80,80,40),hi=S.eau.front()+V(25,25,3);for(auto&e:{S.eau.front(),S.eau.back()}){lo.x=std::min(lo.x,e.x-80);lo.y=std::min(lo.y,e.y-80);hi.x=std::max(hi.x,e.x+80);hi.y=std::max(hi.y,e.y+80);}float a=0,b=te;for(int c=0;c<3;c++){float dd=(&d.x)[c],oo=(&o.x)[c];float u=((&lo.x)[c]-oo)/dd,v=((&hi.x)[c]-oo)/dd;if(u>v)std::swap(u,v);a=std::max(a,u);b=std::min(b,v);}if(a<b){ea=a;eb=b;}}
    if(S.brume>0){float a=0,b=std::min(te,9000.f);if(std::fabs(d.z)>1e-6f){float u=(S.bz0-o.z)/d.z,v=(S.bz1-o.z)/d.z;if(u>v)std::swap(u,v);a=std::max(a,u);b=std::min(b,v);}if(a<b)pas(a,b,40,0);}
    if(eb>ea)pas(ea,eb,(int)std::min(90.f,(eb-ea)/1.6f+2),1);
    if(wt>1e-4f){Tv=V(std::exp(-ta));V l=soleil(S,r);float c=dot(d,S.sol);float g=pt?.6f:.7f;float ph=(1-g*g)/(4*PI*std::pow(1+g*g-2*g*c,1.5f))*.55f+.45f/(4*PI);V e0=S.ombre(ps,l,.5f)?V(0):Air::Es*(ph*1.9f);
     float z=1-2*r.f(),pp=6.2832f*r.f(),qq=std::sqrt(1-z*z);V w(qq*std::cos(pp),qq*std::sin(pp),z);float t2;int a2,b2;int kk=S.tir(ps,w,.5f,3e4f,t2,a2,b2);if(!kk)e0+=Air::voir(w);else{Surf q2;surface(S,kk,ps,w,t2,a2,b2,q2);V l2=soleil(S,r);float c2=dot(q2.n,l2);V e=S.amb*.5f;if(c2>0&&!S.ombre(q2.p+q2.ng*.1f,l2,.05f))e+=Air::Es*(c2/PI);e0+=q2.a*e;}float lg=.25f*e0.x+.6f*e0.y+.15f*e0.z;{V th=S.ombre(ps,l,.5f)?S.amb:Air::Es+S.amb*2.f;float tl=.25f*th.x+.6f*th.y+.15f*th.z;e0=mix(e0,th*(lg/tl),.85f);}Lv=e0*((pt?1.5f:.97f)*(1-std::exp(-ta)));}}
   if(!q)L=Air::voir(d);else{Surf sf;surface(S,q,o,d,t,in,tr,sf);alb=sf.a;nn=sf.ng;L=eclaire(S,sf,d,r,1);
    // perspective aerienne, avec l'ombre des montagnes dans l'air
    float h=o.z+d.z*te*.5f;V e=Air::ext(h);V T=vexp(e*-te);float x,y,z;Air::dens(h,x,y,z);float c=dot(d,S.sol);V pp=o+d*(te*r.f());bool om=te>150?S.ombre(pp,S.sol,1):true;V sc=(Air::bR*(x*Air::pR(c))+V(Air::bM*y*Air::pM(c)))*(om?V(0):Air::Es)+(Air::bR*x+V(Air::bM*y))*(S.amb*.8f);V in(sc.x*(1-T.x)/e.x,sc.y*(1-T.y)/e.y,sc.z*(1-T.z)/e.z);Lv+=in*Tv;Tv=Tv*T;}
   sT+=Tv;sV+=Lv;
   s+=L;float lu=.25f*L.x+.6f*L.y+.15f*L.z;l2+=lu*lu;sa+=q?alb:V(1);sn+=q?nn:V(0,0,0);if(k==0||!q)dd=q?t:4e4f;}
  size_t id=(size_t)j*W+i;s=s/(float)spp;img[id]=s;aT[id]=sT/(float)spp;aL[id]=sV/(float)spp;aA[id]=sa/(float)spp;aN[id]=sn/(float)spp;aZ[id]=dd;float lu=.25f*s.x+.6f*s.y+.15f*s.z;aV[id]=std::max(0.f,l2/spp-lu*lu)/spp;}});
 // --- debruitage : la lumiere (sans la teinte) est lissee entre voisins de meme profondeur et meme orientation, d'autant plus qu'elle est bruitee
 if(f("lisse",1)>0){std::vector<V>I(img.size()),J(img.size());std::vector<float>v(img.size()),v2(img.size());auto lm=[](V a){return .25f*a.x+.6f*a.y+.15f*a.z;};for(size_t i=0;i<img.size();i++){V a=aA[i]+V(.01f);I[i]=V(img[i].x/a.x,img[i].y/a.y,img[i].z/a.z);float q=lm(a);v[i]=aV[i]/(q*q);}
  for(int e=0;e<4;e++){int st=1<<e;par(Hh,[&](int j){for(int i=0;i<W;i++){size_t id=(size_t)j*W+i;float va=0,wa=0;for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){int a=i+x,b=j+y;if(a<0||b<0||a>=W||b>=Hh)continue;float w=(2-std::abs(x))*(2-std::abs(y));va+=w*v[(size_t)b*W+a];wa+=w;}float sg=2.6f*std::sqrt(va/wa)+1e-7f,l0=lm(I[id]);V s(0);float sw=0,sv=0;const float K[3]={.375f,.25f,.0625f};
   for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++){int a=i+x*st,b=j+y*st;if(a<0||b<0||a>=W||b>=Hh)continue;size_t q=(size_t)b*W+a;float z=aZ[id],dz=std::fabs(aZ[q]-z)/(z*.012f*st+.05f);V dn=aN[q]-aN[id];float w=K[std::abs(x)]*K[std::abs(y)]*std::exp(-dz-dot(dn,dn)*5-std::fabs(lm(I[q])-l0)/sg);s+=I[q]*w;sw+=w;sv+=w*w*v[q];}J[id]=s/sw;v2[id]=sv/(sw*sw);}});std::swap(I,J);std::swap(v,v2);}
  for(size_t i=0;i<img.size();i++)img[i]=I[i]*(aA[i]+V(.01f));
  std::vector<V>K2(img.size());for(int e=0;e<4;e++){int st=1<<e;par(Hh,[&](int j){for(int i=0;i<W;i++){size_t id=(size_t)j*W+i;V s(0);float sw=0;for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){int a=i+x*st,b=j+y*st;if(a<0||b<0||a>=W||b>=Hh)continue;size_t q=(size_t)b*W+a;float w=(2-std::abs(x))*(2-std::abs(y))*std::exp(-std::fabs(aZ[q]-aZ[id])/(aZ[id]*.03f*st+1)-std::fabs(aT[q].y-aT[id].y)*14);s+=aL[q]*w;sw+=w;}K2[id]=s/sw;}});std::swap(aL,K2);}}
 for(size_t i=0;i<img.size();i++)img[i]=img[i]*aT[i]+aL[i];
 std::string n=A.count("sortie")?A["sortie"]:"rendu/essai";ecrire(n+".rgbf",img);ecrire(n+".prof",dep);
 V n0=S.p.nor(o.x,o.y,3);printf("{\"w\":%d,\"h\":%d,\"spp\":%d,\"oeil\":[%.2f,%.2f,%.2f],\"pente_deg\":%.1f}\n",W,Hh,spp,o.x+452500,o.y+6182500,o.z,std::acos(n0.z)*57.2958f);}

#endif
