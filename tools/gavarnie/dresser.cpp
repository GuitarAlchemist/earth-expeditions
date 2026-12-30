// Relief DESSINE a 1 m sur 5 x 5 km. Base = grille mesuree reechantillonnee (jamais modifiee dans son fichier).
// Tout ce qui est ajoute est INVENTE et borne ; l'ecart est ecrit a part (ecart.f32 -> statistiques).
#include "bruit.h"
const int N=5001,NB=1041,NS=521;
int main(int c,char**v){bool plat=c>1&&std::string(v[1])=="mesure";
 auto B=lire<float>("data/proche_5m.f32",NB*NB);auto S=lire<float>("data/s2_10m.f32",NS*NS*4);auto W=lire<uint8_t>("data/wc_10m.u8",NS*NS);
 auto cub=[](float t,float*w){w[0]=-.5f*t+t*t-.5f*t*t*t;w[1]=1-2.5f*t*t+1.5f*t*t*t;w[2]=.5f*t+2*t*t-1.5f*t*t*t;w[3]=-.5f*t*t+.5f*t*t*t;};
 auto base=[&](float x,float y){float a=(x+100)/5,b=(y+100)/5;int i=std::min(std::max((int)a,1),NB-3),j=std::min(std::max((int)b,1),NB-3);float wx[4],wy[4];cub(a-i,wx);cub(b-j,wy);float s=0;for(int q=0;q<4;q++)for(int p=0;p<4;p++)s+=wy[q]*wx[p]*B[(j+q-1)*NB+i+p-1];return s;};
 auto s2=[&](float x,float y,float*o){float a=(x+100)/10,b=(y+100)/10;int i=std::min(std::max((int)a,1),NS-3),j=std::min(std::max((int)b,1),NS-3);float wx[4],wy[4];cub(a-i,wx);cub(b-j,wy);for(int k=0;k<4;k++){float s=0;for(int q=0;q<4;q++)for(int p=0;p<4;p++)s+=wy[q]*wx[p]*S[((j+q-1)*NS+i+p-1)*4+k];o[k]=std::max(s,.004f);}};
 // suite de bancs, epaisseurs tres inegales (loi log-normale), rien de periodique
 std::vector<float>bz,bf;{float z=1000;uint32_t k=5;while(z<3500){float u=(hh(k++)>>8)/16777216.f,w=(hh(k++)>>8)/16777216.f;float g=std::sqrt(-2*std::log(u+1e-6f))*std::cos(6.2832f*w);float t=std::min(46.f,std::max(3.f,11.f*std::exp(.75f*g)));bz.push_back(z);bf.push_back(.25f+.4f*(hh(k++)>>8)/16777216.f);z+=t;}bz.push_back(z);}
 std::vector<float>H(N*(size_t)N),D(N*(size_t)N);std::vector<uint8_t>C(N*(size_t)N*4),M(N*(size_t)N*4);
 par(N,[&](int r){for(int q=0;q<N;q++){float x=q,y=r;size_t id=(size_t)r*N+q;float z=base(x,y),e=6;float gx=(base(x+e,y)-base(x-e,y))/(2*e),gy=(base(x,y+e)-base(x,y-e))/(2*e);float sl=std::sqrt(gx*gx+gy*gy),deg=std::atan(sl)*57.2958f;
  // les teintes du satellite sont lues avec un tremblement de quelques metres : sinon la maille de 10 m se voit
  float o[4],jx=4.5f*fbm(x/7,y/7,3,3),jy=4.5f*fbm(x/7,y/7,9,3);s2(x+jx,y+jy,o);
  float R=o[0],G=o[1],Bl=o[2],I=o[3],nd=(I-R)/(I+R),lum=.3f*R+.5f*G+.2f*Bl;
  float herbe=ss(.28f,.55f,nd),neigeS=ss(.36f,.56f,lum)*(1-ss(.15f,.3f,nd));
  float roc=(1-herbe);float falaise=mix(.45f*ss(38,52,deg),ss(27,45,deg)*(.55f+.45f*ss(-.25f,.25f,fbm(x/75,y/75,6,3)+(deg-34)*.05f)),roc);falaise=std::max(falaise,ss(50,58,deg));
  float dz=0,led=0,bt=0,riser=0;
  if(!plat){
   if(falaise>.001f){
    float warp=26*fbm(x/420,y/420,1,3)+7*fbm(x/70,y/70,2,3)+.035f*(x-2500);
    float b=z+warp;int i=std::upper_bound(bz.begin(),bz.end(),b)-bz.begin()-1;float t0=bz[i],t1=bz[i+1],t=(b-t0)/(t1-t0),f=bf[i];
    f*=.75f+.5f*(.5f+.5f*vn(x/55+i*7.3f,y/55,i*1.7f)); // vire plus ou moins large le long du banc
    float u=.16f,tp=t<f?t*u:f*u+(t-f)*(1-f*u)/(1-f);float w=.35f+.65f*ss(-.35f,.35f,fbm(x/130+i*3.1f,y/130,i*2.3f,3)); // les vires naissent et meurent
    float am=(tp-t)*(t1-t0);am=std::max(-9.f,std::min(9.f,am));dz+=am*w*falaise*.95f;led=(1-ss(f-.12f,f+.04f,t))*w*falaise;riser=(t>f)*w*falaise;bt=h3(i,3,9);
    // grands gradins (60 a 150 m), encore plus inegaux ; c'est ce que la grille de 30 m a fondu
    {float B0=z+38*fbm(x/700,y/700,11,3)+.03f*(x-2500);float kk=B0/104.f+.33f*vn(B0/170,3,1);float fl=std::floor(kk),t2=kk-fl;float f2=.22f+.22f*h3((int)fl,5,2);float tq=t2<f2?t2*.35f:f2*.35f+(t2-f2)*(1-f2*.35f)/(1-f2);float w2=ss(-.3f,.3f,fbm(x/260+fl*5.1f,y/260,fl*1.3f,3));float am=(tq-t2)*104;am=std::max(-13.f,std::min(13.f,am))*ss(38,52,deg);dz+=am*w2;led=std::max(led,.8f*(1-ss(f2-.08f,f2+.03f,t2))*w2*falaise);}
    // petits bancs dans les grands
    float b2=b+3*fbm(x/16,y/16,5,2);float k2=b2/2.7f+1.1f*fbm(b2/9,0,3,2);float fr=k2-std::floor(k2);dz+=(ss(.3f,1,fr)-fr)*(.35f+.45f*ss(40,55,deg))*falaise*w*(.3f+.7f*ss(-.2f,.4f,fbm(x/50,y/50,b/12,2)));
    // couloirs, piliers, fissures : verticaux
    float p=ridge(x/62+.3f*fbm(x/40,y/40,0,2),y/62,z/420,3);dz-=(p-.45f)*13*falaise*ss(44,58,deg);
    float wx=6*fbm(x/24,y/24,z/40,2);float p2=ridge((x+wx)/17,(y-wx)/17,z/120,3);float rd=ss(42,60,deg);dz-=(p2-.42f)*2.8f*falaise*rd*ss(-.3f,.3f,fbm(x/80,y/80,z/60,2));dz+=fbm(x/4,y/4,z/7,3)*(.25f+1.1f*rd)*falaise;
   }
   float eb=ss(20,30,deg)*(1-ss(38,46,deg))*roc; // eboulis : couloirs peu creuses et blocaille
   dz+=eb*(.7f*fbm(x/22,y/22,4,2)+.22f*fbm(x/2.4f,y/2.4f,6,2));
   dz+=roc*(1-falaise)*(1-eb)*(.8f*fbm(x/16,y/16,8,4)+.5f*(ridge(x/7.5f,y/7.5f,1,3)-.4f)*ss(-.1f,.35f,fbm(x/50,y/50,4,3)));
   dz+=herbe*(1-falaise)*(.55f*fbm(x/13,y/13,2,3)+.16f*fbm(x/2.6f,y/2.6f,5,2));
   float bord=std::min(std::min(x,y),std::min(N-1-x,N-1-y));dz*=ss(0,60,bord);
  }
  dz=15*std::tanh(dz/15);H[id]=z+dz;D[id]=dz;
  // teinte
  V a(R,G,Bl);{float om=ss(.15f,.06f,I)*ss(.10f,.04f,lum);a=mix(a,mix(V(.27f,.262f,.245f),V(.10f,.12f,.055f),ss(.2f,.5f,nd)),om);} // ombre portee du 24 juin : couleur reprise, pas gardee noire
  float l=(a.x+a.y+a.z)/3;V roche=mix(V(.335f,.322f,.297f),V(.37f,.332f,.275f),ss(.5f,.95f,bt));roche=mix(roche,V(.285f,.282f,.275f),ss(.45f,.1f,bt));
  if(falaise>.001f){float co=ss(.05f,.6f,fbm(x/5.5f,y/5.5f,z/150,3)+.35f*fbm(x/60,y/60,z/200,2));roche=roche*mix(1.05f,.52f,co*ss(48,62,deg)); // coulures sombres
   roche=roche*(1+.13f*vn(x/60,y/60,(z+20*fbm(x/200,y/200,0,2))/2.6f)+.12f*vn(x/7,y/7,z/3));}
  // sur les parois, l'ombre portee du 24 juin est dans la photo : on garde la couleur, pas la clarte
  float hp=herbe*falaise*ss(.25f,.6f,led+.8f*fbm(x/8,y/8,4,3)+.1f);V aa=mix(a,roche,falaise*.85f);aa=mix(aa,V(.075f,.10f,.035f),hp*.9f);
  float nz=neigeS+.55f*led-.75f*riser+.22f*fbm(x/9,y/9,2,3);float ng=ss(.12f,.3f,neigeS)*ss(.5f,.62f,nz);
  if(neigeS>.02f&&ng<1){V nr=mix(roche,V(.33f,.31f,.28f),.4f);aa=mix(aa,nr,neigeS*(1-ng));}
  aa=mix(aa,V(.80f,.82f,.85f)*(.93f+.12f*fbm(x/30,y/30,0,3)),ng);
  {float w=(1-falaise)*(1-ng)*ss(12,24,deg);if(w>0){float p=ss(.12f,.62f,nd);float t=ss(.3f,.7f,.5f+1.1f*fbm(x/6,y/6,4,5)+.5f*fbm(x/60,y/60,8,3)+(p-.5f)*1.1f);float g=(aa.x+aa.y+aa.z)/3;V pie=mix(aa,V(g*1.03f,g,g*.94f),.6f)*1.3f,tu(aa.x*.66f,aa.y*.80f,aa.z*.60f);aa=mix(aa,mix(pie,tu,t),w*.85f);}}
  if(herbe>.1f&&falaise<.5f)aa=aa*(1+.35f*fbm(x/19,y/19,3,4)*(1-ng));
  auto e8=[](float t){return(uint8_t)(std::sqrt(sat(t))*255+.5f);};C[id*4]=e8(aa.x);C[id*4+1]=e8(aa.y);C[id*4+2]=e8(aa.z);
  int wi=std::min(NS-1,std::max(0,(int)((x+100+jx*1.5f)/10+.5f))),wj=std::min(NS-1,std::max(0,(int)((y+100+jy*1.5f)/10+.5f)));C[id*4+3]=W[wj*NS+wi];
  M[id*4]=(uint8_t)(255*sat(herbe*(1-ng)*(1-falaise*.7f)));M[id*4+1]=(uint8_t)(255*sat(falaise*(1-ng)*(1-hp)));M[id*4+2]=(uint8_t)(255*ng);M[id*4+3]=(uint8_t)(255*sat(roc*(1-falaise)*(1-ng)));
 }});
 std::string s=plat?"data/mesure_":"data/dessin_";ecrire(s+"h.f32",H);if(!plat){ecrire(s+"teinte.u8",C);ecrire(s+"matiere.u8",M);}
 double m=0,m2=0,mx=0;std::vector<float>ab;for(size_t i=0;i<D.size();i+=7){double d=D[i];m+=d;m2+=d*d;mx=std::max(mx,std::fabs(d));ab.push_back(std::fabs(D[i]));}size_t n=ab.size();std::sort(ab.begin(),ab.end());
 printf("ecart dessine - base : moyenne %.3f m, ecart type %.2f m, median %.2f, 95%% %.2f, max %.2f m\n",m/n,std::sqrt(m2/n),ab[n/2],ab[n*95/100],mx);}
