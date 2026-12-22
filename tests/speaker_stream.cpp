// Paced replay through the production shared-memory protocol. No audio devices.
#define NOMINMAX
#include <windows.h>
#include <psapi.h>
#include <cmath>
#include <chrono>
#include <thread>
#include <iostream>
#include <atomic>
#include <string>
using namespace std;
constexpr int ControlCount=29;
float knobs[ControlCount]{},identityVector[256]{},modelShift=0,gateDb=-60;
int chunkMs=90,blendMs=20;
bool useReference=false;
wstring featuresFile;
#include "../src/bridge084.hpp"
int wmain(int argc,wchar_t** argv){
 if(argc!=4)return 2;
 atomic<bool> quit{false};
 try{
  isolated084::Bridge a(quit),b(quit);
  knobs[28]=1;knobs[26]=50;
  a.start(argv[1],argv[2]);b.start(argv[1],argv[2]);
  if(a.hop!=b.hop)return 3;
  auto wav=_wfopen(argv[3],L"rb");if(!wav)return 4;
  fseek(wav,44,SEEK_SET);
  vector<short> pcm(a.hop);vector<float> in(a.hop),x(a.hop),y(a.hop);
  double before=0,after=0;
  for(int j=0;j<14;j++){
   if(fread(pcm.data(),2,a.hop,wav)!=(size_t)a.hop)return 6;
   for(int i=0;i<a.hop;i++)in[i]=pcm[i]/32768.f;
   knobs[28]=1;a.convert(in.data(),x.data());
   knobs[28]=j<7?1:2;b.convert(in.data(),y.data());
   double d=0;for(int i=0;i<a.hop;i++)d+=abs(x[i]-y[i]);
   if(j==7)cout<<"first switched block L1="<<d<<endl;
   (j<7?before:after)+=d;
  }
  cout<<"control L1="<<before<<" switched L1="<<after<<endl;
  return after>before+.001?0:5;
 }catch(isolated084::Failure e){cerr<<e.code<<endl;return 10+e.code;}
}