#pragma once
// Windows adaptation of mobile-rvc rvc_engine.cpp (MIT, see vendor/mobile-rvc).
// Generalized for RVC v1/v2, 32/40/48 kHz, optional F0 and dynamic speaker_id.
#define ORT_API_MANUAL_INIT
#include "../vendor/ort/onnxruntime_cxx_api.h"
#include "../vendor/mobile-rvc/pitch.hpp"
#include <dxgi.h>
#include <random>
#include <future>
#include <memory>
#include <cstring>
#include <string>
#include <vector>
#include <algorithm>
#include <cmath>
#include <cstdint>

#include "retrieval.hpp"
#include "f0.hpp"
namespace vc {
constexpr int window=9680;
constexpr int frameMax=480;
inline HMODULE runtimeHandle=nullptr;
inline int bestAdapter(){
 IDXGIFactory* factory=nullptr;
 if(FAILED(CreateDXGIFactory(__uuidof(IDXGIFactory),(void**)&factory)))return -1;
 int index=-1;SIZE_T bestMemory=0;IDXGIAdapter* adapter=nullptr;
 for(UINT i=0;factory->EnumAdapters(i,&adapter)==S_OK;i++){
  DXGI_ADAPTER_DESC desc{};
  if(SUCCEEDED(adapter->GetDesc(&desc))&&desc.VendorId!=0x1414&&(index<0||desc.DedicatedVideoMemory>bestMemory)){
   index=i;bestMemory=desc.DedicatedVideoMemory;
   fprintf(stderr,"DirectML device %d %ls\n",index,desc.Description);
  }
  adapter->Release();
 }
 factory->Release();return index;
}
inline void loadRuntime(const std::wstring& path){
 static HMODULE module=nullptr;
 if(module)return;
 HMODULE h=LoadLibraryExW(path.c_str(),nullptr,LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR|LOAD_LIBRARY_SEARCH_SYSTEM32);
 if(!h)throw std::runtime_error("onnxruntime.dll");
 auto entry=(decltype(&OrtGetApiBase))GetProcAddress(h,"OrtGetApiBase");
 auto api=entry?entry()->GetApi(ORT_API_VERSION):nullptr;
 if(!api){FreeLibrary(h);throw std::runtime_error("ORT 1.22.1");}
 Ort::InitApi(api);module=runtimeHandle=h;
}
inline std::string readTextW(const std::wstring& path,size_t limit=1048576){
 HANDLE h=CreateFileW(path.c_str(),GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_WRITE,nullptr,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);
 if(h==INVALID_HANDLE_VALUE)return "";
 std::string out;char buf[8192];DWORD n=0;
 while(ReadFile(h,buf,sizeof(buf),&n,nullptr)&&n){out.append(buf,n);if(out.size()>limit)break;}
 CloseHandle(h);return out;
}
inline int metaInt(const std::string& s,const char* key,int fallback){
 std::string pat=std::string("\"")+key+"\"";auto p=s.find(pat);if(p==std::string::npos)return fallback;
 p=s.find(':',p+pat.size());if(p==std::string::npos)return fallback;++p;
 while(p<s.size()&&(s[p]==' '||s[p]=='\t'||s[p]=='\r'||s[p]=='\n'))++p;
 if(s.compare(p,4,"true")==0)return 1;if(s.compare(p,5,"false")==0)return 0;
 try{return std::stoi(s.substr(p));}catch(...){return fallback;}
}
inline int metaRate(const std::string& s,int fallback){
 int v=metaInt(s,"sampleRate",0);if(v)return v;
 auto p=s.find("\"sr\"");if(p!=std::string::npos){auto c=s.find(':',p);auto q=c==std::string::npos?std::string::npos:s.find('"',c+1);auto r=q==std::string::npos?std::string::npos:s.find('"',q+1);if(r!=std::string::npos){std::string tag=s.substr(q+1,r-q-1);if(tag=="32k")return 32000;if(tag=="40k")return 40000;if(tag=="48k")return 48000;}}
 return fallback;
}
struct Model {
 Ort::Env env{ORT_LOGGING_LEVEL_ERROR,"TimbreFacet"};
 Ort::SessionOptions opts;
 Ort::Session enc{nullptr},gen{nullptr};
 Ort::MemoryInfo mem=Ort::MemoryInfo::CreateCpu(OrtArenaAllocator,OrtMemTypeDefault);
 std::vector<float> history=std::vector<float>(window*3+48),samples=std::vector<float>(window);
 std::vector<int64_t> mask=std::vector<int64_t>(window,1);
 std::vector<float> features,noise=std::vector<float>(60*192),src;
 std::vector<float> tail,fade;
 bool useF0=true;
 int modelSr=40000,featDim=768,frameSamples=400,outSamples=9600,tailMax=800,speakerCount=1,speakerId=0;
 std::vector<std::string> genInputs;
 bool hasSpeakerInput=false,hasPitchInput=false,hasSourceInput=false;
 int64_t speakerValue=0;
 bool gpu=false;
 PythonF0 pythonPitch; int actualF0=0;bool warned=false;
 std::vector<double> pitchInput=std::vector<double>(window);
 int lastBlend=-1;
 int hop=6720,future=2880,alignment=0;
 double phase=0;
 float envelope=0,gate=0;
 std::mt19937 rng{772};
 std::normal_distribution<float> normal;
 std::wstring modelDir;
 std::unique_ptr<F0Onnx> f0;
 Retrieval index;
 Model(const std::wstring& dir){
  modelDir=dir;
  std::string meta=readTextW(dir+L"\\voice.meta.json");
  modelSr=metaRate(meta,40000);
  if(modelSr!=32000&&modelSr!=40000&&modelSr!=48000)throw std::runtime_error("unsupported model sample rate");
  featDim=metaInt(meta,"featureDim",768);
  if(featDim!=256&&featDim!=768)throw std::runtime_error("unsupported feature dimension");
  useF0=metaInt(meta,"f0",1)!=0;
  frameSamples=modelSr/100;
  outSamples=24*frameSamples;
  tailMax=std::max(1,modelSr/50);
  speakerCount=metaInt(meta,"speakerCount",1);
  speakerId=metaInt(meta,"speakerId",0);
  if(speakerId<0||speakerId>=speakerCount)speakerId=0;
  speakerValue=speakerId;
  features.assign(60*featDim,0.f);src.assign(outSamples,0.f);
  tail.assign(tailMax,0.f);fade.assign(tailMax,0.f);
  index.load(featDim);
  int f0request=int(knobs[PitchAlgo]+0.5f);
  if(useF0&&(f0request==2||f0request==3)){f0.reset(new F0Onnx(dir,f0request));if(!f0->ok)fprintf(stderr,"F0 %s unavailable (%s); fallback PM\n",f0request==2?"rmvpe":"fcpe",f0->reason.c_str());}
  auto open=[&](int id){
   opts.SetIntraOpNumThreads(opt(Threads,6));opts.SetInterOpNumThreads(1);
   opts.AddConfigEntry("session.intra_op.allow_spinning","0");
   opts.SetGraphOptimizationLevel(GraphOptimizationLevel::ORT_ENABLE_ALL);
   if(id<0&&knobs[Backend]==2)throw runtime_error("no DML adapter");
   if(id>=0){
    gpu=true;hop=chunkMs?chunkMs.load()*48:4320;future=1920;
    using Append=OrtStatus*(__stdcall*)(OrtSessionOptions*,int);
    auto append=(Append)GetProcAddress(runtimeHandle,"OrtSessionOptionsAppendExecutionProvider_DML");
    if(!append)throw std::runtime_error("DML unavailable");
    opts.DisableMemPattern();opts.SetExecutionMode(ExecutionMode::ORT_SEQUENTIAL);
    try{Ort::ThrowOnError(append(opts,id));}catch(const Ort::Exception&){throw runtime_error("DML unavailable");}
   }
   enc=Ort::Session(env,(dir+L"\\content.onnx").c_str(),opts);
   gen=Ort::Session(env,(dir+L"\\voice.onnx").c_str(),opts);
   if(enc.GetInputCount()!=2||gen.GetInputCount()<3)throw std::runtime_error("model inputs");
  };
  int device=knobs[Backend]==1?-1:bestAdapter();
  try{open(device);}catch(const std::exception&){
   if(device<0||knobs[Backend]!=0)throw;
   fprintf(stderr,"DirectML initialization failed, retrying CPU\n");
   enc=Ort::Session(nullptr);gen=Ort::Session(nullptr);opts=Ort::SessionOptions();
   gpu=false;hop=6720;future=2880;open(-1);
  }
  Ort::AllocatorWithDefaultOptions alloc;
  for(size_t i=0;i<gen.GetInputCount();++i){auto name=gen.GetInputNameAllocated(i,alloc);genInputs.emplace_back(name.get());}
  auto has=[&](const char* n){return std::find(genInputs.begin(),genInputs.end(),n)!=genInputs.end();};
  hasSpeakerInput=has("speaker_id");hasPitchInput=has("pitch");hasSourceInput=has("source");
  if(!has("phone")||!has("noise"))throw std::runtime_error("model inputs");
  if(useF0&&(!hasPitchInput||!hasSourceInput))throw std::runtime_error("F0 model missing pitch/source");
  if(!useF0&&(hasPitchInput||hasSourceInput))throw std::runtime_error("non-F0 model has pitch/source");
 }
 template<typename T> Ort::Value tensor(T* p,std::initializer_list<int64_t> shape){
  size_t n=1;for(auto d:shape)n*=d;
  return Ort::Value::CreateTensor<T>(mem,p,n,shape.begin(),shape.size());
 }
 static float* result(Ort::Value& v,std::vector<int64_t> shape){
  auto info=v.GetTensorTypeAndShapeInfo();
  if(info.GetElementType()!=ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT||info.GetShape()!=shape)throw std::runtime_error("shape");
  return v.GetTensorMutableData<float>();
 }
 void convert(const float* in,float* out){
  int selected=int(knobs[F0Reserve].load())-1;
  if(selected>=0&&selected<speakerCount)speakerId=selected;
  // 48 kHz capture -> filtered 16 kHz context, 30 ContentVec frames.
  memmove(history.data(),history.data()+hop,(history.size()-hop)*sizeof(float));
  std::copy_n(in,hop,history.end()-hop);
  // Filter kernel is defined below with a static lambda-free initializer.
  static float kernelInit[49];static bool kernelReady=false;
  if(!kernelReady){
   double sum=0;float kk[49];
   for(int k=-24;k<=24;k++){double w=.5+.5*cos(k*3.14159265359/24);sum+=kk[k+24]=float(w*(k?sin(k*.31*3.14159265359)/(k*3.14159265359):.31));}
   for(int k=0;k<49;k++)kernelInit[k]=kk[k]/float(sum);kernelReady=true;
  }
  for(int i=0;i<window;i++){float a=0;for(int k=0;k<49;k++)a+=history[3*i+k]*kernelInit[k];samples[i]=a;}
  int keep=opt(Context,605)*16;
  if(keep<window)fill_n(samples.data(),window-max(keep,4000),0.f);
  auto& x=pitchInput;
  rvc::PitchAcParams cfg;cfg.time_step=.010;cfg.pitch_floor=60;
  double first=0;
  int requestedF0=int(knobs[PitchAlgo]+0.5f);
  bool useYin=(requestedF0==1);
  bool useOnnx=useF0&&(requestedF0==2||requestedF0==3)&&f0.get()!=nullptr&&f0->ok&&f0->kind==(requestedF0==2?"rmvpe":"fcpe");
  bool onnxOk=false;
  float hz[60]{};
  bool& warnedOnnxF0=warned;
  auto encode=[this](){
   const char* cn[]={"input_values","attention_mask"},*co[]={"hidden_states"};
   Ort::Value ci[]={tensor(samples.data(),{1,window}),tensor(mask.data(),{1,window})};
   return enc.Run(Ort::RunOptions{nullptr},cn,ci,2,co,1);
  };
  std::future<std::vector<Ort::Value>> pending;
  // The Python pitch worker and the encoder only read the same PCM window.
  // Overlap their independent work just as for the ONNX pitch backends.
  if(useF0&&gpu&&(useOnnx||requestedF0==4||requestedF0==5))pending=std::async(std::launch::async,encode);
  if(useF0){
   if(requestedF0==4||requestedF0==5){onnxOk=pythonPitch.infer(requestedF0,samples.data(),hz);if(!onnxOk&&!warned){warned=true;fprintf(stderr,"Python F0 failed, check f0-worker.log; fallback PM\n");}}else if(useOnnx){
    onnxOk=f0->infer(samples.data(),(int)samples.size(),hz,60);
    if(!onnxOk&&!warnedOnnxF0){warnedOnnxF0=true;fprintf(stderr,"F0 ONNX inference failed; falling back to PM\n");}
   }else if((requestedF0==2||requestedF0==3)&&!warnedOnnxF0){
    warnedOnnxF0=true;fprintf(stderr,"F0 algorithm %d unavailable; falling back to PM\n",requestedF0);
   }
   if(!onnxOk&&(requestedF0==2||requestedF0==3))useYin=false;
   decltype(rvc::pitch_ac(x.data(),x.size(),16000,cfg,&first)) f;
   actualF0=onnxOk?requestedF0:useYin?1:0;
   if(!onnxOk&&!useYin)std::copy(samples.begin(),samples.end(),x.begin());
   if(!onnxOk&&!useYin)f=rvc::pitch_ac(x.data(),x.size(),16000,cfg,&first);
   float ratio=exp2f(modelShift.load()/12.f),threshold=powf(10.f,gateDb.load()/10.f);
   int64_t pitch[60];
   for(int i=0;i<60;i++){
    int at=(int)std::round((i*.01+.005-first)*100);
    if(!onnxOk)hz[i]=useYin?yin(samples.data()+clamp(i*160-214,0,window-588)):f.empty()?0:float(f[std::clamp(at,0,(int)f.size()-1)]);
    hz[i]*=ratio;
    float mel=1127*log1pf(hz[i]/700);
    const float lo=1127*log1pf(50.f/700),hi=1127*log1pf(1100.f/700);
    pitch[i]=(int64_t)std::nearbyint(std::clamp((mel-lo)*254/(hi-lo)+1,1.f,255.f));
   }
   auto hidden=pending.valid()?pending.get():encode();
   float* h=result(hidden[0],{1,30,featDim});
   for(int i=0;i<30;i++){index.apply(h+i*featDim,knobs[Protect]/100.f,knobs[IndexRadius],hz[std::min(i*2,59)]);for(int j=0;j<2;j++)copy_n(h+i*featDim,featDim,features.data()+(2*i+j)*featDim);}
   double p=phase;
   for(int i=0;i<24;i++){
    double step=hz[i+36]/double(modelSr);
    for(int j=0;j<frameSamples;j++){
     p+=step;p-=floor(p);
     src[i*frameSamples+j]=step?float(.1*sin(6.283185307*p)+.003*normal(rng)):normal(rng)/30;
    }
    if(i+1==hop/480)phase=p;
   }
   for(auto& a:noise)a=normal(rng);
   std::vector<const char*> gn;std::vector<Ort::Value> gv;
   for(const auto& n:genInputs){
    if(n=="phone"){gn.push_back(n.c_str());gv.push_back(tensor(features.data(),{1,60,(int64_t)featDim}));}
    else if(n=="pitch"){gn.push_back(n.c_str());gv.push_back(tensor(pitch,{1,60}));}
    else if(n=="noise"){gn.push_back(n.c_str());gv.push_back(tensor(noise.data(),{1,192,60}));}
    else if(n=="source"){gn.push_back(n.c_str());gv.push_back(tensor(src.data(),{1,1,(int64_t)outSamples}));}
    else if(n=="speaker_id"){speakerValue=speakerId;gn.push_back(n.c_str());gv.push_back(tensor(&speakerValue,{1}));}
    else throw std::runtime_error("unknown generator input: "+n);
   }
   const char* go[]={"audio"};
   auto wave=gen.Run(Ort::RunOptions{nullptr},gn.data(),gv.data(),gv.size(),go,1);
   float* y=result(wave[0],{1,1,(int64_t)outSamples});
   for(int j=0;j<outSamples;j++)if(!std::isfinite(y[j]))throw std::runtime_error("non-finite");
   int usedModel=int(double(hop+future)*modelSr/48000.0);
   int left=outSamples-usedModel;
   if(left<0)throw std::runtime_error("model window too small");
   y+=left;
   int blend=std::clamp(int(blendMs.load())*modelSr/1000,0,tailMax);
   int best=0;double score=-1e30;
   double tailEnergy=0;
   for(int j=0;j<blend;j++)tailEnergy+=tail[j]*tail[j];
   int searchMax=std::max(1,modelSr/100);
   for(int k=0;tailEnergy>1e-8&&k<=searchMax;k++){
    double num=0,den=1e-8;
    for(int j=0;j<blend;j++){double z=y[k+j];num+=z*tail[j];den+=z*z;}
    double s=num/sqrt(den);if(s>score){score=s;best=k;}
   }
   alignment=(int)llround(double(best)*48000.0/modelSr);
   y+=best;
   if(lastBlend!=blend){
    for(int i=0;i<blend;i++)fade[i]=.5f-.5f*cosf(3.14159265f*i/std::max(1,blend-1));
    lastBlend=blend;
   }
   for(int i=0;i<blend;i++){float w=fade[i];y[i]=tail[i]*(1-w)+y[i]*w;}
   int modelOutForHop=int(double(hop)*modelSr/48000.0);
   int tailLen=std::min(tailMax,outSamples-(left+best+modelOutForHop));
   if(tailLen<=0)throw std::runtime_error("tail window");
   std::copy_n(y+modelOutForHop,tailLen,tail.begin());
   int offset=outSamples-(hop+future)/3-320;
   double energy=0;
   for(int j=offset;j<offset+480;j++)energy+=samples[j]*samples[j];
   for(int i=0;i<hop;i++){
    int j=int(double(i)*modelSr/48000.0);float t=float(double(i)*modelSr/48000.0-j);
    if(i%3==0){
     int k=i/3;
     energy+=samples[offset+480+k]*samples[offset+480+k]-samples[offset+k]*samples[offset+k];
     envelope=std::max(float(energy/480),envelope*.994f);
    }
    float goal=std::clamp((envelope-threshold)/(threshold*3),0.f,1.f);
    gate+=(goal>gate?.007f:.0015f)*(goal-gate);
    out[i]=gate*std::clamp(y[j]+t*(y[j+1]-y[j]),-.99f,.99f);
   }
   return;
  }
  // F0=0 model: content + flow + plain NSF-free decoder; no pitch/source graph input.
  auto hidden=encode();
  float* h=result(hidden[0],{1,30,featDim});
  for(int i=0;i<30;i++){index.apply(h+i*featDim,knobs[Protect]/100.f,knobs[IndexRadius],0.f);for(int j=0;j<2;j++)copy_n(h+i*featDim,featDim,features.data()+(2*i+j)*featDim);}
  for(auto& a:noise)a=normal(rng);
  std::vector<const char*> gn;std::vector<Ort::Value> gv;
  for(const auto& n:genInputs){
   if(n=="phone"){gn.push_back(n.c_str());gv.push_back(tensor(features.data(),{1,60,(int64_t)featDim}));}
   else if(n=="noise"){gn.push_back(n.c_str());gv.push_back(tensor(noise.data(),{1,192,60}));}
   else if(n=="speaker_id"){speakerValue=speakerId;gn.push_back(n.c_str());gv.push_back(tensor(&speakerValue,{1}));}
   else throw std::runtime_error("unknown generator input: "+n);
  }
  const char* go[]={"audio"};
  auto wave=gen.Run(Ort::RunOptions{nullptr},gn.data(),gv.data(),gv.size(),go,1);
  float* y=result(wave[0],{1,1,(int64_t)outSamples});
  for(int j=0;j<outSamples;j++)if(!std::isfinite(y[j]))throw std::runtime_error("non-finite");
  int usedModel=int(double(hop+future)*modelSr/48000.0);
  int left=outSamples-usedModel;
  if(left<0)throw std::runtime_error("model window too small");
  y+=left;
  actualF0=0;
  int blend=std::clamp(int(blendMs.load())*modelSr/1000,0,tailMax);
  int best=0;double score=-1e30;
  double tailEnergy=0;
  for(int j=0;j<blend;j++)tailEnergy+=tail[j]*tail[j];
  int searchMax=std::max(1,modelSr/100);
  for(int k=0;tailEnergy>1e-8&&k<=searchMax;k++){
   double num=0,den=1e-8;
   for(int j=0;j<blend;j++){double z=y[k+j];num+=z*tail[j];den+=z*z;}
   double s=num/sqrt(den);if(s>score){score=s;best=k;}
  }
  alignment=(int)llround(double(best)*48000.0/modelSr);
  y+=best;
  if(lastBlend!=blend){for(int i=0;i<blend;i++)fade[i]=.5f-.5f*cosf(3.14159265f*i/std::max(1,blend-1));lastBlend=blend;}
  for(int i=0;i<blend;i++){float w=fade[i];y[i]=tail[i]*(1-w)+y[i]*w;}
  int modelOutForHop=int(double(hop)*modelSr/48000.0);
  int tailLen=std::min(tailMax,outSamples-(left+best+modelOutForHop));
  if(tailLen<=0)throw std::runtime_error("tail window");
  std::copy_n(y+modelOutForHop,tailLen,tail.begin());
  int offset=outSamples-(hop+future)/3-320;
  double energy=0;
  for(int j=offset;j<offset+480;j++)energy+=samples[j]*samples[j];
  float threshold=powf(10.f,gateDb.load()/10.f);
  for(int i=0;i<hop;i++){
   int j=int(double(i)*modelSr/48000.0);float t=float(double(i)*modelSr/48000.0-j);
   if(i%3==0){int k=i/3;energy+=samples[offset+480+k]*samples[offset+480+k]-samples[offset+k]*samples[offset+k];envelope=std::max(float(energy/480),envelope*.994f);}
   float goal=std::clamp((envelope-threshold)/(threshold*3),0.f,1.f);
   gate+=(goal>gate?.007f:.0015f)*(goal-gate);
   out[i]=gate*std::clamp(y[j]+t*(y[j+1]-y[j]),-.99f,.99f);
  }
 }
};
}
