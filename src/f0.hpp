#pragma once
#include "python_f0.hpp"
// Optional RMVPE/FCPE ONNX F0 runner. It is deliberately conservative:
// a missing/unreadable/incompatible graph never interrupts audio; callers
// fall back to the existing PM extractor and report f0Used=pm.
#include <memory>
#include <string>
#include <vector>
#include <cstdio>
#include <cmath>
#include <algorithm>
namespace vc {
struct F0Onnx {
 std::unique_ptr<Ort::Env> env;
 std::unique_ptr<Ort::Session> session;
 std::string inputName,outputName,kind,reason;
 bool ok=false,audioInput=false;
 std::vector<int64_t> inShape;
 F0Onnx(const std::wstring& modelDir,int algo){
  kind=algo==2?"rmvpe":"fcpe";
  std::wstring path=modelDir+L"\\"+std::wstring(kind.begin(),kind.end())+L".onnx";
  FILE* f=_wfopen(path.c_str(),L"rb");
  if(!f){std::wstring base=modelDir+L"\\..\\_base\\"+std::wstring(kind.begin(),kind.end())+L".onnx";f=_wfopen(base.c_str(),L"rb");if(f)path=base;}
  if(!f){
   wchar_t exe[32768]{};
   auto len=GetModuleFileNameW(nullptr,exe,32768);
   if(len&&len<32768){
    std::wstring root(exe,len);
    path=root.substr(0,root.find_last_of(L"\\/"))+L"\\models\\rvc\\_base\\"+std::wstring(kind.begin(),kind.end())+L".onnx";
    f=_wfopen(path.c_str(),L"rb");
   }
  }
  if(!f){reason="missing";return;}
  fseek(f,0,SEEK_END);long size=ftell(f);fclose(f);
  if(size<1024){reason="too small";return;}
  try{
   env.reset(new Ort::Env(ORT_LOGGING_LEVEL_ERROR,"TimbreFacetF0"));
   Ort::SessionOptions opts;opts.SetIntraOpNumThreads(2);opts.SetInterOpNumThreads(1);
   session.reset(new Ort::Session(*env,path.c_str(),opts));
   if(session->GetInputCount()!=1||session->GetOutputCount()<1){reason="io count";return;}
   Ort::AllocatorWithDefaultOptions alloc;
   auto in=session->GetInputNameAllocated(0,alloc);inputName=in.get();
   auto out=session->GetOutputNameAllocated(0,alloc);outputName=out.get();
   auto inputType=session->GetInputTypeInfo(0);
   auto info=inputType.GetTensorTypeAndShapeInfo();
   if(info.GetElementType()!=ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT){reason="input type";return;}
   inShape=info.GetShape();
   audioInput=(inShape.size()==2&&(inShape[1]==-1||inShape[1]>0))||(inShape.size()==3&&inShape[1]==1);
   if(!audioInput){reason="mel/unsupported input";return;}
   ok=true;
  }catch(const std::exception& e){reason=e.what();ok=false;}
 }
 bool infer(const float* audio,int n,float* hz,int frames){
  if(!ok||!session||n<1)return false;
  try{
   std::vector<int64_t> shape;
   if(inShape.size()==2)shape={1,n};else shape={1,1,n};
   for(size_t i=0;i<inShape.size()&&i<shape.size();i++)if(inShape[i]>0&&inShape[i]!=shape[i])return false;
   Ort::MemoryInfo mem=Ort::MemoryInfo::CreateCpu(OrtArenaAllocator,OrtMemTypeDefault);
   Ort::Value input=Ort::Value::CreateTensor<float>(mem,const_cast<float*>(audio),n,shape.data(),shape.size());
   const char* in[]={inputName.c_str()};const char* out[]={outputName.c_str()};
   auto values=session->Run(Ort::RunOptions{nullptr},in,&input,1,out,1);
   if(values.empty())return false;
   auto info=values[0].GetTensorTypeAndShapeInfo();
   size_t count=info.GetElementCount();
   auto dims=info.GetShape();
   if(info.GetElementType()!=ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT||count!=size_t(frames)||dims.empty()||
      std::count(dims.begin(),dims.end(),frames)!=1)return false;
   float* p=values[0].GetTensorMutableData<float>();
   for(int i=0;i<frames;i++){
    float v=p[i];
    if(!std::isfinite(v)||v<0||v>4000)return false;
    hz[i]=v;
   }
   return true;
  }catch(...){ok=false;reason="runtime";return false;}
 }
};
}
