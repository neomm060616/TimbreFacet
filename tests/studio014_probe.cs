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
class StudioProbe014 {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Call(object w,string n,params object[] a){return w.GetType().GetMethod(n,flags).Invoke(w,a);}
 static object Get(object w,string n){return w.GetType().GetField(n,flags).GetValue(w);}
 static void Set(object w,string n,object v){w.GetType().GetField(n,flags).SetValue(w,v);}
 static IEnumerable<DependencyObject> Walk(DependencyObject d){yield return d;foreach(var c in LogicalTreeHelper.GetChildren(d))if(c is DependencyObject)foreach(var n in Walk((DependencyObject)c))yield return n;}
 static void Pump(){var f=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>f.Continue=false));Dispatcher.PushFrame(f);}
 static void Check(bool c,string s){if(!c)throw new Exception(s);Console.WriteLine("PASS "+s);}
 static void Shot(Window w,string p){w.UpdateLayout();var r=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);r.Render(w);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var f=File.Create(p))e.Save(f);}
 static string ProjectRoot014(){var d=new DirectoryInfo(Environment.CurrentDirectory);for(int i=0;i<6&&d!=null;i++){if(File.Exists(Path.Combine(d.FullName,"VERSION"))&&Directory.Exists(Path.Combine(d.FullName,"src")))return d.FullName;d=d.Parent;}return Path.GetFullPath("../..");}
 [STAThread]static int Main(){try{
  var app=new Application();System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");
  string dir=Environment.GetEnvironmentVariable("TF_EVIDENCE014")??Path.GetFullPath("../../build/alpha2-evidence");Directory.CreateDirectory(dir);
  t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(dir,"profile/0.1.4/Guest"));
 string seed=Path.Combine(ProjectRoot014(),"build","probe-profile","0.1.3","Guest","preferences.json");string previous=Path.Combine(dir,"profile/0.1.3/Guest");Directory.CreateDirectory(previous);
  if(File.Exists(seed)&&!File.Exists(Path.Combine(previous,"preferences.json")))File.Copy(seed,Path.Combine(previous,"preferences.json"));
  var w=(Window)Activator.CreateInstance(t,true);app.MainWindow=w;w.Width=1440;w.Height=920;w.Show();Pump();
  var conf=Get(w,"conf");Set(conf,"animations014",false);Set(conf,"navigation014",0);Set(conf,"inspector014",false);Set(conf,"liveMode014",0);
  Call(w,"setPalette",0);Call(w,"render");Pump();
  Shot(w,Path.Combine(dir,"mode-standard.png"));Check((int)Get(conf,"liveMode014")==0,"standard live mode");
  Set(conf,"liveMode014",1);Call(w,"render");Pump();Shot(w,Path.Combine(dir,"mode-simple.png"));Check((int)Get(conf,"liveMode014")==1,"simple live mode");
  Set(conf,"liveMode014",2);Call(w,"render");Pump();Shot(w,Path.Combine(dir,"mode-expert.png"));Check((int)Get(conf,"liveMode014")==2,"expert live mode");
  Set(conf,"liveMode014",0);Call(w,"render");Pump();
  var ai=Get(conf,"ai");Call(w,"savePreset014","QA_ALPHA2");Check(((IDictionary)Get(conf,"voices")).Contains("QA_ALPHA2"),"preset saved");
  float before=(float)Get(ai,"pitch");Call(w,"saveAB014");Set(ai,"pitch",before+2f);float b=(float)Get(ai,"pitch");Call(w,"swapAB014");float after=(float)Get(ai,"pitch");Check(Math.Abs(after-before)<0.001f,"A/B swap restores saved parameters");Call(w,"swapAB014");
  Call(w,"go",4);Pump();Shot(w,Path.Combine(dir,"console-mixer.png"));Check((int)Get(w,"page")==4,"console page opens");
  Call(w,"go",0);Pump();
  w.Close();Console.WriteLine("PASS studio probe closed");return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}}
}
