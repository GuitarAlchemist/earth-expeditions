// Habillage du relief IGN a 1 m. LA MESURE FAIT LA FALAISE : le relief dessine ne s'en ecarte jamais de plus de 0,5 m.
#include "bruit.h"
const int N=5001,NS=521;
int main(){auto H=lire<float>("data/mesure_h.f32",(size_t)N*N);auto S=lire<float>("data/s2_10m.f32",NS*NS*4);auto K=lire<uint8_t>("data/cosia.u8",2501*2501);auto TR=lire<uint8_t>("data/trou.u8",(size_t)N*N);auto OD=lire<uint8_t>("data/ortho_detail.u8",(size_t)N*N*3),OL=lire<uint8_t>("data/ortho_lum.u8",(size_t)N*N);
 auto cub=[](float t,float*w){w[0]=-.5f*t+t*t-.5f*t*t*t;w[1]=1-2.5f*t*t+1.5f*t*t*t;w[2]=.5f*t+2*t*t-1.5f*t*t*t;w[3]=-.5f*t*t+.5f*t*t*t;};
 auto s2=[&](float x,float y,float*o){float a=(x+100)/10,b=(y+100)/10;int i=std::min(std::max((int)a,1),NS-3),j=std::min(std::max((int)b,1),NS-3);float wx[4],wy[4];cub(a-i,wx);cub(b-j,wy);for(int k=0;k<4;k++){float s=0;for(int q=0;q<4;q++)for(int p=0;p<4;p++)s+=wy[q]*wx[p]*S[((j+q-1)*NS+i+p-1)*4+k];o[k]=std::max(s,.004f);}};
 auto h=[&](int i,int j){return H[(size_t)std::min(std::max(j,0),N-1)*N+std::min(std::max(i,0),N-1)];};
 std::vector<float>Z(H.size()),D(H.size());std::vector<uint8_t>C(H.size()*4),M(H.size()*4);
 par(N,[&](int r){for(int q=0;q<N;q++){size_t id=(size_t)r*N+q;float x=q,y=r,z=H[id];
  float gx=(h(q+1,r)-h(q-1,r))*.5f,gy=(h(q,r+1)-h(q,r-1))*.5f,deg=std::atan(std::sqrt(gx*gx+gy*gy))*57.2958f;
  float g2x=(h(q+5,r)-h(q-5,r))*.1f,g2y=(h(q,r+5)-h(q,r-5))*.1f,deg2=std::atan(std::sqrt(g2x*g2x+g2y*g2y))*57.2958f;
  float cr=(h(q-3,r)+h(q+3,r)+h(q,r-3)+h(q,r+3))*.25f-z; // creux (+) ou bosse (-)
  float o[4],jx=3.5f*fbm(x/6,y/6,3,3),jy=3.5f*fbm(x/6,y/6,9,3);s2(x+jx,y+jy,o);float R=o[0],G=o[1],B=o[2],I=o[3],nd=(I-R)/(I+R),lum=.3f*R+.5f*G+.2f*B;
  int k=K[(size_t)std::min(2500,(r+1)/2)*2501+std::min(2500,(q+1)/2)];bool fr=k!=1;
  float ol=OL[id]/255.f;float he=ss(.28f,.55f,nd);if(fr)he=mix(he,(k==2||k==3||k==4||k==5)?1.f:0.f,.65f*ol);he*=1-ss(44,58,deg);
  float fal=ss(42,58,deg)*(1-.5f*he);
  // neige du 24 juin 2023 (satellite, 10 m) ; ici, elle ne tient que la ou la pente mesuree a 1 m le permet
  float ne=ss(.34f,.52f,lum)*(1-ss(.12f,.28f,nd));float ng=ss(.10f,.3f,ne)*ss(.42f,.56f,ne+.35f*sat(cr*.7f)+.18f*fbm(x/8,y/8,2,3)-.9f*ss(42,58,deg)-.25f*ss(34,46,deg2));
  V od(OD[id*3]*.01f,OD[id*3+1]*.01f,OD[id*3+2]*.01f);V a(R,G,B);{float c=ss(.24f,.38f,nd)*.9f;if(lum>.10f)a=a*mix(1,.10f/lum,c);}
  // ombre portee du satellite : teinte reprise
  float om=ss(.15f,.06f,I)*ss(.10f,.04f,lum);a=mix(a,mix(V(.27f,.262f,.245f),V(.10f,.12f,.055f),he),om);
  // calcaires : gris, ocre, rose ; la teinte suit des bancs inegaux et penches, la clarte vient de la photo aerienne quand elle est au soleil
  if(fr&&(k==3||k==4)){float w=.8f*(1-fal);a=mix(a,V(.050f,.062f,.030f)*(1+.5f*fbm(x/3,y/3,1,3)),w);he=mix(he,1.f,w);}
  float bz=z+34*fbm(x/600,y/600,1,3)+6*fbm(x/60,y/60,2,3);float t1=vn(3,7,bz/23)*.6f+vn(9,1,bz/61)*.7f;V ro=mix(V(.262f,.256f,.246f),V(.315f,.278f,.226f),ss(.05f,.65f,t1));ro=mix(ro,V(.195f,.196f,.197f),ss(-.1f,-.7f,t1));
  float co=ss(.0f,.55f,fbm(x/4.5f,y/4.5f,z/130,3)+.3f*fbm(x/50,y/50,z/160,2));ro=ro*mix(1.06f,.55f,co*ss(58,72,deg));ro=ro*(1+.16f*fbm(x/3,y/3,z/2.2f,3));
  float g=(a.x+a.y+a.z)/3;V b=mix(a,ro,fal*.85f);
  b=mix(b,mix(b,ro,.45f),(1-he)*(1-fal)*(1-ne)); // eboulis et dalles : le satellite est voile, on rend un peu de roche
  float po=(1-fal)*ol*((k==3||k==4)?.2f:1);b=V(b.x*std::pow(od.x,1.15f*po),b.y*std::pow(od.y,1.15f*po),b.z*std::pow(od.z,1.15f*po));
  // gazon et cailloux meles sur les pentes
  if(!fr||fal<.6f){float w=(1-fal)*(1-ng)*ss(10,24,deg2)*mix(.45f,.16f,ol);float p=ss(.12f,.62f,nd),t=ss(.3f,.7f,.5f+1.1f*fbm(x/4,y/4,4,4)+(p-.5f)*1.2f);float gg=(b.x+b.y+b.z)/3;b=mix(b,mix(V(gg*1.03f,gg,gg*.94f)*1.18f,V(b.x*.72f,b.y*.86f,b.z*.66f),t),w);}
  // vires herbeuses : la ou la mesure montre une vire dans une paroi verte
  float vi=ss(48,36,deg)*ss(38,50,deg2)*ss(.2f,.42f,nd+.15f*fbm(x/12,y/12,1,3));b=mix(b,V(.085f,.108f,.04f),vi*.75f*(1-ng));
  if(ne>.1f&&ng<1)b=mix(b,ro*.95f,ne*(1-ng)*.9f);
  b=mix(b,V(.78f,.80f,.83f)*(.92f+.13f*fbm(x/25,y/25,0,3)),ng);
  b=b*(1-.28f*ss(.1f,1.6f,cr)*(1-ng)+.10f*ss(-.1f,-1.2f,cr)); // creux un peu plus sombres : terre et humidite
  // relief dessine : seulement ce que 1 m ne montre pas
  float am=fal*.45f+(1-fal)*(1-he)*.22f+he*.10f;float dz=am*(1.3f*fbm(x/2.3f,y/2.3f,z/3.5f,3));dz=std::max(-.5f,std::min(.5f,dz))*(1-.7f*ng);if(TR[id])dz=0;Z[id]=z+dz;D[id]=dz;
  auto e8=[](float t){return(uint8_t)(std::sqrt(sat(t))*255+.5f);};C[id*4]=e8(b.x);C[id*4+1]=e8(b.y);C[id*4+2]=e8(b.z);C[id*4+3]=k;
  M[id*4]=(uint8_t)(255*sat(he*(1-ng)*(1-fal*.7f)));M[id*4+1]=(uint8_t)(255*sat(fal*(1-ng)));M[id*4+2]=(uint8_t)(255*ng);M[id*4+3]=(uint8_t)(255*sat((1-he)*(1-fal)*(1-ng)));
 }});
 ecrire("data/dessin_h.f32",Z);ecrire("data/dessin_teinte.u8",C);ecrire("data/dessin_matiere.u8",M);
 double m2=0;float mx=0;for(float d:D){m2+=d*d;mx=std::max(mx,std::fabs(d));}printf("ecart dessine - mesure IGN : ecart type %.3f m, max %.3f m\n",std::sqrt(m2/D.size()),mx);}
