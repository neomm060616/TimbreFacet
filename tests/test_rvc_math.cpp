// Native math checks for v0.1.1: protect, indexRadius, F0 fallback helper.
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
atomic<float> knobs[1];
wstring featuresFile;
#include "../src/retrieval.hpp"

static int makeIndex(const char* path,float value,int rows){
    ofstream f(path,ios::binary|ios::trunc);
    vector<float> v(rows*768,value);
    f.write(reinterpret_cast<const char*>(v.data()),v.size()*sizeof(float));
    return f.good()?0:1;
}
int main(){
    const char* path="test_features_tmp.f32";
    if(makeIndex(path,1.0f,10)){cerr<<"write index failed\n";return 1;}
    featuresFile=L"test_features_tmp.f32";
    knobs[RetrievalKey]=100.f;
    vc::Retrieval r;
    float a[768],orig[768],voiced[768],unvoiced[768];
    for(int i=0;i<768;i++)a[i]=0.5f+0.001f*(i%7);
    copy_n(a,768,orig);
    r.apply(a,0.5f,0.f,0.f);
    copy_n(a,768,unvoiced);
    copy_n(orig,768,a);
    r.apply(a,0.5f,0.f,10.f);
    copy_n(a,768,voiced);
    double diff=0;for(int i=0;i<768;i++)diff=max(diff,(double)abs(unvoiced[i]-voiced[i]));
    if(diff>1e-6){cerr<<"protect=0.5 mismatch "<<diff<<"\n";return 2;}
    copy_n(orig,768,a);
    r.apply(a,0.0f,0.f,0.f);
    double clean=0;for(int i=0;i<768;i++)clean=max(clean,(double)abs(a[i]-orig[i]));
    if(clean>1e-6){cerr<<"protect=0 should keep orig, diff "<<clean<<"\n";return 3;}
    // All candidates are far from the query (cosine distance 2 > 0.05); radius must fall back.
    if(makeIndex(path,-1.0f,10)){cerr<<"rewrite index failed\n";return 4;}
    vc::Retrieval r2;
    for(int i=0;i<768;i++)a[i]=1.0f;
    copy_n(a,768,orig);
    r2.apply(a,0.5f,1.f,10.f);
    double fallback=0;for(int i=0;i<768;i++)fallback=max(fallback,(double)abs(a[i]-orig[i]));
    if(fallback>1e-6){cerr<<"indexRadius fallback mismatch "<<fallback<<"\n";return 5;}
    if(vc::effectiveF0(2,L"missing_f0_dir")!=0){cerr<<"missing rmvpe did not fallback\n";return 6;}
    if(vc::effectiveF0(1,L"missing_f0_dir")!=1){cerr<<"yin should stay yin\n";return 7;}
    remove(path);
    cout<<"PASS rvc math: protect=0.50 zero diff, protect=0 keeps orig, indexRadius fallback, missing rmvpe -> PM\n";
    return 0;
}
