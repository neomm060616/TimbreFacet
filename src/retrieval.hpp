#pragma once
#include <vector>
#include <string>
#include <cmath>
#include <algorithm>
#include <utility>
#include <cstdio>
using std::vector;using std::pair;using std::string;using std::wstring;
namespace vc {
inline bool f0AssetExists(const std::wstring& dir,const wchar_t* name){
 if(dir.empty()||!name)return false;
 std::wstring p=dir+L"\\"+name;FILE* f=_wfopen(p.c_str(),L"rb");if(!f)return false;fclose(f);return true;
}
inline int effectiveF0(int requested,const std::wstring& dir){
 if(requested==2)return f0AssetExists(dir,L"rmvpe.onnx")?2:0;
 if(requested==3)return f0AssetExists(dir,L"fcpe.onnx")?3:0;
 return requested;
}
// Bounded raw ContentVec rows (256-d v1 or 768-d v2). Search a 96-dimensional
// projection, then refine the best candidates with full distances.
struct Retrieval {
 vector<float> rows;
 int dim=768;
 void load(int dimension){
  dim=dimension;
  rows.clear();
  if(featuresFile.empty())return;
  FILE* f=_wfopen(featuresFile.c_str(),L"rb");
  if(!f)throw runtime_error("index inaccessible");
  fseek(f,0,SEEK_END);long size=ftell(f);rewind(f);
  long stride=long(dim)*4;
  if(dim!=256&&dim!=768||size<=0||size%stride||size>stride*4096){fclose(f);throw runtime_error("index size");}
  rows.resize(size/4);bool ok=fread(rows.data(),4,rows.size(),f)==rows.size();fclose(f);
  if(!ok||any_of(rows.begin(),rows.end(),[](float x){return !isfinite(x)||abs(x)>100;}))throw runtime_error("index data");
 }
  void apply(float* a,float protect=0.5f,float radius=0.f,float f0=0.f){
   if(rows.empty()||knobs[RetrievalKey]<=0)return;
   vector<float> orig(a,a+dim);
   float r=knobs[RetrievalKey]/100;if(rows.empty()||r<=0)return;
   for(int i=0;i<dim;i++)if(!isfinite(a[i]))return;
   pair<double,int> top[8];for(auto& p:top)p={1e300,0};
   double limit=0;if(radius>0){float t=std::clamp((radius-1.f)/999.f,0.f,1.f);limit=0.05+0.95*t;}
   int kept=0;
   int proj=std::min(96,dim);
   for(int j=0;j<int(rows.size());j+=dim){
    double d=0,an=0,bn=0,dot=0;
    for(int i=0;i<proj;i++){double e=double(a[i])-rows[j+i];d+=e*e;an+=double(a[i])*a[i];bn+=double(rows[j+i])*rows[j+i];dot+=double(a[i])*rows[j+i];}
    if(limit>0){double denom=sqrt(an*bn);double cos=denom>1e-9?dot/denom:0;double cd=1-cos;if(cd>limit)continue;}
    kept++;
    if(d<top[7].first){top[7]={d,j};for(int k=7;k&&top[k]<top[k-1];k--)swap(top[k],top[k-1]);}
   }
   if(kept==0)return;
   double total=0;vector<double> sum(dim,0.0);
  for(auto p:top)if(p.first<1e300){
   double d=.0001;auto b=rows.data()+p.second;
   for(int i=0;i<dim;i++){double e=double(a[i])-b[i];d+=e*e;}
   double w=1/(d*d);
   if(!(w>0)||!isfinite(w))continue;
   total+=w;for(int i=0;i<dim;i++)sum[i]+=w*b[i];
  }
   if(!(total>0)||!isfinite(total))return;
   float wProtect=(f0<1.f)?std::clamp(protect*2.f,0.f,1.f):1.f;
   for(int i=0;i<dim;i++){
    double blended=sum[i]/total;
    if(!isfinite(blended))return;
    double v=double(a[i])+double(r)*(blended-double(a[i]));
    if(!isfinite(v))return;
    double pv=double(orig[i])+(v-double(orig[i]))*double(wProtect);
    a[i]=float(pv);
   }
  }
};
float yin(const float* x){
 float dif[269]{},sum=0;
 for(int lag=1;lag<=268;lag++){
  float d=0;for(int i=0;i<320;i+=2){float e=x[i]-x[i+lag];d+=e*e;}
  sum+=d;dif[lag]=sum>1e-7f?lag*d/sum:1;
  if(lag>27&&dif[lag-1]<.15f&&dif[lag]>=dif[lag-1]){
   float a=dif[lag-2],b=dif[lag-1],c=dif[lag];
   return 16000.f/(lag-1+.5f*(a-c)/max(1e-7f,a+c-2*b));
  }
 }
 return 0;
}
}
