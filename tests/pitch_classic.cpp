#include <atomic>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <fstream>
#include <iostream>
#include <string>
#include <vector>
#include <algorithm>
using namespace std;
enum {RetrievalKey=0};
atomic<float> knobs[1];wstring featuresFile;
#include "../src/retrieval.hpp"
#include "../vendor/mobile-rvc/pitch.hpp"
int main(){
 float samples[9680];
 ifstream f("build/classic.f32",ios::binary);
 if(!f.read((char*)samples,sizeof samples))return 2;
 vector<double> x(samples,samples+9680);
 rvc::PitchAcParams cfg;cfg.time_step=.010;cfg.pitch_floor=60;
 double first=0;auto hz=rvc::pitch_ac(x.data(),x.size(),16000,cfg,&first);
 int pm=0,yin=0;
 for(int i=0;i<60;i++){
  auto y=vc::yin(samples+clamp(i*160-214,0,9680-588));
  int at=(int)round((i*.01+.005-first)*100);
  auto p=hz.empty()?0:hz[clamp(at,0,(int)hz.size()-1)];
  if(!isfinite(p)||!isfinite(y))return 3;
  pm+=p>0;yin+=y>0;
 }
 cout<<"60 finite frames, voiced PM="<<pm<<" YIN="<<yin<<endl;
}
