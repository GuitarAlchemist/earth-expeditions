#pragma once
#include <cmath>
#include <cstdint>
#include <algorithm>
#include <vector>
#include <cstdio>
#include <cstdlib>
#include <string>
#include <thread>
#include <atomic>
#include <functional>
struct V{float x,y,z;V(float a=0):x(a),y(a),z(a){}V(float a,float b,float c):x(a),y(b),z(c){}};
inline V operator+(V a,V b){return{a.x+b.x,a.y+b.y,a.z+b.z};}inline V operator-(V a,V b){return{a.x-b.x,a.y-b.y,a.z-b.z};}
inline V operator*(V a,V b){return{a.x*b.x,a.y*b.y,a.z*b.z};}inline V operator*(V a,float s){return{a.x*s,a.y*s,a.z*s};}inline V operator*(float s,V a){return a*s;}
inline V operator/(V a,float s){return a*(1/s);}inline V&operator+=(V&a,V b){a=a+b;return a;}
inline float dot(V a,V b){return a.x*b.x+a.y*b.y+a.z*b.z;}inline V cross(V a,V b){return{a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x};}
inline float len(V a){return std::sqrt(dot(a,a));}inline V norm(V a){return a/(len(a)+1e-20f);}
inline V vexp(V a){return{std::exp(a.x),std::exp(a.y),std::exp(a.z)};}
inline float sat(float x){return std::min(1.f,std::max(0.f,x));}
inline float ss(float a,float b,float x){float t=sat((x-a)/(b-a));return t*t*(3-2*t);}
inline float mix(float a,float b,float t){return a+(b-a)*t;}inline V mix(V a,V b,float t){return a+(b-a)*t;}
inline uint32_t hh(uint32_t x){x^=x>>16;x*=0x7feb352dU;x^=x>>15;x*=0x846ca68bU;x^=x>>16;return x;}
inline float h3(int x,int y,int z){return (hh(x*73856093u^hh(y*19349663u^hh(z*83492791u+77u)))>>8)*(1.f/16777216.f);}
inline float vn(float x,float y,float z=0){ // bruit de valeur, [-1,1]
 float fx=std::floor(x),fy=std::floor(y),fz=std::floor(z);int i=(int)fx,j=(int)fy,k=(int)fz;x-=fx;y-=fy;z-=fz;
 auto q=[](float t){return t*t*t*(t*(t*6-15)+10);};float u=q(x),v=q(y),w=q(z);
 float a=mix(mix(h3(i,j,k),h3(i+1,j,k),u),mix(h3(i,j+1,k),h3(i+1,j+1,k),u),v);
 if(w<=0)return a*2-1;
 float b=mix(mix(h3(i,j,k+1),h3(i+1,j,k+1),u),mix(h3(i,j+1,k+1),h3(i+1,j+1,k+1),u),v);return mix(a,b,w)*2-1;}
inline float fbm(float x,float y,float z,int o){float s=0,a=.5f;for(int i=0;i<o;i++){s+=a*vn(x,y,z);float nx=x*1.62f-y*1.2f+3.1f,ny=x*1.2f+y*1.62f+7.7f;x=nx;y=ny;z=z*2.03f+1.7f;a*=.5f;}return s;}
inline float ridge(float x,float y,float z,int o){float s=0,a=.5f;for(int i=0;i<o;i++){float n=1-std::fabs(vn(x,y,z)*1.6f);s+=a*std::max(n,0.f)*std::max(n,0.f);float nx=x*1.62f-y*1.2f+3.1f,ny=x*1.2f+y*1.62f+7.7f;x=nx;y=ny;z=z*2.03f+1.7f;a*=.5f;}return s;}
inline void par(int n,std::function<void(int)>f){std::atomic<int>c{0};std::vector<std::thread>t;for(int k=0;k<(int)std::thread::hardware_concurrency();k++)t.emplace_back([&]{int i;while((i=c++)<n)f(i);});for(auto&x:t)x.join();}
template<class T>std::vector<T> lire(const std::string&p,size_t n){std::vector<T>a(n);FILE*f=fopen(p.c_str(),"rb");if(!f||fread(a.data(),sizeof(T),n,f)!=n){fprintf(stderr,"lecture %s\n",p.c_str());exit(1);}fclose(f);return a;}
template<class T>void ecrire(const std::string&p,const std::vector<T>&a){FILE*f=fopen(p.c_str(),"wb");fwrite(a.data(),sizeof(T),a.size(),f);fclose(f);}
