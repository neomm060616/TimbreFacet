// Offline PCM -> production AiWorker::process -> production Bridge -> the
// packaged --stream-084 child. The build script inserts one timing tap into a
// disposable copy of ai_worker.hpp; no callback on the production audio thread.
static void observe014(float elapsed,int pitch);
#include "rc2_audio.cpp"
#include <psapi.h>
#include <iomanip>
#include <iostream>
#include <fstream>
#include <numeric>
#include <stdexcept>
#include <sstream>
#include <memory>
#include <ctime>

namespace probe014 {
using Clock=chrono::steady_clock;
struct Timing { double at; float ms; int pitch; };
struct Point {
 double at,due,late,maxWake;
 int packets,inq,outq,maxIn,maxOut,misses,starved,blank,budget,stalled,err,count,phase;
 unsigned long long inSum,outSum;
 float peak;
 DWORD pid;
};
Queue<Timing,4096> samples;
Queue<Point,8192> metrics;
Clock::time_point origin;
atomic<bool> lost{false},finished{false};
double elapsed(){return chrono::duration<double>(Clock::now()-origin).count();}
struct Guard {
 HANDLE timer=CreateWaitableTimerExW(nullptr,nullptr,2,TIMER_ALL_ACCESS);
 Guard(){if(!timer)throw runtime_error("high resolution timer unavailable");refresh();}
 void refresh(){
  SYSTEM_POWER_STATUS status{};
  bool ac=GetSystemPowerStatus(&status)&&status.ACLineStatus==1;
  SetThreadExecutionState(ES_CONTINUOUS|(ac?ES_SYSTEM_REQUIRED:0));
 }
 ~Guard(){if(timer)CloseHandle(timer);SetThreadExecutionState(ES_CONTINUOUS);}
 void until(Clock::time_point target){
  auto remaining=chrono::duration_cast<chrono::nanoseconds>(target-Clock::now()).count();
  if(remaining<=0)return;
  LARGE_INTEGER due;due.QuadPart=-max(1LL,(long long)(remaining/100));
  if(!SetWaitableTimer(timer,&due,0,nullptr,nullptr,FALSE)||WaitForSingleObject(timer,5000)!=WAIT_OBJECT_0)lost=true;
 }
};
string stamp(){
 SYSTEMTIME t;GetSystemTime(&t);
 char text[50];snprintf(text,sizeof(text),"%04u-%02u-%02uT%02u:%02u:%02u.%03uZ",t.wYear,t.wMonth,t.wDay,t.wHour,t.wMinute,t.wSecond,t.wMilliseconds);
 return text;
}
double cpu(HANDLE h){
 FILETIME c,e,k,u;
 if(!GetProcessTimes(h,&c,&e,&k,&u))return -1;
 ULARGE_INTEGER a,b;a.LowPart=k.dwLowDateTime;a.HighPart=k.dwHighDateTime;b.LowPart=u.dwLowDateTime;b.HighPart=u.dwHighDateTime;
 return (a.QuadPart+b.QuadPart)*1.e-7;
}
PROCESS_MEMORY_COUNTERS_EX mem(HANDLE process){
 PROCESS_MEMORY_COUNTERS_EX m{};m.cb=sizeof(m);
 if(!GetProcessMemoryInfo(process,(PROCESS_MEMORY_COUNTERS*)&m,sizeof(m)))lost=true;
 return m;
}
struct Stats {
 vector<float> ms; double sum=0;float maxMs=0;int fallbacks=0,late=0;
 void add(Timing t,int requested,int hop){
  sum+=t.ms;ms.push_back(t.ms);maxMs=max(maxMs,t.ms);
  if(t.pitch!=requested)fallbacks++;
  if(t.ms>hop/48.f)late++;
 }
 string summary(){
  if(ms.empty())return "0,0,0,0,0,0,0";
  vector<float> copy=ms;
  sort(copy.begin(),copy.end());
  auto quant=[&](double p){return copy[max(0,(int)ceil(copy.size()*p)-1)];};
  ostringstream r;r<<fixed<<setprecision(6)<<ms.size()<<','<<sum/ms.size()<<','<<quant(.95)<<','<<quant(.99)<<','<<maxMs<<','<<late<<','<<fallbacks;
  return r.str();
 }
};
struct Report {
 int requested,hop,seconds;
 HANDLE child;
 int written=0,fallbacks=0,changes=0;
 double childCpu=0,hostCpu=0,previous=0;
 unsigned long long lastIn=0,lastOut=0;
 int lastPackets=0,lastLate=0,lastStarved=0;
 DWORD childId;
 ofstream blocks{"blocks.csv"},history{"metrics.csv"},events{"events.csv"},hourly{"hourly.csv"};
 Stats total,hour;
 Report(int a,int n,int seconds,HANDLE proc):requested(a),hop(n),seconds(seconds),child(proc){
  if(!blocks||!history||!events||!hourly)throw runtime_error("cannot create logs");
  childId=GetProcessId(proc);
  childCpu=cpu(child);hostCpu=cpu(GetCurrentProcess());
  total.ms.reserve(size_t(seconds*48000LL/hop)+64);hour.ms.reserve(42000);
  blocks<<"n,elapsed_s,ms,actual_f0\n";
  history<<"utc,elapsed_s,packets,blocks,child_pid,child_cpu_percent,parent_cpu_percent,child_private,child_working,parent_private,parent_working,in_now,out_now,in_mean,out_mean,in_max,out_max,over_budget,underruns,stalled_samples,fault,state,peak,max_lateness_ms,late_wakeups,zero_packets,ac,battery,unbiased_s\n";
  hourly<<"utc,hour,elapsed_s,hour_blocks,hour_mean_ms,hour_p95_ms,hour_p99_ms,hour_max_ms,hour_late,hour_fallbacks,blocks,mean_ms,p95_ms,p99_ms,max_ms,late,fallbacks,underruns,stalled_samples,fault,pid_changes,child_private,child_working\n";
  events<<"utc,elapsed_s,event,value,blocks\n";
 }
 void event(double at,const char* type,double value,int count){
  events<<stamp()<<','<<fixed<<setprecision(6)<<at<<','<<type<<','<<value<<','<<count<<endl;
 }
 void sample(Timing t){
  total.add(t,requested,hop);hour.add(t,requested,hop);
  blocks<<++written<<','<<fixed<<setprecision(6)<<t.at<<','<<t.ms<<','<<t.pitch<<'\n';
  if(t.ms>hop/48.f)event(t.at,"over_budget_ms",t.ms,written);
  if(t.pitch!=requested&&fallbacks++==0)event(t.at,"first_fallback",t.pitch,written);
 }
 void resource(Point p){
  auto a=mem(child),b=mem(GetCurrentProcess());
  double now=cpu(child),self=cpu(GetCurrentProcess()),dt=p.at-previous;
  if(dt<=0||p.packets<=lastPackets)return;
  double scale=100./(dt*max(1u,thread::hardware_concurrency()));
  SYSTEM_POWER_STATUS power{};GetSystemPowerStatus(&power);
  ULONGLONG active=0;QueryUnbiasedInterruptTime(&active);
  history<<stamp()<<','<<fixed<<setprecision(5)<<p.at<<','<<p.packets<<','<<p.count<<','<<p.pid<<','
   <<(now-childCpu)*scale<<','<<(self-hostCpu)*scale<<','<<a.PrivateUsage<<','<<a.WorkingSetSize<<','<<b.PrivateUsage<<','<<b.WorkingSetSize<<','
   <<p.inq<<','<<p.outq<<','<<(p.inSum-lastIn)/double(p.packets-lastPackets)<<','<<(p.outSum-lastOut)/double(p.packets-lastPackets)<<','
   <<p.maxIn<<','<<p.maxOut<<','<<p.budget<<','<<p.starved<<','<<p.stalled<<','<<p.err<<','<<p.phase<<','<<p.peak<<','<<p.maxWake<<','
   <<p.misses<<','<<p.blank<<','<<int(power.ACLineStatus)<<','<<int(power.BatteryLifePercent)<<','<<active/1.e7<<endl;
  blocks.flush();previous=p.at;childCpu=now;hostCpu=self;lastIn=p.inSum;lastOut=p.outSum;lastPackets=p.packets;
  if(!history||!blocks||!events||!hourly)lost=true;
 }
 void checkpoint(int h,Point p){
  auto m=mem(child);
  hourly<<stamp()<<','<<h<<','<<fixed<<setprecision(4)<<p.at<<','<<hour.summary()<<','<<total.summary()<<','<<p.starved<<','<<p.stalled<<','<<p.err<<','<<changes<<','<<m.PrivateUsage<<','<<m.WorkingSetSize<<endl;
  cout<<"CHECKPOINT hour="<<h<<" t="<<p.at<<" blocks="<<written<<" late="<<total.late<<" underruns="<<p.starved<<" err="<<p.err<<" pid="<<p.pid<<endl;
  hour=Stats{};hour.ms.reserve(42000);
 }
 void loop(){
  int hourNumber=1,next=1;Point p{},last{};
  while(!finished||metrics.size()||samples.size()){
   Timing t;
   while(metrics.get(p)){
    while(written<p.count&&samples.get(t))sample(t);
    if(p.pid!=childId){changes++;event(p.at,"pid_change",p.pid,p.count);childId=p.pid;}
    if(p.starved!=lastStarved){lastStarved=p.starved;event(p.at,"underrun",p.starved,p.count);}
    if(p.late>5.0)event(p.at,"packet_late_ms",p.late,p.count);
    if(p.err&&p.err!=last.err)event(p.at,"engine_fault",p.err,p.count);
    if(p.due>=next){resource(p);next=next==1?10:next+10;}
    if(p.due>=hourNumber*3600&&p.due<seconds)checkpoint(hourNumber++,p);
    last=p;
   }
   if(finished){while(samples.get(t))sample(t);}
   else Sleep(10);
  }
  resource(last);
  if(last.due>=hourNumber*3600)checkpoint(hourNumber,last);
  cout<<fixed<<setprecision(6)<<"END utc="<<stamp()<<" elapsed_s="<<last.at<<" sent_frames="<<last.packets*240LL
    <<" observed="<<written<<" stats="<<total.summary()<<" runs="<<last.count<<" over_budget="<<last.budget
    <<" underruns="<<last.starved<<" stalled_samples="<<last.stalled<<" fault="<<last.err
    <<" pid_changes="<<changes<<" queue_in_max="<<last.maxIn<<" queue_out_max="<<last.maxOut<<" peak="<<last.peak
    <<" late_wakes="<<last.misses<<" max_wakeup_ms="<<last.maxWake<<" blank_packets="<<last.blank<<" lost="<<lost<<endl;
 }
};
vector<short> speech(const wchar_t* path){
 FILE* input=_wfopen(path,L"rb");if(!input)throw runtime_error("missing WAV");
 unsigned char head[44];vector<short> voice(288000);
 if(fread(head,1,44,input)!=44||memcmp(head,"RIFF",4)||memcmp(head+8,"WAVEfmt ",8)||memcmp(head+36,"data",4)||
    head[20]!=1||head[22]!=1||head[23]!=0||head[24]!=0x80||head[25]!=0xbb||head[26]!=0||head[27]!=0||head[34]!=16||
    fread(voice.data(),2,voice.size(),input)!=voice.size()||fgetc(input)!=EOF)throw runtime_error("expected verified 6s PCM mono 48k/16 WAV");
 fclose(input);return voice;
}
int execute(wchar_t** argv){
 int seconds=_wtoi(argv[4]),pitch=_wtoi(argv[5]),hopMs=_wtoi(argv[6]);
 if(seconds<1||seconds>86400||pitch<0||pitch>5||(hopMs!=70&&hopMs!=90&&hopMs!=110&&hopMs!=140))return 2;
 auto voice=speech(argv[3]);
 float settings[ControlCount]={0,0,0,0,0,0,0,0,-48,0,-18,3,0,-1,0,0,0,0,0,6,605,0,0,4,2,80,50,0,0};
 settings[PitchAlgo]=float(pitch);
 if(!configureV2(settings,ControlCount,nullptr,nullptr))return 3;
 chunkMs=hopMs;blendMs=20;modelShift=0;gateDb=-54;
 Guard guard;
 cout<<"INIT utc="<<stamp()<<" host_pid="<<GetCurrentProcessId()<<" request="<<pitch<<" seconds="<<seconds<<" input_hz=48000 packet=240 chunk="<<hopMs<<" reserve="<<knobs[Reserve]<<endl;
 auto worker=make_unique<AiWorker>(argv[1],argv[2]);ai=worker.get();
 auto init=Clock::now();
 while(!fault&&ai->state<2&&Clock::now()-init<chrono::seconds(70))Sleep(5);
 if(fault||ai->state<2){cout<<"INIT_FAIL utc="<<stamp()<<" fault="<<fault<<" state="<<ai->state.load()<<endl;return 10+fault.load();}
 isolated084::Handle link;
 link.h=OpenProcess(PROCESS_QUERY_INFORMATION|PROCESS_VM_READ|SYNCHRONIZE,FALSE,ai->processId.load());
 if(!link.h)throw runtime_error("no child handle");
 cout<<"READY utc="<<stamp()<<" child_pid="<<ai->processId<<" gpu="<<ai->gpu<<" hop="<<ai->hop
     <<" preload_ms="<<ai->preload<<" init_s="<<chrono::duration<double>(Clock::now()-init).count()<<endl;
 if(ai->hop!=48*hopMs)return 4;
 Report result(pitch,ai->hop,seconds,link.h);
 thread logs([&](){result.loop();});
 SetThreadPriority(GetCurrentThread(),THREAD_PRIORITY_ABOVE_NORMAL);
 isolated084::AudioTask014 audioTask;
 cout<<"SCHEDULER replay_mmcss="<<(audioTask.task!=nullptr)<<" priority="<<GetThreadPriority(GetCurrentThread())<<endl;
 int at=0,expected=seconds*200;
 float x[240],y[240];Point p{};origin=Clock::now();
 int lastUnderrun=0;
 for(int i=1;i<=expected;i++){
  if(i%12000==0)guard.refresh();
  guard.until(origin+chrono::milliseconds(5LL*i));
  p.at=elapsed();p.due=i*.005;p.late=max(0.,(p.at-p.due)*1000);
  if(p.late>5)p.misses++;
  p.maxWake=max(p.maxWake,p.late);
  for(float& val:x){val=voice[at]/32768.f;if(++at==int(voice.size()))at=0;}
  bool ok=ai->process({(i-1)*240LL,240,x,y});
  float power=0;
  for(float val:y){if(!isfinite(val))lost=true;power=max(power,abs(val));}
  if(power==0&&ai->playing)p.blank++;
  p.peak=max(p.peak,power);
  p.packets=i;p.inq=(int)ai->input.size();p.outq=(int)ai->output.size();
  p.maxIn=max(p.maxIn,p.inq);p.maxOut=max(p.maxOut,p.outq);
  p.inSum+=p.inq;p.outSum+=p.outq;
  p.starved=ai->underruns;p.stalled=ai->stalled;p.budget=ai->overBudget;
  p.count=ai->runs;p.pid=ai->processId;p.phase=ai->state;p.err=fault;
  if(p.starved!=lastUnderrun||p.late>5||i%20==0||!ok||p.err){
   if(!metrics.put(p))lost=true;
   lastUnderrun=p.starved;
  }
  if(!ok||p.err||lost){
   if(p.err==8)cerr<<"fault8 elapsed_s="<<p.at<<" stalled="<<p.stalled<<" hop="<<ai->hop
     <<" in="<<p.inq<<" out="<<p.outq<<" wakeup_late_ms="<<p.late<<endl;
   break;
  }
 }
 int target=(int)(240LL*p.packets/ai->hop);
 auto drain=Clock::now();
 while(ai->runs<target&&!fault&&Clock::now()-drain<chrono::seconds(2))Sleep(2);
 p.at=elapsed();p.late=0;p.err=fault;p.count=ai->runs;p.budget=ai->overBudget;p.starved=ai->underruns;p.stalled=ai->stalled;p.phase=ai->state;
 if(!metrics.put(p))lost=true;
 finished=true;logs.join();
 bool alive=WaitForSingleObject(link.h,0)==WAIT_TIMEOUT;
 bool passed=alive&&ai->gpu&&p.packets==expected&&p.at>=seconds-.005&&result.written==target&&p.count==target&&p.peak>1.e-4&&
   result.total.late==p.budget&&!p.starved&&!p.err&&!lost&&!result.changes&&!result.fallbacks;
 ai=nullptr;worker.reset();
 DWORD childEnd=0;WaitForSingleObject(link.h,5000);GetExitCodeProcess(link.h,&childEnd);
 if(childEnd!=0)passed=false;
 cout<<"CLOSE utc="<<stamp()<<" alive_before_close="<<alive<<" exit_code="<<childEnd<<" result="<<(passed?"COMPLETE":"INCOMPLETE")<<endl;
 if(p.err)return 10+p.err;
 return passed?0:8;
}
}
static void observe014(float elapsedMs,int pitch){
 using namespace probe014;
 if(!samples.put({elapsed(),elapsedMs,pitch}))lost=true;
}
int wmain(int argc,wchar_t** argv){
 if(argc!=7)return 2;
 try{return probe014::execute(argv);}
 catch(const exception& ex){cerr<<"probe error "<<ex.what()<<endl;return 70;}
}
