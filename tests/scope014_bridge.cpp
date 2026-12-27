// Test build only. Feed known PCM through the actual native scope queue, with
// the same channel layout as the capture path. No test exports in the product.
#include "../src/audio.cpp"
API void feedScope014(const float* in,const float* out,int count,i64 pts){
 if(count>0&&count<=480)scope084.push(in,out,count,pts);
}
API unsigned scopeDepth014(){
 return scope084.write.load()-scope084.read.load();
}
