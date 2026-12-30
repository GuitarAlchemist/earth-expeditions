// Prepare la scene pour le moteur : donnees fixes (relief intact, normales, masques, teinte sans lumiere) et, par heure,
// plafond d'ombre, lumiere ambiante, ciel. Le relief est celui de l'IGN, jamais modifie.
#define SANS_MAIN
#include "rendre.cpp"
const int N=5001;
static uint16_t demi(float f){union{float f;uint32_t u;}q{f};uint32_t s=(q.u>>16)&0x8000;int e=int((q.u>>23)&255)-112;uint32_t m=q.u&0x7fffff;if(e<=0)return s;if(e>=31)return s|0x7bff;return s|(e<<10)|((m+0x1000)>>13>1023?1023:(m+0x1000)>>13);}
template<class T>static void ajoute(FILE*f,const std::vector<T>&a){fwrite(a.data(),sizeof(T),a.size(),f);}
// chaine de reductions 2x2 (tailles du moteur : max(1,n>>i))
template<class T,int K>static void mips(const std::string&p,std::vector<T>a,int w,int h,bool m1=true){FILE*f=fopen(p.c_str(),"wb");ajoute(f,a);while(m1&&(w>1||h>1)){int W=std::max(1,w/2),H=std::max(1,h/2);std::vector<T>b((size_t)W*H*K);par(H,[&](int j){for(int i=0;i<W;i++)for(int k=0;k<K;k++){double s=0,c=0;int x0=i*w/W,x1=std::max(x0+1,(i+1)*w/W),y0=j*h/H,y1=std::max(y0+1,(j+1)*h/H);for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){s+=a[((size_t)y*w+x)*K+k];c++;}s/=c;b[((size_t)j*W+i)*K+k]=(T)(std::is_floating_point<T>::value?s:std::floor(s+.5));}});a.swap(b);w=W;h=H;ajoute(f,a);}fclose(f);}
int main(int ac,char**av){Args A;for(int i=1;i+1<ac;i+=2)A[av[i]]=av[i+1];auto f=[&](const char*k,float d){return A.count(k)?(float)atof(A[k].c_str()):d;};
 std::string O=A.count("sortie")?A["sortie"]:"scene";
 Scene S;S.nu=true;S.p.n=N;S.p.pas=1;S.p.x0=-2500;S.p.y1=2500;S.p.h=lire<float>("data/mesure_h.f32",(size_t)N*N);
 S.l.n=2001;S.l.pas=15;S.l.x0=-15000;S.l.y1=15000;S.l.h=lire<float>("data/loin_15m.f32",2001*2001);S.l.tx0=-2490;S.l.tx1=2490;S.l.ty0=-2490;S.l.ty1=2490;
 S.C=lire<uint8_t>("data/dessin_teinte.u8",(size_t)N*N*4);S.M=lire<uint8_t>("data/dessin_matiere.u8",(size_t)N*N*4);S.SL=lire<float>("data/s2_loin.f32",1001*1001*4);
 auto mnh=lire<float>("data-ign/mnh-2m.bil",2501*2501);auto CO=lire<uint8_t>("data/cosia.u8",2501*2501);
 // donnees fixes seulement : l'heure et la saison se calculent dans l'application
  mips<float,1>(O+"/hauteur.r32f",S.p.h,N,N,false);mips<float,1>(O+"/loin.r32f",S.l.h,2001,2001,false);
  auto OD=lire<uint8_t>("data/ortho_detail.u8",(size_t)N*N*3),OL=lire<uint8_t>("data/ortho_lum.u8",(size_t)N*N),TR=lire<uint8_t>("data/trou.u8",(size_t)N*N);auto S2=lire<float>("data/s2_10m.f32",521*521*4);
  {std::vector<uint8_t>ca(2501*2501);for(int j=0;j<2501;j++)for(int i=0;i<2501;i++){size_t q=(size_t)j*2501+i;float m=mnh[q];int c=CO[q];float x=std::min(2498.f,i*2-2500.f),y=std::max(-2498.f,2500.f-j*2);bool b=(c==3||c==4||c==5)&&m>1&&m<42&&S.p.nor(std::max(x,-2498.f),std::min(y,2498.f),2).z>.47f;ca[q]=b?(uint8_t)std::min(255.f,m*4+.5f):0;}ecrire(O+"/canopee.r8",ca);}
  std::vector<int16_t>no((size_t)N*N*2);std::vector<uint8_t>ma((size_t)N*N*4),mb((size_t)N*N*4),de((size_t)N*N*4);
  par(N,[&](int r){for(int q=0;q<N;q++){size_t id=(size_t)r*N+q;auto h=[&](int i,int j){return S.p.h[(size_t)std::min(std::max(j,0),N-1)*N+std::min(std::max(i,0),N-1)];};
   float gx=(h(q+1,r)-h(q-1,r))*.5f,gy=(h(q,r-1)-h(q,r+1))*.5f;V n=norm(V(-gx,-gy,1));no[id*2]=(int16_t)std::lround(n.x*32767);no[id*2+1]=(int16_t)std::lround(n.y*32767);
   float deg=std::acos(n.z)*57.2958f;float g5x=(h(q+4,r)-h(q-4,r))*.125f,g5y=(h(q,r+4)-h(q,r-4))*.125f,d5=std::atan(std::sqrt(g5x*g5x+g5y*g5y))*57.2958f;
   float jx=3.f*fbm(q/6.f,r/6.f,3,3),jy=3.f*fbm(q/6.f,r/6.f,9,3);float a=std::min(518.f,std::max(1.f,(q+jx+100)/10.f)),b=std::min(518.f,std::max(1.f,(r+jy+100)/10.f));int i=(int)a,j=(int)b;a-=i;b-=j;V c(0);float I=0;for(int y=0;y<2;y++)for(int x=0;x<2;x++){const float*p=&S2[((size_t)(j+y)*521+i+x)*4];float w=(x?a:1-a)*(y?b:1-b);c+=V(p[0],p[1],p[2])*w;I+=p[3]*w;}
   float nd=(I-c.x)/(I+c.x+1e-4f),lum=.3f*c.x+.5f*c.y+.2f*c.z;int kj=std::min(2500,(r+1)/2),ki=std::min(2500,(q+1)/2);size_t kk=(size_t)kj*2501+ki;int k=CO[kk];float ol=OL[id]/255.f;float mh=std::max(0.f,mnh[kk]);bool fr=k!=1;
   // couvert mesure : proportion de points a plus de 2 m dans 6 m, par famille
   float con=0,feu=0,bui=0;for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){int u=std::min(2500,std::max(0,ki+x)),v=std::min(2500,std::max(0,kj+y));size_t z=(size_t)v*2501+u;float m=mnh[z];int cc=CO[z];if(m>2&&m<42){if(cc==3)con++;else if(cc==4)feu++;}if(cc==5||((cc==3||cc==4||cc==2)&&m>.5f&&m<=2))bui++;}con/=9;feu/=9;bui/=9;if(!fr){con=nd>.5f&&lum<.06f?.6f:0;}
   float roche=std::max(ss(44,56,deg),.9f*ss(47,56,d5));float vert=ss(.24f,.5f,nd);if(k==2)vert=std::max(vert,.7f);if(k==3||k==4||k==5)vert=std::max(vert,.5f);if(k==0)vert*=.7f;vert*=1-.75f*roche;
   float neige=.7f*ss(.34f,.52f,lum)*(1-ss(.12f,.28f,nd));if(k==6)neige=1;   // .7 : encore la le 24 juin 2023 ; 1 : encore la sur la photo aerienne d'ete
   auto e=[](float t){return(uint8_t)(255*sat(t)+.5f);};
   ma[id*4]=e(roche*(1-.8f*std::max(con,feu)));ma[id*4+1]=e(con);ma[id*4+2]=e(feu);ma[id*4+3]=e(vert);mb[id*4]=e(neige);mb[id*4+1]=k==7?255:0;mb[id*4+2]=TR[id]?255:0;mb[id*4+3]=e(bui);
   for(int c3=0;c3<3;c3++)de[id*4+c3]=(uint8_t)std::min(255.f,OD[id*3+c3]*1.28f);de[id*4+3]=e(ol*(1-ss(50,62,deg)));}});
  mips<int16_t,2>(O+"/normale.rg16s",no,N,N);mips<uint8_t,4>(O+"/masque-a.rgba8",ma,N,N);mips<uint8_t,4>(O+"/masque-b.rgba8",mb,N,N);mips<uint8_t,4>(O+"/detail.rgba8",de,N,N);
  std::vector<uint8_t>tl(1001*1001*4);for(size_t i=0;i<1001*1001;i++){const float*p=&S.SL[i*4];float nd=(p[3]-p[0])/(p[3]+p[0]+1e-4f),lum=.3f*p[0]+.5f*p[1]+.2f*p[2];auto e=[](float t){return(uint8_t)(255*sat(t)+.5f);};float ne=ss(.34f,.52f,lum)*(1-ss(.12f,.28f,nd));tl[i*4]=e(ss(.24f,.5f,nd));tl[i*4+1]=e(ss(.42f,.6f,nd)*ss(.075f,.045f,lum));tl[i*4+2]=e(ne);tl[i*4+3]=e(lum/.4f);}mips<uint8_t,4>(O+"/loin-masque.rgba8",tl,1001,1001);
  // ciel vu par chaque pente, a 5 m : part moyenne et direction. Le relief seul.
  S.p.bati();S.l.bati();const int m=1001,nr=128;std::vector<uint16_t>cv((size_t)m*m*4);par(m,[&](int j){Rng r(j*7919+13);for(int i=0;i<m;i++){float x=std::min(2498.f,std::max(-2498.f,-2500.f+i*5)),y=std::min(2498.f,std::max(-2498.f,2500.f-j*5));V n=S.p.nor(x,y,2.5f);V o=V(x,y,S.p.haut(x,y))+n*.6f+V(0,0,.3f);V a,b;base(n,a,b);V s(0);float c=0;float dec=r.f(),de2=r.f();
   for(int k=0;k<nr;k++){float u=(k+dec)/nr,p=6.2832f*std::fmod(k*.61803399f+de2,1.f),q=std::sqrt(u);V w=norm(a*(q*std::cos(p))+b*(q*std::sin(p))+n*std::sqrt(1-u));float t;int in,tr;if(!S.tir(o,w,.05f,2.5e4f,t,in,tr)){c++;s+=V(w.x,w.y,w.z-.5f);}}
   size_t z=((size_t)j*m+i)*4;cv[z]=demi(c/nr);cv[z+1]=demi(s.x/nr);cv[z+2]=demi(s.y/nr);cv[z+3]=demi(s.z/nr);}});ecrire(O+"/ciel-vu.rgba16f",cv);
 }
