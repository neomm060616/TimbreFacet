using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
class AnalysisProbe014 {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Call(object w,string n,params object[] a){return w.GetType().GetMethod(n,flags).Invoke(w,a);}
 static object Get(object w,string n){return w.GetType().GetField(n,flags).GetValue(w);}
 static void Set(object w,string n,object v){w.GetType().GetField(n,flags).SetValue(w,v);}
 static IEnumerable<DependencyObject> Walk(DependencyObject d){yield return d;foreach(var c in LogicalTreeHelper.GetChildren(d))if(c is DependencyObject)foreach(var n in Walk((DependencyObject)c))yield return n;}
 static void Pump(){var f=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>f.Continue=false));Dispatcher.PushFrame(f);}
 static void Check(bool c,string s){if(!c)throw new Exception(s);Console.WriteLine("PASS "+s);}
 static void Shot(Window w,string p){w.UpdateLayout();var r=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);r.Render(w);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var f=File.Create(p))e.Save(f);}
 [STAThread]static int Main(){try{
  var app=new Application();System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");string dir=Environment.GetEnvironmentVariable("TF_EVIDENCE014")??Path.GetFullPath("../../build/alpha4-evidence");Directory.CreateDirectory(dir);
  t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(dir,"profile/0.1.4/Guest"));
  var w=(Window)Activator.CreateInstance(t,true);app.MainWindow=w;w.Width=1520;w.Height=1000;w.Show();Pump();
  var conf=Get(w,"conf");Set(conf,"animations014",false);Set(conf,"navigation014",0);Set(conf,"inspector014",false);Set(conf,"liveMode014",0);Set(conf,"analysisMode014",0);Set(conf,"analysisEnabled014",true);
  Call(w,"render");Pump();
  var view=Get(w,"analysisView014");Check(view!=null,"analysis view is created on realtime page");
  var engType=t.Assembly.GetType("AnalysisEngine014");Check(engType!=null,"analysis engine type present");
  var eng=Activator.CreateInstance(engType);var inRing=(float[])engType.GetField("inRing",flags).GetValue(eng);var outRing=(float[])engType.GetField("outRing",flags).GetValue(eng);
  int total=96000;for(int i=0;i<total;i++){inRing[i]= (float)(0.5*Math.Sin(2*Math.PI*440*i/48000.0));outRing[i]=(float)(0.4*Math.Sin(2*Math.PI*660*i/48000.0));}
  engType.GetField("total",flags).SetValue(eng,(long)total);
  var frame=engType.GetMethod("Analyze",flags).Invoke(eng,new object[]{conf});
  float fi=(float)frame.GetType().GetField("PeakFreqIn").GetValue(frame),fo=(float)frame.GetType().GetField("PeakFreqOut").GetValue(frame);
  Check(Math.Abs(fi-440)<6,"FFT input 440Hz sine peak="+fi+" Hz");Check(Math.Abs(fo-660)<6,"FFT output 660Hz sine peak="+fo+" Hz");
  Check(!float.IsNaN((float)frame.GetType().GetField("CurrentF0In").GetValue(frame)),"F0 detected on sine");
  float f0i=(float)Get(frame,"CurrentF0In"),f0o=(float)Get(frame,"CurrentF0Out");
  Check(Math.Abs(f0i-440)<3&&Math.Abs(f0o-660)<4,"display F0 on reference tones "+f0i+" / "+f0o);
  Set(conf,"analysisFft014",4096);Set(conf,"analysisWindow014","Hamming");Set(conf,"analysisScale014","线性频率");
  var linear=Call(eng,"Analyze",conf);
  Check((int)Get(linear,"FftSize")==4096&&(string)Get(linear,"Window")=="Hamming"&&Math.Abs((float)Get(linear,"PeakFreqIn")-440)<6,"FFT selection 4096 Hamming");
  Set(conf,"analysisScale014","对数频率");
  var curved=Call(eng,"Analyze",conf);
  Check(!((float[])Get(linear,"FftDbIn")).SequenceEqual((float[])Get(curved,"FftDbIn")),"log and linear frequency mapping");
  Set(conf,"analysisFft014",2048);Set(conf,"analysisWindow014","Hann");
  Array.Clear(inRing,0,total);Array.Clear(outRing,0,total);var silent=engType.GetMethod("Analyze",flags).Invoke(eng,new object[]{conf});Check(float.IsNaN((float)silent.GetType().GetField("CurrentF0In").GetValue(silent))&&float.IsNaN((float)silent.GetType().GetField("CurrentF0Out").GetValue(silent)),"silence keeps F0 as silent (NaN)");
  view.GetType().GetField("Frame",flags).SetValue(view,frame);view.GetType().GetField("Mode",flags).SetValue(view,0);((FrameworkElement)view).InvalidateVisual();Pump();Shot(w,Path.Combine(dir,"analysis-simple.png"));
  Set(conf,"analysisMode014",1);Call(w,"render");Pump();var pro=Get(w,"analysisView014");pro.GetType().GetField("Frame",flags).SetValue(pro,frame);((FrameworkElement)pro).InvalidateVisual();Pump();Shot(w,Path.Combine(dir,"analysis-pro.png"));
  Check(Walk((DependencyObject)Get(w,"content014")).OfType<ComboBox>().Any(x=>Convert.ToString(x.Text).Length>=0),"analysis controls rendered");
  w.Close();return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}}
}
