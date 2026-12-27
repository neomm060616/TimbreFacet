using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using F=System.Windows.FrameworkElement;

// The native writer only pushes PCM into the existing bounded FIFO. One
// background consumer processes a snapshot of the display settings, never WPF.
partial class Config {
 public bool analysisEnabled014=true,analysisPaused014=false;
 public int analysisMode014=0,analysisFps014=30,analysisFft014=2048;
 public string analysisWindow014="Hann",analysisScale014="对数频率",analysisColor014="蓝白";
 public double analysisSmooth014=0.6,analysisTimeZoom014=1,analysisAmpZoom014=1;
}
sealed class AnalysisOptions014 {
 internal readonly int Size,WaveSamples;
 internal readonly string Window;
 internal readonly bool Log;
 internal readonly double Smooth,Gain;
 internal AnalysisOptions014(Config c){
  int n=c.analysisFft014;
  Size=n>=256&&n<=8192&&(n&(n-1))==0?n:2048;
  Window=c.analysisWindow014;Log=c.analysisScale014!="线性频率";
  Smooth=Math.Max(0,Math.Min(.95,c.analysisSmooth014));
  WaveSamples=(int)(24000*Math.Max(.5,Math.Min(4,c.analysisTimeZoom014)));
  Gain=Math.Max(.5,Math.Min(4,c.analysisAmpZoom014));
 }
}
class AnalysisFrame014 {
 public float[] InWave=new float[256],OutWave=new float[256],InMin=new float[256],OutMin=new float[256];
 public float[] FftDbIn=new float[256],FftDbOut=new float[256],PeakHoldIn=new float[256],PeakHoldOut=new float[256];
 public float[] F0In=new float[128],F0Out=new float[128];public int F0Count;
 public float[,] Spectrogram=new float[80,48];
 public float PeakFreqIn,PeakFreqOut;public double RmsIn,RmsOut,PeakIn,PeakOut,Ms,NoiseFloorDb,DynamicRangeDb;
 public int ClipsIn,ClipsOut,FftSize;public long Frames,gaps;public bool Running;
 public string Window;
 public float CurrentF0In=float.NaN,CurrentF0Out=float.NaN;
}
class AnalysisEngine014 {
 const int Capacity=131072,Channel=480,Columns=80,Rows=48,Step=1024;
 readonly float[] inRing=new float[Capacity],outRing=new float[Capacity];
 readonly float[] holdIn=new float[256],holdOut=new float[256],lastFftIn=new float[256],lastFftOut=new float[256];
 readonly float[] histIn=new float[128],histOut=new float[128],pitchSamples=new float[2048];
 readonly double[] correlation=new double[802];
 readonly float[,] spectrogram=new float[Columns,Rows];
 readonly float[] sx=new float[Step],sy=new float[Step],tap=new float[Step];
 readonly int[] specBins=new int[Rows+1],bins=new int[257];
 readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
 float[] fx,fy,window;
 int histAt,histCount,clipsIn,clipsOut,fftSize;
 string windowName;
 bool logScale,fftReady;
 long total,frames,gaps,lastColumn;
 public bool Running;internal long Generation;
 [System.Runtime.InteropServices.DllImport("TimbreFacetCore.dll")] static extern long scopeSubscribe(int enable);
 [System.Runtime.InteropServices.DllImport("TimbreFacetCore.dll")] static extern int scopeNext(long generation,[System.Runtime.InteropServices.Out]float[] wave,[System.Runtime.InteropServices.Out]long[] metadata);
 readonly float[] wave=new float[960];readonly long[] meta=new long[8];
 public AnalysisEngine014(){
  for(int i=0;i<Step;i++)tap[i]=(float)WindowAt(i,Step,"Hann");
  SetBins(specBins,Rows,Step,true);
  Reset();
 }
 public void Subscribe(bool on){
  Generation=scopeSubscribe(on?1:0);Running=Generation!=0;
 }
 public void Reset(){
  Array.Clear(inRing,0,Capacity);Array.Clear(outRing,0,Capacity);
  total=frames=gaps=lastColumn=0;clipsIn=clipsOut=histAt=histCount=0;
  Array.Clear(spectrogram,0,spectrogram.Length);fftReady=false;
  for(int i=0;i<histIn.Length;i++)histIn[i]=histOut[i]=float.NaN;
 }
 public int Poll(){return ReadPackets(Generation);}
 internal int ReadPackets(long generation){
  if(generation==0)return 0;
  int got=0;
  for(int k=0;k<32;k++){
   int n=scopeNext(generation,wave,meta);
   if(n<=0)break;
   int len=Math.Min(Channel,n);
   for(int i=0;i<len;i++){
    int at=(int)((total+i)%Capacity);
    float a=wave[i],b=wave[Channel+i];inRing[at]=a;outRing[at]=b;
    if(Math.Abs(a)>=0.999f)clipsIn++;if(Math.Abs(b)>=0.999f)clipsOut++;
   }
   total+=len;frames++;gaps=meta[3];got++;
  }
  return got;
 }
 void ReadLast(float[] ring,float[] dst,int n){
  long start=total-n;
  for(int i=0;i<n;i++)dst[i]=start+i>=0?ring[(start+i)%Capacity]:0;
 }
 static void Fft(float[] re,float[] im){int n=re.Length;for(int i=1,j=0;i<n;i++){int bit=n>>1;for(;j>=bit;bit>>=1)j-=bit;j+=bit;if(i<j){float t=re[i];re[i]=re[j];re[j]=t;t=im[i];im[i]=im[j];im[j]=t;}}for(int len=2;len<=n;len<<=1){double ang=-2*Math.PI/len;float wr=(float)Math.Cos(ang),wi=(float)Math.Sin(ang);for(int i=0;i<n;i+=len){float cr=1,sr=0;for(int j=0;j<len/2;j++){int u=i+j,v=u+len/2;float xr=re[v]*cr-im[v]*sr,xi=re[v]*sr+im[v]*cr;re[v]=re[u]-xr;im[v]=im[u]-xi;re[u]+=xr;im[u]+=xi;float ncr=cr*wr-sr*wi;sr=sr*wr+cr*wi;cr=ncr;}}}}
 static double WindowAt(int i,int n,string w){double t=(double)i/(n-1);if(w=="Hamming")return 0.54-0.46*Math.Cos(2*Math.PI*t);if(w=="Blackman")return 0.42-0.5*Math.Cos(2*Math.PI*t)+0.08*Math.Cos(4*Math.PI*t);if(w=="矩形")return 1;return 0.5-0.5*Math.Cos(2*Math.PI*t);}
 public static string Note(float hz){if(float.IsNaN(hz)||hz<=0)return "—";int midi=(int)Math.Round(69+12*Math.Log(hz/440.0,2));string[] nn={"C","C#","D","D#","E","F","F#","G","G#","A","A#","B"};return nn[(midi%12+12)%12]+(midi/12-1);}
 // Display-only autocorrelation. A missing pitch is a gap in the curve.
 float DetectF0(float[] ring){
  const int n=2048,first=48,last=800;
  var x=pitchSamples;ReadLast(ring,x,n);
  double energy=0;for(int i=n/2;i<n;i++)energy+=x[i]*x[i];
  if(energy/(n/2)<1e-6)return float.NaN;
  int best=0;double max=0;
  for(int lag=first-1;lag<=last+1;lag++){
   double num=0,d1=0,d2=0;
   for(int i=n/2;i<n-lag;i++){num+=x[i]*x[i+lag];d1+=x[i]*x[i];d2+=x[i+lag]*x[i+lag];}
   double v=num/Math.Sqrt(Math.Max(1e-12,d1*d2));correlation[lag]=v;
  }
  for(int i=first;i<=last;i++){
   double v=correlation[i];
   if(v>max&&v>=correlation[i-1]&&v>correlation[i+1]){max=v;best=i;}
  }
  if(best==0||max<.35)return float.NaN;
  // Prefer the fundamental period to a near-identical longer multiple.
  for(int i=first;i<best;i++)if(correlation[i]>=max*.97&&correlation[i]>=correlation[i-1]&&correlation[i]>correlation[i+1]){best=i;break;}
  return 48000f/best;
 }
 void Wave(float[] input,float[] upper,float[] lower,AnalysisOptions014 opt,out double peak,out double rms){
  int n=opt.WaveSamples;long start=total-n;double sum=0;peak=0;
  for(int i=0;i<256;i++){
   float lo=1,hi=-1;
   for(int j=i*n/256;j<(i+1)*n/256;j++){
    long pos=start+j;float v=pos>=0?input[pos%Capacity]:0;
    lo=Math.Min(lo,v);hi=Math.Max(hi,v);sum+=(double)v*v;
    peak=Math.Max(peak,Math.Abs(v));
   }
   lower[i]=(float)(lo*opt.Gain);upper[i]=(float)(hi*opt.Gain);
  }
  rms=Math.Sqrt(sum/n);
 }
 static void SetBins(int[] table,int count,int n,bool log){
  for(int k=0;k<count;k++){
   double f=log?20*Math.Pow(1200.0,(double)k/count):24000.0*k/count;
   table[k]=Math.Min(n/2-1,(int)Math.Round(f*n/48000));
  }
  table[count]=n/2;
 }
 static float PowerDb(float[] x,float[] y,int first,int last){
  double power=0;
  for(int i=first;i<Math.Max(first+1,last);i++)power=Math.Max(power,x[i]*x[i]+y[i]*y[i]);
  double mag=Math.Sqrt(power)/(x.Length*.5);
  return (float)Math.Max(-120,Math.Min(0,20*Math.Log10(Math.Max(1e-7,mag))));
 }
 void ConfigureFft(AnalysisOptions014 opt){
  if(fftSize==opt.Size&&windowName==opt.Window&&logScale==opt.Log)return;
  fftSize=opt.Size;windowName=opt.Window;logScale=opt.Log;fftReady=false;
  fx=new float[fftSize];fy=new float[fftSize];window=new float[fftSize];
  for(int i=0;i<fftSize;i++)window[i]=(float)WindowAt(i,fftSize,windowName);
  SetBins(bins,256,fftSize,logScale);
 }
 float Spectrum(float[] ring,float[] output,float[] previous,float[] hold,float[] peaks,AnalysisOptions014 opt){
  ReadLast(ring,fx,fftSize);
  for(int i=0;i<fftSize;i++){fx[i]*=window[i];fy[i]=0;}
  Fft(fx,fy);
  double max=0;int bin=0;
  for(int i=1;i<fftSize/2;i++){
   double p=fx[i]*fx[i]+fy[i]*fy[i];if(p>max){max=p;bin=i;}
  }
  for(int k=0;k<256;k++){
   float db=PowerDb(fx,fy,bins[k],bins[k+1]);
   previous[k]=output[k]=fftReady?(float)(previous[k]*opt.Smooth+db*(1-opt.Smooth)):db;
   peaks[k]=hold[k]=fftReady?Math.Max(output[k],hold[k]-.5f):output[k];
  }
  return bin*48000f/fftSize;
 }
 void Spectrogram(float[,] output){
  // Each column is one completed, non-overlapping 1024-sample Hann window.
  // Use absolute sample positions and never read ahead of the captured PCM.
  long newest=total/Step;
  lastColumn=Math.Max(lastColumn,newest-Columns);
  while(lastColumn<newest){
   long start=lastColumn*Step;
   for(int j=0;j<Step;j++){sx[j]=inRing[(start+j)%Capacity]*tap[j];sy[j]=0;}
   Fft(sx,sy);
   for(int r=0;r<Rows;r++){
    float db=PowerDb(sx,sy,specBins[r],specBins[r+1]);
    spectrogram[lastColumn%Columns,r]=Math.Max(0,(db+90)/90);
   }
   lastColumn++;
  }
  for(int col=0;col<Columns;col++)for(int r=0;r<Rows;r++)output[col,r]=spectrogram[(newest+col)%Columns,r];
 }
 public AnalysisFrame014 Analyze(Config c){return BuildFrame(new AnalysisOptions014(c),true);}
 internal AnalysisFrame014 BuildFrame(AnalysisOptions014 opt,bool detail){
  clock.Restart();
  var f=new AnalysisFrame014{Running=Running,Frames=frames,gaps=gaps,ClipsIn=clipsIn,ClipsOut=clipsOut,FftSize=opt.Size,Window=opt.Window};
  Wave(inRing,f.InWave,f.InMin,opt,out f.PeakIn,out f.RmsIn);
  Wave(outRing,f.OutWave,f.OutMin,opt,out f.PeakOut,out f.RmsOut);
  f.DynamicRangeDb=20*Math.Log10(Math.Max(1e-9,f.PeakIn)/Math.Max(1e-9,f.RmsIn));
  f.NoiseFloorDb=20*Math.Log10(Math.Max(1e-9,Math.Min(f.RmsIn,f.RmsOut)));
  if(detail){
   ConfigureFft(opt);
   f.PeakFreqIn=Spectrum(inRing,f.FftDbIn,lastFftIn,holdIn,f.PeakHoldIn,opt);
   f.PeakFreqOut=Spectrum(outRing,f.FftDbOut,lastFftOut,holdOut,f.PeakHoldOut,opt);
   fftReady=true;
   f.CurrentF0In=histIn[histAt]=DetectF0(inRing);
   f.CurrentF0Out=histOut[histAt]=DetectF0(outRing);
   histAt=(histAt+1)%histIn.Length;histCount=Math.Min(histCount+1,histIn.Length);
   for(int i=0;i<128;i++){int at=(histAt+i)%128;f.F0In[i]=histIn[at];f.F0Out[i]=histOut[at];}
   f.F0Count=histCount;
   Spectrogram(f.Spectrogram);
  }
  f.Ms=clock.Elapsed.TotalMilliseconds;
  return f;
 }
}
class AnalysisView014:FrameworkElement {
 public AnalysisEngine014 Engine;public AnalysisFrame014 Frame;public int Mode;public string Scale="对数频率",ColorScheme="蓝白";
 public string Empty="等待真实音频数据…";
 static Brush B(string h){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(h));b.Freeze();return b;}
 static readonly Brush background=B("#101522"),grid=B("#26334A"),pIn=B("#70A8FF"),pOut=B("#FFB348"),soft=B("#C3CEE2");
 static readonly Pen axis=new Pen(grid,1),aPen=new Pen(pIn,1.3),bPen=new Pen(pOut,1.3);
 readonly byte[] pixels=new byte[80*48*4];
 protected override void OnRender(DrawingContext dc){
  double w=ActualWidth,h=ActualHeight;
  if(w<32||h<32)return;
  dc.DrawRectangle(background,null,new Rect(0,0,w,h));
  if(Frame==null){DrawText(dc,Empty,Math.Max(8,w/2-60),h/2-8,soft);return;}
  var f=Frame;
  DrawText(dc,"输入",8,5,pIn);DrawText(dc,"输出",50,5,pOut);
  if(Mode==0){
   DrawText(dc,"Peak "+PairDb(f.PeakIn,f.PeakOut),102,5,soft);
   DrawWave(dc,new Rect(8,26,w-16,h-52));
   DrawText(dc,"RMS "+PairDb(f.RmsIn,f.RmsOut)+"     分析 "+f.Ms.ToString("0.0")+" ms",8,h-21,soft);
   return;
  }
  if(h<300)return;
  double slot=(h-148)/4,plot=w-16;
  DrawText(dc,"波形 · 输入与输出未做延迟补偿",102,5,soft);
  var wave=new Rect(8,26,plot,slot);
  var fft=new Rect(8,wave.Bottom+26,plot,slot);
  var pitch=new Rect(8,fft.Bottom+26,plot,slot);
  var spec=new Rect(8,pitch.Bottom+26,plot,slot);
  DrawWave(dc,wave);
  DrawText(dc,"FFT "+f.FftSize+" · "+f.Window+" · "+Scale+" · −100 至 0 dBFS",8,fft.Top-20,soft);
  GridLines(dc,fft);
  Curve(dc,fft,f.FftDbIn,aPen,false);Curve(dc,fft,f.FftDbOut,bPen,false);
  DrawText(dc,"F0  输入 "+Pitch(f.CurrentF0In)+"   /   输出 "+Pitch(f.CurrentF0Out)+(w>580?"   ·   自相关估计   60–1000 Hz":""),8,pitch.Top-20,soft);
  GridLines(dc,pitch);
  Curve(dc,pitch,f.F0In,aPen,true);Curve(dc,pitch,f.F0Out,bPen,true);
  DrawText(dc,"输入声谱图 · 1024 点 Hann · 1.71 秒 · 旧 → 新"+(w>490?"   ·   20 Hz–24 kHz":""),8,spec.Top-20,soft);
  for(int c=0;c<80;c++)for(int r=0;r<48;r++){
   float v=f.Spectrogram[c,r];int i=((47-r)*80+c)*4;
   if(ColorScheme=="热力"){pixels[i]=(byte)(60*(1-v));pixels[i+1]=(byte)(180*v*v);pixels[i+2]=(byte)(255*v);}
   else if(ColorScheme=="灰度"){pixels[i]=pixels[i+1]=pixels[i+2]=(byte)(255*v);}
   else{pixels[i]=(byte)(62+193*v);pixels[i+1]=(byte)(31+210*v);pixels[i+2]=(byte)(17+155*v*v);}
   pixels[i+3]=255;
  }
  var bitmap=System.Windows.Media.Imaging.BitmapSource.Create(80,48,96,96,PixelFormats.Bgra32,null,pixels,80*4);
  bitmap.Freeze();dc.DrawImage(bitmap,spec);
  DrawText(dc,"Peak "+PairDb(f.PeakIn,f.PeakOut)+"   RMS "+PairDb(f.RmsIn,f.RmsOut),8,h-39,soft);
  DrawText(dc,"削波 "+f.ClipsIn+"/"+f.ClipsOut+"   帧 "+f.Frames+"   丢帧 "+f.gaps+"   分析 "+f.Ms.ToString("0.0")+" ms",8,h-21,soft);
 }
 static string Pitch(float hz){return float.IsNaN(hz)?"无声帧":hz.ToString("0.0")+" Hz "+AnalysisEngine014.Note(hz);}
 static string Db(double x){return x<=1e-9?"−∞":(20*Math.Log10(x)).ToString("0.0");}
 static string PairDb(double a,double b){return Db(a)+" / "+Db(b)+" dBFS";}
 void DrawText(DrawingContext dc,string s,double x,double y,Brush b){
  var t=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),11,b,VisualTreeHelper.GetDpi(this).PixelsPerDip);
  t.MaxTextWidth=Math.Max(1,ActualWidth-x-5);t.MaxLineCount=1;t.Trimming=TextTrimming.CharacterEllipsis;
  dc.DrawText(t,new Point(x,y));
 }
 static void GridLines(DrawingContext dc,Rect r){
  dc.DrawRectangle(null,axis,r);
  for(int i=1;i<8;i++){double x=r.X+r.Width*i/8;dc.DrawLine(axis,new Point(x,r.Y),new Point(x,r.Bottom));}
  dc.DrawLine(axis,new Point(r.X,r.Y+r.Height*.5),new Point(r.Right,r.Y+r.Height*.5));
 }
 static void Curve(DrawingContext dc,Rect r,float[] values,Pen pen,bool pitch){
  var line=new StreamGeometry();
  using(var geom=line.Open()){
   bool start=true;
   for(int i=0;i<values.Length;i++){
    double v=values[i];
    if(double.IsNaN(v)||(pitch&&v<=0)){start=true;continue;}
    double norm=pitch?Math.Log(v/60)/Math.Log(1000.0/60):(v+100)/100;
    var pt=new Point(r.X+i*r.Width/(values.Length-1),r.Bottom-Math.Min(1,Math.Max(0,norm))*r.Height);
    if(start){geom.BeginFigure(pt,false,false);start=false;}
    else geom.LineTo(pt,true,false);
   }
  }
  line.Freeze();dc.DrawGeometry(null,pen,line);
 }
 void DrawWave(DrawingContext dc,Rect r){
  GridLines(dc,r);
  for(int ch=0;ch<2;ch++){
   var high=ch==0?Frame.InWave:Frame.OutWave;var low=ch==0?Frame.InMin:Frame.OutMin;
   var shape=new StreamGeometry();double mid=r.Top+r.Height/2,scale=r.Height*.48;
   using(var geom=shape.Open()){
    for(int i=0;i<256;i++){
     double x=r.Left+i*r.Width/255;
     var pt=new Point(x,mid-Math.Max(-1,Math.Min(1,high[i]))*scale);
     if(i==0)geom.BeginFigure(pt,false,false);else geom.LineTo(pt,true,false);
     geom.LineTo(new Point(x,mid-Math.Max(-1,Math.Min(1,low[i]))*scale),true,false);
    }
   }
   shape.Freeze();dc.DrawGeometry(null,ch==0?aPen:bPen,shape);
  }
 }
 protected override Size MeasureOverride(Size s){return new Size(double.IsInfinity(s.Width)?600:s.Width,Mode==0?180:580);}
}
partial class MainWindow {
 readonly AnalysisEngine014 analysisEngine014=new AnalysisEngine014();
 DispatcherTimer analysisTimer014;
 AnalysisView014 analysisView014;
 AnalysisFrame014 analysisFrame014;
 bool analysisPending014,analysisReset014=true;
 int analysisSession014;
 void analysisTick014(){
  if(analysisPending014||!analysisEngine014.Running||!running||page!=0||analysisView014==null)return;
  var opt=new AnalysisOptions014(conf);
  bool detail=conf.analysisMode014!=0,reset=analysisReset014;
  var view=analysisView014;int session=analysisSession014;
  var dispatcher=Dispatcher;long generation=analysisEngine014.Generation;
  analysisPending014=true;analysisReset014=false;
  // At most one job and one delivery. A slow display never backs up the writer.
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   AnalysisFrame014 frame=null;string problem=null;
   try{
    if(reset)analysisEngine014.Reset();
    if(analysisEngine014.ReadPackets(generation)>0)frame=analysisEngine014.BuildFrame(opt,detail);
   }catch(Exception ex){problem=ex.Message;}
   if(!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
    analysisPending014=false;
    if(session!=analysisSession014||view!=analysisView014||!analysisEngine014.Running)return;
    if(problem!=null){
     stopAnalysis014(true);error="音频可视化已暂停，"+problem;note(error);return;
    }
    if(frame==null)return;
    analysisFrame014=view.Frame=frame;view.InvalidateVisual();
   }));
  });
 }
 void stopAnalysis014(bool clear){
  if(analysisTimer014!=null)analysisTimer014.Stop();
  if(analysisEngine014.Running)analysisEngine014.Subscribe(false);
  analysisSession014++;analysisReset014=true;
  if(clear){
   analysisFrame014=null;
   if(analysisView014!=null){analysisView014.Frame=null;analysisView014.InvalidateVisual();}
  }
 }
 void analysisRefresh014(int targetPage){
  if(analysisTimer014==null){
   analysisTimer014=new DispatcherTimer(DispatcherPriority.Background);
   analysisTimer014.Tick+=delegate{analysisTick014();};
  }
  analysisTimer014.Interval=TimeSpan.FromMilliseconds(1000.0/Math.Max(15,Math.Min(60,conf.analysisFps014)));
  if(targetPage!=0||conf.liveMode014==1||!conf.analysisEnabled014||!running||analysisView014==null||conf.analysisPaused014){
   stopAnalysis014(!conf.analysisPaused014||!running||!conf.analysisEnabled014);return;
  }
  if(!analysisEngine014.Running){analysisEngine014.Subscribe(true);analysisReset014=true;}
  if(!analysisTimer014.IsEnabled)analysisTimer014.Start();
 }
 F analysisPanel014(){
  analysisView014=new AnalysisView014{Engine=analysisEngine014,Mode=conf.analysisMode014,Scale=conf.analysisScale014,ColorScheme=conf.analysisColor014,Height=conf.analysisMode014==0?180:580};
  if(!conf.analysisEnabled014){
   analysisView014.Empty="已关闭可视化";analysisView014.Height=52;
  }else if(conf.analysisPaused014){
   analysisView014.Empty="已暂停观察";analysisView014.Frame=analysisFrame014;
  }
  var fft=combo(new[]{"1024","2048","4096","8192"},conf.analysisFft014.ToString(),s=>{conf.analysisFft014=int.Parse(s);save();render();});
  var win=combo(new[]{"Hann","Hamming","Blackman","矩形"},conf.analysisWindow014,s=>{conf.analysisWindow014=s;save();render();});
  var scale=combo(new[]{"对数频率","线性频率"},conf.analysisScale014,s=>{conf.analysisScale014=s;save();render();});
  var color=combo(new[]{"蓝白","热力","灰度"},conf.analysisColor014,s=>{conf.analysisColor014=s;save();render();});
  var fps=combo(new[]{"15","30","60"},conf.analysisFps014.ToString(),s=>{conf.analysisFps014=int.Parse(s);save();render();});
  var smooth=new Slider{Minimum=0,Maximum=.95,Value=conf.analysisSmooth014,SmallChange=.05,HorizontalAlignment=HorizontalAlignment.Stretch,ToolTip="频谱平滑系数"};smooth.ValueChanged+=delegate{conf.analysisSmooth014=smooth.Value;};
  var tzoom=new Slider{Minimum=.5,Maximum=4,Value=conf.analysisTimeZoom014,SmallChange=.1,HorizontalAlignment=HorizontalAlignment.Stretch,ToolTip="波形时间缩放"};tzoom.ValueChanged+=delegate{conf.analysisTimeZoom014=tzoom.Value;};
  var azoom=new Slider{Minimum=.5,Maximum=4,Value=conf.analysisAmpZoom014,SmallChange=.1,HorizontalAlignment=HorizontalAlignment.Stretch,ToolTip="波形振幅缩放"};azoom.ValueChanged+=delegate{conf.analysisAmpZoom014=azoom.Value;};
  return box(stack(row("* 8 * 8 * 8 *",btn(conf.analysisMode014==0?"打开专业分析工作台":"回到简洁视图",delegate{conf.analysisMode014=conf.analysisMode014==0?1:0;save();render();},"accent"),null,btn(conf.analysisEnabled014?"关闭可视化":"开启可视化",delegate{conf.analysisEnabled014=!conf.analysisEnabled014;save();render();}),null,btn(conf.analysisPaused014?"继续观察":"暂停观察",delegate{conf.analysisPaused014=!conf.analysisPaused014;save();render();}),null,btn("停止试听",LibraryStopPreview014)),
   gap(8),row("* 8 * 8 * 8 * 8 *",
    stack(T("FFT",12,"sub"),fft),null,stack(T("窗",12,"sub"),win),null,stack(T("频率",12,"sub"),scale),null,
    stack(T("颜色",12,"sub"),color),null,stack(T("FPS",12,"sub"),fps)),
   gap(8),row("* 8 * 8 *",stack(T("平滑",12,"sub"),smooth),null,stack(T("时间缩放",12,"sub"),tzoom),null,stack(T("振幅缩放",12,"sub"),azoom)),
   gap(8),box(analysisView014,"field",0,8,false),
   wrapNote("真实数据来自引擎 scope 环形缓冲区（容量 32 块，满时跳过新到的分析帧）。输入和输出未做延迟补偿。F0 显示来自自相关估计，无声帧不连线。估计类指标不等同主观音质或音色相似度。")));
 }
}
