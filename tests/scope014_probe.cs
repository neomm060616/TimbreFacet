using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class ScopeProbe014 {
 const BindingFlags fields=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
 [DllImport("TimbreFacetCore.dll")] static extern void feedScope014(float[] a,float[] b,int count,long pts);
 [DllImport("TimbreFacetCore.dll")] static extern uint scopeDepth014();
 static int failures;
 static object Get(object o,string name){return o.GetType().GetField(name,fields).GetValue(o);}
 static void Set(object o,string name,object value){o.GetType().GetField(name,fields).SetValue(o,value);}
 static object Call(object o,string name,params object[] values){return o.GetType().GetMethod(name,fields).Invoke(o,values);}
 static void Check(bool ok,string label){Console.WriteLine((ok?"PASS ":"FAIL ")+label);if(!ok)failures++;}
 static float[] Read(string path){
  byte[] b=File.ReadAllBytes(path);
  if(b.Length!=44+576000||BitConverter.ToInt32(b,24)!=48000||BitConverter.ToInt16(b,22)!=1||
     BitConverter.ToInt16(b,34)!=16||BitConverter.ToInt32(b,40)!=576000)throw new InvalidDataException(path);
  return Enumerable.Range(0,288000).Select(i=>BitConverter.ToInt16(b,44+2*i)/32768f).ToArray();
 }
 static void Render(Assembly asm,object frame,string path,int width,int mode){
  var view=(FrameworkElement)Activator.CreateInstance(asm.GetType("AnalysisView014"));
  Set(view,"Mode",mode);Set(view,"Frame",frame);
  int h=mode==1?580:180;
  view.Measure(new Size(width,h));view.Arrange(new Rect(0,0,width,h));view.UpdateLayout();
  var image=new RenderTargetBitmap(width,h,96,96,PixelFormats.Pbgra32);image.Render(view);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
  using(var stream=new FileStream(path,FileMode.CreateNew))png.Save(stream);
 }
 static void Channel(object eng,object frame,float[] wanted,int end,string ch){
  var ring=(float[])Get(eng,ch.ToLowerInvariant()+"Ring");
  int count=Math.Min(ring.Length,end);
  int wrong=0;for(int i=end-count;i<end;i++)if(ring[i%ring.Length]!=wanted[i])wrong++;
  Check(wrong==0,ch+" exact PCM after wrap, mismatched "+wrong+" / "+count);
  double peak=0,sq=0;
  for(int i=end-24000;i<end;i++){double x=wanted[i];peak=Math.Max(peak,Math.Abs(x));sq+=x*x;}
  double rms=Math.Sqrt(sq/24000),pr=(double)Get(frame,"Peak"+ch),rr=(double)Get(frame,"Rms"+ch);
  Check(Math.Abs(peak-pr)<1e-7&&Math.Abs(rms-rr)<1e-7,
        ch+" Peak="+pr.ToString("F7")+" expected="+peak.ToString("F7")+" RMS="+rr.ToString("F7")+" expected="+rms.ToString("F7"));
  var wave=(float[])Get(frame,ch+"Wave");
  Check(wave.Length==256&&wave.Any(v=>v!=0)&&wave.All(v=>!float.IsNaN(v)&&Math.Abs(v)<=1),ch+" waveform is finite / non-empty");
  var f0=(float[])Get(frame,"F0"+ch);
  int n=f0.Count(f=>!float.IsNaN(f)&&f>0);
  Check(n>0&&f0.All(f=>float.IsNaN(f)||(f>=60&&f<=1000)),ch+" F0 history, valid voiced entries="+n+", absent samples must be NaN");
 }
 [STAThread] static int Main(string[] args){
  try{
   RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
   var asm=Assembly.LoadFrom("TimbreFacet.exe");
   object eng=Activator.CreateInstance(asm.GetType("AnalysisEngine014"));
   object conf=Activator.CreateInstance(asm.GetType("Config"));
   Set(conf,"analysisMode014",1);
   float[] a=Read(args[0]),b=Read(args[1]),x=new float[480],y=new float[480];
   Call(eng,"Subscribe",true);
   object frame=null;
   var timings=new List<double>();
   const int end=216000;
   for(int i=0;i<end;i+=240){
    Array.Copy(a,i,x,0,240);Array.Copy(b,i,y,0,240);
    feedScope014(x,y,240,i);
    if((i+240)%2400!=0)continue;
    if((int)Call(eng,"Poll")!=10)throw new Exception("lost native scope packets");
    frame=Call(eng,"Analyze",conf);
    timings.Add((double)Get(frame,"Ms"));
    if(i+240==48000){
     var map=(float[,])Get(frame,"Spectrogram");
     double past=0,recent=0;
     for(int col=0;col<80;col++)for(int row=0;row<48;row++){
      if(col<32)past+=map[col,row];
      if(col>71)recent+=map[col,row];
     }
     Check(past==0&&recent>0,"STFT chronological boundary, oldest silence="+past.ToString("F5")+", recent speech="+recent.ToString("F5"));
    }
   }
   Check((long)Get(frame,"Frames")==end/240&&(long)Get(frame,"gaps")==0,"900 true scope packets without gaps");
   Channel(eng,frame,a,end,"In");Channel(eng,frame,b,end,"Out");
   Console.WriteLine("analysis timings n="+timings.Count+" mean_ms="+timings.Average().ToString("F3")+" p95_ms="+timings.OrderBy(v=>v).ElementAt(85).ToString("F3"));
   Render(asm,frame,"analysis-speech.png",1030,1);
   Render(asm,frame,"analysis-speech-small.png",410,1);
   Render(asm,frame,"wave-speech.png",800,0);
   Array.Clear(x,0,x.Length);Array.Clear(y,0,y.Length);
   for(int i=0;i<200;i++){
    feedScope014(x,y,480,end+480*i);
    if((i+1)%10==0)Call(eng,"Poll");
   }
   var mapAfter=(float[,])Get(Call(eng,"Analyze",conf),"Spectrogram");
   Check(mapAfter.Cast<float>().All(v=>v==0),"STFT reads no stale or future samples after ring wraps into two seconds of silence");
   Call(eng,"Reset");
   for(int i=0;i<40;i++)feedScope014(x,y,480,i*480);
   Check(scopeDepth014()==32,"native queue bounded even if analyzer falls behind");
   while((int)Call(eng,"Poll")>0){}
   feedScope014(x,y,480,40*480);Call(eng,"Poll");
   var silence=Call(eng,"Analyze",conf);
   Check((long)Get(silence,"gaps")==8,"native queue reports 8 discarded analyzer packets");
   Check(float.IsNaN((float)Get(silence,"CurrentF0In"))&&float.IsNaN((float)Get(silence,"CurrentF0Out"))&&
         (double)Get(silence,"PeakIn")==0&&(double)Get(silence,"RmsOut")==0,"silence, no F0 and zero levels");
   Check(((float[])Get(silence,"FftDbIn")).All(f=>f<=-119.99)&&((float[])Get(silence,"PeakHoldOut")).All(f=>f<=-119.99),
      "silence after Reset contains no previous FFT or peak history");
   Call(eng,"Subscribe",false);
   feedScope014(x,y,480,0);
   Check(scopeDepth014()==0&&(int)Call(eng,"Poll")==0,"disabled analyzer enqueues nothing");
   Console.WriteLine("FAILURES="+failures);
   return failures==0?0:1;
  }catch(Exception e){Console.WriteLine(e);return 2;}
 }
}
