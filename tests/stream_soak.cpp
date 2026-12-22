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
 if(argc!=7)return 2;
 int seconds=_wtoi(argv[4]),algo=_wtoi(argv[5]);chunkMs=_wtoi(argv[6]);
 if(seconds<1||seconds>86400||algo<0||algo>5)return 2;
 knobs[21]=float(algo);knobs[26]=50;
 FILE* wav=_wfopen(argv[3],L"rb");if(!wav)return 3;
 vector<short> pcm(288000);fseek(wav,44,SEEK_SET);
 if(fread(pcm.data(),2,pcm.size(),wav)!=pcm.size())return 4;
 fclose(wav);
 atomic<bool> quit{false};
 try{
  struct PowerGuard {
   ~PowerGuard(){SetThreadExecutionState(ES_CONTINUOUS);}
   void refresh(){
    SYSTEM_POWER_STATUS p{};
    bool onAC=GetSystemPowerStatus(&p)&&p.ACLineStatus==1;
    SetThreadExecutionState(ES_CONTINUOUS|(onAC?ES_SYSTEM_REQUIRED:0));
   }
  } power;
  power.refresh();
  isolated084::Bridge client(quit);
  client.start(argv[1],argv[2]);
  vector<float> x(client.hop),y(client.hop);
  auto t0=chrono::steady_clock::now();
  int late=0,at=0,next=0,blocks=0;
  float peak=0;
  double sum=0,maximum=0;
  for(;;){
   for(auto& a:x){a=pcm[at]/32768.f;at=(at+1)%pcm.size();}
   auto begin=chrono::steady_clock::now();
   client.convert(x.data(),y.data());
   if(client.actualF0!=algo)return 5;
   auto now=chrono::steady_clock::now();
   double ms=chrono::duration<double,milli>(now-begin).count();
   for(float a:y)peak=max(peak,abs(a));
   sum+=ms;maximum=max(maximum,ms);blocks++;
   if(ms>client.hop/48.)late++;
   double elapsed=chrono::duration<double>(now-t0).count();
   if(elapsed>=next||elapsed>=seconds){
    power.refresh(); PROCESS_MEMORY_COUNTERS mem{};
    GetProcessMemoryInfo(client.process.h,&mem,sizeof(mem));
    cout<<"seconds="<<elapsed<<" gpu="<<client.gpu<<" hop="<<client.hop/48<<" blocks="<<blocks
        <<" mean_ms="<<sum/blocks<<" max_ms="<<maximum<<" late="<<late<<" peak="<<peak
        <<" working_set="<<mem.WorkingSetSize<<endl;
    next+=60;
   }
   if(elapsed>=seconds)return peak>0.0001?0:7;
   this_thread::sleep_until(t0+chrono::milliseconds(1LL*blocks*client.hop/48));
  }
 }catch(isolated084::Failure e){cerr<<"bridge fault "<<e.code<<endl;return 10+e.code;}
}

