using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using F=System.Windows.FrameworkElement;

// 0.1.4-alpha.4: bounded scope consumer + real-time analysis (FFT/F0/spectrogram).
// Native audio thread never calls into WPF; visual.hpp provides a lock-free
// bounded ring. This class only polls it on a UI DispatcherTimer and drops old
// analysis frames when the native queue is full.
partial class Config {
 public bool analysisEnabled014=true,analysisPaused014=false;
 public int analysisMode014=0,analysisFps014=30,analysisFft014=2048;
 public string analysisWindow014="Hann",analysisScale014="对数频率",analysisColor014="蓝白";
 public double analysisSmooth014=0.6,analysisTimeZoom014=1,analysisAmpZoom014=1;
}
class AnalysisFrame014 {
 public float[] InWave=new float[256],OutWave=new float[256],FftDbIn=new float[256],FftDbOut=new float[256],PeakHoldIn=new float[256],PeakHoldOut=new float[256];
 public float[] F0In=new float[128],F0Out=new float[128];public int F0Count;
 public float[,] Spectrogram=new float[80,48];public float PeakFreqIn,PeakFreqOut;public double RmsIn,RmsOut,PeakIn,PeakOut,Ms,NoiseFloorDb,DynamicRangeDb;
 public int ClipsIn,ClipsOut;public long Frames,gaps;public bool Running;
 public float CurrentF0In=float.NaN,CurrentF0Out=float.NaN;
}
class AnalysisEngine014 {
 const int Capacity=131072;const int Channel=480;
 readonly float[] inRing=new float[Capacity],outRing=new float[Capacity];long total;int fftSize=2048;string window="Hann";
 readonly float[] holdIn=new float[8192],holdOut=new float[8192];readonly float[] lastFftIn=new float[8192],lastFftOut=new float[8192];
 readonly float[] histIn=new float[128],histOut=new float[128];int histAt;
 readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();long frames,gaps;int clipsIn,clipsOut;
 public bool Running;long Generation;
 [System.Runtime.InteropServices.DllImport("TimbreFacetCore.dll")] static extern long scopeSubscribe(int enable);
 [System.Runtime.InteropServices.DllImport("TimbreFacetCore.dll")] static extern int scopeNext(long generation,float[] wave,long[] metadata);
 readonly float[] wave=new float[960];readonly long[] meta=new long[8];
 public void Subscribe(bool on){if(on){Generation=scopeSubscribe(1);Running=Generation!=0;}else{scopeSubscribe(0);Running=false;}}
 public void Reset(){Array.Clear(inRing,0,Capacity);Array.Clear(outRing,0,Capacity);total=0;frames=gaps=0;clipsIn=clipsOut=0;Array.Clear(holdIn,0,holdIn.Length);Array.Clear(holdOut,0,holdOut.Length);Array.Clear(histIn,0,histIn.Length);Array.Clear(histOut,0,histOut.Length);histAt=0;}
 public int Poll(){
  if(!Running)return 0;int got=0;
  for(int k=0;k<24;k++){
   int n=scopeNext(Generation,wave,meta);
   if(n<0){Generation=scopeSubscribe(1);if(Generation==0)Running=false;break;}
   if(n==0)break;
   int len=Math.Min(Channel,n);long at=total;
   for(int i=0;i<len;i++){
    float a=wave[i],b=wave[480+i];inRing[at%Capacity]=a;outRing[at%Capacity]=b;
    if(Math.Abs(a)>=0.999f)clipsIn++;if(Math.Abs(b)>=0.999f)clipsOut++;
   }
   total+=len;frames++;gaps=meta[3];got++;
  }
  return got;
 }
 void ReadLast(float[] ring,float[] dst,int n){long at=total;for(int i=0;i<n;i++){long p=at-n+i;dst[i]=p>=0?ring[p%Capacity]:0f;}}
 static void Fft(float[] re,float[] im){int n=re.Length;for(int i=1,j=0;i<n;i++){int bit=n>>1;for(;j>=bit;bit>>=1)j-=bit;j+=bit;if(i<j){float t=re[i];re[i]=re[j];re[j]=t;t=im[i];im[i]=im[j];im[j]=t;}}for(int len=2;len<=n;len<<=1){double ang=-2*Math.PI/len;float wr=(float)Math.Cos(ang),wi=(float)Math.Sin(ang);for(int i=0;i<n;i+=len){float cr=1,sr=0;for(int j=0;j<len/2;j++){int u=i+j,v=u+len/2;float xr=re[v]*cr-im[v]*sr,xi=re[v]*sr+im[v]*cr;re[v]=re[u]-xr;im[v]=im[u]-xi;re[u]+=xr;im[u]+=xi;float ncr=cr*wr-sr*wi;sr=sr*wr+cr*wi;cr=ncr;}}}}
 static double WindowAt(int i,int n,string w){double t=(double)i/(n-1);if(w=="Hamming")return 0.54-0.46*Math.Cos(2*Math.PI*t);if(w=="Blackman")return 0.42-0.5*Math.Cos(2*Math.PI*t)+0.08*Math.Cos(4*Math.PI*t);if(w=="矩形")return 1;return 0.5-0.5*Math.Cos(2*Math.PI*t);}
 public static string Note(float hz){if(float.IsNaN(hz)||hz<=0)return "—";int midi=(int)Math.Round(69+12*Math.Log(hz/440.0,2));string[] nn={"C","C#","D","D#","E","F","F#","G","G#","A","A#","B"};return nn[(midi%12+12)%12]+(midi/12-1);}
 float DetectF0(float[] ring){const int n=2048;float[] x=new float[n];ReadLast(ring,x,n);double energy=0;for(int i=n/2;i<n;i++)energy+=x[i]*x[i];if(energy/(n/2)<1e-6)return float.NaN;int best=0;double bestv=0;int minLag=48000/1000,maxLag=48000/60;if(maxLag>=n-2)maxLag=n-3;for(int lag=minLag;lag<=maxLag;lag++){double num=0,d1=0,d2=0;for(int i=n/2;i<n-lag;i++){num+=x[i]*x[i+lag];d1+=x[i]*x[i];d2+=x[i+lag]*x[i+lag];}double v=num/Math.Sqrt(Math.Max(1e-12,d1*d2));if(v>bestv){bestv=v;best=lag;}}if(best==0||bestv<0.35)return float.NaN;return (float)(48000.0/best);}
 public AnalysisFrame014 Analyze(Config c){
  clock.Restart();var f=new AnalysisFrame014();f.Running=Running;f.Frames=frames;f.gaps=gaps;f.ClipsIn=clipsIn;f.ClipsOut=clipsOut;
  fftSize=Math.Max(256,Math.Min(8192,c.analysisFft014));if((fftSize&(fftSize-1))!=0)fftSize=2048;window=c.analysisWindow014;
  // Waveform min/max buckets over the visible zoom window (bounded 256 points).
  int waveN=Math.Max(480,(int)(48000*0.5*c.analysisTimeZoom014));
  var ri=new float[waveN];ReadLast(inRing,ri,waveN);var ro=new float[waveN];ReadLast(outRing,ro,waveN);
  for(int i=0;i<256;i++){int a=(int)((long)i*waveN/256),b=(int)((long)(i+1)*waveN/256);float mi=0,ma=0,mo=0,mb=0;for(int j=a;j<b&&j<waveN;j++){mi=Math.Min(mi,ri[j]);ma=Math.Max(ma,ri[j]);mo=Math.Min(mo,ro[j]);mb=Math.Max(mb,ro[j]);}f.InWave[i]=(float)((mi+ma)*.5*c.analysisAmpZoom014);f.OutWave[i]=(float)((mo+mb)*.5*c.analysisAmpZoom014);}
  double sqi=0,sqo=0;float pi=0,po=0;for(int i=0;i<waveN;i++){sqi+=ri[i]*ri[i];sqo+=ro[i]*ro[i];pi=Math.Max(pi,Math.Abs(ri[i]));po=Math.Max(po,Math.Abs(ro[i]));}
  f.RmsIn=Math.Sqrt(sqi/Math.Max(1,waveN));f.RmsOut=Math.Sqrt(sqo/Math.Max(1,waveN));f.PeakIn=pi;f.PeakOut=po;f.DynamicRangeDb=20*Math.Log10(Math.Max(1e-9,f.PeakIn-Math.Max(f.RmsIn,1e-9))/Math.Max(1e-9,f.RmsIn-0.0)+1);
  // FFT on last fftSize samples; input/output overlay, peak hold, smoothing.
  int n=fftSize;var re=new float[n];var im=new float[n];for(int ch=0;ch<2;ch++){
   ReadLast(ch==0?inRing:outRing,ri,Math.Min(n,waveN));int cp=Math.Min(n,waveN);Array.Copy(ri,0,re,0,Math.Min(cp,n));for(int i=cp;i<n;i++)re[i]=0;for(int i=0;i<n;i++){re[i]*=(float)WindowAt(i,n,window);im[i]=0;}Fft(re,im);
   float maxDb=-120;int maxBin=0;
   for(int bin=1;bin<n/2;bin++){double mag=Math.Sqrt(re[bin]*re[bin]+im[bin]*im[bin])/Math.Max(1,n/2);float db=(float)(20*Math.Log10(Math.Max(1e-9,mag)));if(db>maxDb){maxDb=db;maxBin=bin;}}
   for(int k=0;k<256;k++){int b2=Math.Max(0,Math.Min(n/2-1,(int)((double)k/255*(n/2-1))));double mag=Math.Sqrt(re[b2]*re[b2]+im[b2]*im[b2])/Math.Max(1,n/2);float db=(float)(20*Math.Log10(Math.Max(1e-9,mag)));float[] dst=ch==0?f.FftDbIn:f.FftDbOut;float[] prev=ch==0?lastFftIn:lastFftOut;float[] hold=ch==0?holdIn:holdOut;float sm=(float)Math.Max(0,Math.Min(1,c.analysisSmooth014));float val=(float)(prev[k]*sm+db*(1-sm));prev[k]=val;dst[k]=Math.Max(-120,Math.Min(0,val));hold[k]=Math.Max(dst[k],hold[k]*0.985f);float[] hdst=ch==0?f.PeakHoldIn:f.PeakHoldOut;hdst[k]=hold[k];}
   float pf=(float)(maxBin*48000.0/n);if(ch==0)f.PeakFreqIn=pf;else f.PeakFreqOut=pf;
   Array.Clear(re,0,n);Array.Clear(im,0,n);
  }
  // F0: input/output re-detected by autocorrelation; silent frames stay NaN.
  float fi=DetectF0(inRing),fo=DetectF0(outRing);f.CurrentF0In=fi;f.CurrentF0Out=fo;histIn[histAt]=fi;histOut[histAt]=fo;histAt=(histAt+1)%histIn.Length;for(int i=0;i<128;i++){int at=(histAt+i)%histIn.Length;f.F0In[i]=histIn[at];f.F0Out[i]=histOut[at];}f.F0Count=128;
  // Spectrogram: last 1.5 s STFT frames, 80x48 log-magnitude color cells.
  int fft=1024,hop=1024;int cols=80;for(int cidx=0;cidx<cols;cidx++){int end=waveN-(cols-1-cidx)*hop;var x=new float[fft];var y=new float[fft];for(int j=0;j<fft;j++){long p=total-end+j;x[j]=p>=0?inRing[p%Capacity]* (float)WindowAt(j,fft,"Hann"):0;y[j]=0;}Fft(x,y);for(int r=0;r<48;r++){double fr=Math.Pow(10,1.301+(Math.Log10(24000)-1.301)*r/47.0);int bin=Math.Max(0,Math.Min(fft/2-1,(int)(fr*fft/48000)));double mag=Math.Sqrt(x[bin]*x[bin]+y[bin]*y[bin])/ (fft/2);f.Spectrogram[cidx,r]=(float)Math.Max(0,Math.Min(1,(20*Math.Log10(Math.Max(1e-8,mag))+90)/90.0));}}
  f.NoiseFloorDb=20*Math.Log10(Math.Max(1e-9,Math.Min(f.RmsIn,f.RmsOut)+1e-9));f.Ms=clock.Elapsed.TotalMilliseconds;return f;
 }
}
class AnalysisView014:FrameworkElement {
 public AnalysisEngine014 Engine;public AnalysisFrame014 Frame;public int Mode;public string Scale="对数频率",ColorScheme="蓝白";
 static Brush B(string h){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(h));}
 protected override void OnRender(DrawingContext dc){
  double w=ActualWidth,h=ActualHeight;dc.DrawRectangle(B("#101522"),null,new Rect(0,0,w,h));
  if(Frame==null){DrawText(dc,"等待真实音频数据…",w/2-60,h/2-8,B("#94A3B8"));return;}
  var grid=B("#243044");var pIn=B("#5591FF");var pOut=B("#F59E0B");var soft=B("#94A3B8");
  if(Mode==0){DrawWave(dc,new Rect(0,0,w,h),Frame.InWave,pIn,Frame.OutWave,pOut,true);DrawText(dc,"输入",8,4,pIn);DrawText(dc,"输出",52,4,pOut);DrawText(dc,"处理 "+Frame.Ms.ToString("0.0")+" ms  Peak "+Db(Frame.PeakIn)+" dBFS / "+Db(Frame.PeakOut)+" dBFS",w-300,4,soft);return;}
  double pad=24;double waveH=(h-3*pad)/3.6;var rWave=new Rect(0,pad*0.4,w,waveH);var rFft=new Rect(0,rWave.Bottom+pad,w,waveH);var rSpec=new Rect(0,rFft.Bottom+pad,w,h-rFft.Bottom-pad-28);
  dc.DrawRectangle(null,new Pen(grid,1),rWave);DrawWave(dc,rWave,Frame.InWave,pIn,Frame.OutWave,pOut,false);
  DrawText(dc,"波形：输入 "+pIn+ " / 输出 "+pOut+"（真实 scope 输入/输出，未做延迟补偿）",8,2,soft);
  dc.DrawRectangle(null,new Pen(grid,1),rFft);for(int i=0;i<256;i+=32)dc.DrawLine(new Pen(grid,.5),new Point(rFft.X+i*rFft.Width/255,rFft.Y),new Point(rFft.X+i*rFft.Width/255,rFft.Bottom));
  for(int ch=0;ch<2;ch++){var arr=ch==0?Frame.FftDbIn:Frame.FftDbOut;var pen=new Pen(ch==0?pIn:pOut,1.3);Point last=new Point();for(int i=0;i<256;i++){double x=rFft.X+i*rFft.Width/255;double y=rFft.Bottom-(Math.Max(-100,Math.Min(0,arr[i]))+100)/100*rFft.Height;var pt=new Point(x,y);if(i>0)dc.DrawLine(pen,last,pt);last=pt;}}
  DrawText(dc,"FFT "+ (Frame.FftDbIn.Length>0? "2048":"") +" · 窗口 "+Scale+" · dBFS 0..-100 · 输入/输出叠加",8,rFft.Y+2,soft);
  // F0 panel labels
  string fi=float.IsNaN(Frame.CurrentF0In)?"无声帧":Frame.CurrentF0In.ToString("0.0")+" Hz · "+AnalysisEngine014.Note(Frame.CurrentF0In);
  string fo=float.IsNaN(Frame.CurrentF0Out)?"无声帧":Frame.CurrentF0Out.ToString("0.0")+" Hz · "+AnalysisEngine014.Note(Frame.CurrentF0Out);
  DrawText(dc,"F0 输入检测 "+fi+"  |  输出重检测 "+fo+"（自相关估计，非引擎目标；无声不生成）",8,rFft.Y+rFft.Height+2,soft);
  // Spectrogram grid cells
  for(int c=0;c<80;c++)for(int r0=0;r0<48;r0++){float v=Frame.Spectrogram[c,r0];byte cr,cg,cb;if(ColorScheme=="热力"){cr=(byte)(255*v);cg=(byte)(180*v*v);cb=(byte)(60*(1-v));}else if(ColorScheme=="灰度"){cr=cg=cb=(byte)(255*v);}else{cr=(byte)(20+80*v);cg=(byte)(40+160*v);cb=(byte)(80+175*v);}var br=new SolidColorBrush(Color.FromRgb(cr,cg,cb));dc.DrawRectangle(br,null,new Rect(rSpec.X+c*rSpec.Width/80,rSpec.Bottom-(r0+1)*rSpec.Height/48,rSpec.Width/80+.5,rSpec.Height/48+.5));}
  DrawText(dc,"声谱图 · 1024 点 Hann STFT · 时间历史（旧→新）· "+ColorScheme+" · 约 20 Hz–24 kHz",8,rSpec.Y+2,B("#FFFFFF"));
  DrawText(dc,"Peak "+Db(Frame.PeakIn)+" / "+Db(Frame.PeakOut)+" dBFS · RMS "+Db(Frame.RmsIn)+" / "+Db(Frame.RmsOut)+" dBFS · 削波 "+Frame.ClipsIn+"/"+Frame.ClipsOut+" · 帧 "+Frame.Frames+" · 丢帧 "+Frame.gaps,8,h-20,soft);
 }
 static string Db(double x){return x<=1e-9?"-∞":(20*Math.Log10(x)).ToString("0.0");}
 void DrawText(DrawingContext dc,string s,double x,double y,Brush b){var t=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,b,1.0);dc.DrawText(t,new Point(x,y));}
 void DrawWave(DrawingContext dc,Rect r,float[] a,Brush pa,float[] b,Brush pb,bool overlay){
  var penA=new Pen(pa,1);var penB=new Pen(pb,1);dc.DrawRectangle(null,new Pen(B("#243044"),1),r);
  for(int ch=0;ch<2;ch++){var arr=ch==0?a:b;double baseY=r.Y+r.Height*(ch==0?.5:.5);double half=r.Height*.42;Point last=new Point();for(int i=0;i<256;i++){double x=r.X+i*r.Width/255;double y=baseY-Math.Max(-1,Math.Min(1,arr[i]))*half;var pt=new Point(x,y);if(i>0)dc.DrawLine(ch==0?penA:penB,last,pt);last=pt;}}
 }
 protected override Size MeasureOverride(Size s){return new Size(double.IsInfinity(s.Width)?600:s.Width,Mode==0?180:580);}
}
partial class MainWindow {
 readonly AnalysisEngine014 analysisEngine014=new AnalysisEngine014();DispatcherTimer analysisTimer014;AnalysisView014 analysisView014;AnalysisFrame014 analysisFrame014;
 void analysisRefresh014(int targetPage){
  if(analysisTimer014==null){analysisTimer014=new DispatcherTimer(DispatcherPriority.Background);analysisTimer014.Tick+=delegate{if(conf.analysisPaused014||page!=0||analysisView014==null)return;analysisEngine014.Poll();analysisFrame014=analysisEngine014.Analyze(conf);analysisView014.Frame=analysisFrame014;analysisView014.Scale=conf.analysisScale014;analysisView014.ColorScheme=conf.analysisColor014;analysisView014.Mode=conf.analysisMode014;analysisView014.InvalidateVisual();};}
  if(targetPage==0&&conf.analysisEnabled014&&analysisView014!=null){
   analysisEngine014.Subscribe(true);analysisTimer014.Interval=TimeSpan.FromMilliseconds(1000.0/Math.Max(15,Math.Min(60,conf.analysisFps014)));if(!analysisTimer014.IsEnabled)analysisTimer014.Start();
  }else{if(analysisTimer014.IsEnabled)analysisTimer014.Stop();if(!conf.analysisEnabled014)analysisEngine014.Subscribe(false);}
 }
 F analysisPanel014(){
  analysisView014=new AnalysisView014{Engine=analysisEngine014,Mode=conf.analysisMode014,Scale=conf.analysisScale014,ColorScheme=conf.analysisColor014,Height=conf.analysisMode014==0?180:580};
  var fft=combo(new[]{"1024","2048","4096","8192"},conf.analysisFft014.ToString(),s=>{conf.analysisFft014=int.Parse(s);save();render();});
  var win=combo(new[]{"Hann","Hamming","Blackman","矩形"},conf.analysisWindow014,s=>{conf.analysisWindow014=s;save();render();});
  var scale=combo(new[]{"对数频率","线性频率"},conf.analysisScale014,s=>{conf.analysisScale014=s;save();render();});
  var color=combo(new[]{"蓝白","热力","灰度"},conf.analysisColor014,s=>{conf.analysisColor014=s;save();render();});
  var fps=combo(new[]{"15","30","60"},conf.analysisFps014.ToString(),s=>{conf.analysisFps014=int.Parse(s);save();render();});
  var smooth=new Slider{Minimum=0,Maximum=.95,Value=conf.analysisSmooth014,SmallChange=.05,Width=100,ToolTip="频谱平滑系数"};smooth.ValueChanged+=delegate{conf.analysisSmooth014=smooth.Value;};
  var tzoom=new Slider{Minimum=.5,Maximum=4,Value=conf.analysisTimeZoom014,SmallChange=.1,Width=100,ToolTip="波形时间缩放"};tzoom.ValueChanged+=delegate{conf.analysisTimeZoom014=tzoom.Value;};
  var azoom=new Slider{Minimum=.5,Maximum=4,Value=conf.analysisAmpZoom014,SmallChange=.1,Width=100,ToolTip="波形振幅缩放"};azoom.ValueChanged+=delegate{conf.analysisAmpZoom014=azoom.Value;};
  return box(stack(row("* 8 * 8 * 8 *",btn(conf.analysisMode014==0?"打开专业分析工作台":"回到简洁视图",delegate{conf.analysisMode014=conf.analysisMode014==0?1:0;save();render();},"accent"),null,btn(conf.analysisEnabled014?"关闭可视化":"开启可视化",delegate{conf.analysisEnabled014=!conf.analysisEnabled014;if(!conf.analysisEnabled014)analysisEngine014.Subscribe(false);save();render();}),null,btn(conf.analysisPaused014?"继续观察":"暂停观察",delegate{conf.analysisPaused014=!conf.analysisPaused014;save();render();}),null,btn("停止试听",LibraryStopPreview014)),
   gap(6),row("* 8 * 8 * 8 * 8 * 8 *",T("FFT",12,"sub"),fft,T("窗",12,"sub"),win,T("频率",12,"sub"),scale,T("颜色",12,"sub"),color,T("FPS",12,"sub"),fps),
   gap(6),row("* 8 * 8 * 8 *",T("平滑",12,"sub"),smooth,T("时间缩放",12,"sub"),tzoom,T("振幅缩放",12,"sub"),azoom),
   gap(8),box(analysisView014,"field",0,8,false),
   wrapNote("真实数据来自引擎 scope 环形缓冲区（有界32块，满时丢旧帧）。输入/输出时间未做算法延迟补偿，当前为未对齐视图；无声帧 F0 显示为无声帧。估计类指标不等同主观音质或音色相似度。")));
 }
}
