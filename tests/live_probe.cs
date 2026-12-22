using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
class LiveProbe {
 const string Lib="TimbreFacetCore.dll";
 [DllImport(Lib)] static extern int scan();
 [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int endpoint(int input,int i,System.Text.StringBuilder name,int id);
 [DllImport(Lib)] static extern int configureV2(float[] controls,int n,IntPtr spk,IntPtr index);
 [DllImport(Lib)] static extern void mixSettings(float[] values,int off);
 [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int startEngine(int mic,int head,int send,float[] p,string runtime,string model);
 [DllImport(Lib)] static extern void halt();
 [DllImport(Lib)] static extern int aiStatus(out float ms,out int count);
 [DllImport(Lib)] static extern int gpuActive();
 [DllImport(Lib)] static extern void streamStats([Out]int[] a);
 [DllImport(Lib)] static extern void stats([Out]double[] a);
 static int Main(string[] args){
  int seconds=int.Parse(args[0]),algo=int.Parse(args[1]),mic=-1;
  if(scan()!=0)return 1;
  var name=new System.Text.StringBuilder(512);
  for(int i=0;endpoint(1,i,name,0)!=0;i++){
   Console.WriteLine("{0} {1}",i,name);
   if((args.Length<4?mic<0:i==int.Parse(args[3]))&&System.Text.RegularExpressions.Regex.IsMatch(name.ToString(),"麦克风|Microphone",System.Text.RegularExpressions.RegexOptions.IgnoreCase)&&!System.Text.RegularExpressions.Regex.IsMatch(name.ToString(),"(?i)virtual|cable|voicemeeter|nvidia broadcast"))mic=i;
  }
  if(mic<0)return 2;
  var k=new float[29];if(args.Length>6)k[20]=int.Parse(args[6]);k[21]=algo;k[25]=int.Parse(args[5]);k[26]=50;
  if(configureV2(k,29,IntPtr.Zero,IntPtr.Zero)==0)return 3;
  mixSettings(new float[]{0,-60,-60,0,-60,int.Parse(args[4]),20},1);
  int err=startEngine(mic,-1,-1,new float[]{0,0,1,1,1,0,1},Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"onnxruntime.dll"),args[2]);
  Console.WriteLine("mic={0} start={1}",mic,err);
  if(err!=0)return 4;
  try{
   var a=new int[5];var d=new double[128];int count=0;
   var clock=Stopwatch.StartNew();
   while(clock.Elapsed.TotalSeconds<seconds){
    Thread.Sleep(1000);float ms;int phase=aiStatus(out ms,out count);stats(d);streamStats(a);
    Console.WriteLine("sec={0:F1} frames={1} phase={2} gpu={3} blocks={4} ms={5:F2} hop={6} queue={7} under={8} late={9} f0={10} fault={11} in={12:F5} out={13:F5}",clock.Elapsed.TotalSeconds,d[3],phase,gpuActive(),count,ms,a[0],a[1],a[2],a[3],a[4],d[4],d[0],d[1]);
    if(d[4]!=0)return 5;
   }
   return count>0&&a[4]==algo&&a[2]==0?0:6;
  }finally{halt();}
 }
}


