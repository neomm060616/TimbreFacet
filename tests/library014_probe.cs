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
class LibraryProbe014 {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Call(object w,string n,params object[] a){return w.GetType().GetMethod(n,flags).Invoke(w,a);}
 static object Get(object w,string n){return w.GetType().GetField(n,flags).GetValue(w);}
 static void Set(object w,string n,object v){w.GetType().GetField(n,flags).SetValue(w,v);}
 static IEnumerable<DependencyObject> Walk(DependencyObject d){yield return d;foreach(var c in LogicalTreeHelper.GetChildren(d))if(c is DependencyObject)foreach(var n in Walk((DependencyObject)c))yield return n;}
 static void Pump(){var f=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>f.Continue=false));Dispatcher.PushFrame(f);}
 static void Check(bool c,string s){if(!c)throw new Exception(s);Console.WriteLine("PASS "+s);}
 static void Shot(Window w,string p){w.UpdateLayout();var r=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);r.Render(w);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var f=File.Create(p))e.Save(f);}
 static void Model(string root,string name,string meta,bool content,bool feature){
  string d=Path.Combine(root,"models","rvc",name);Directory.CreateDirectory(d);File.WriteAllText(Path.Combine(d,"voice.onnx"),"probe");if(content)File.WriteAllText(Path.Combine(d,"content.onnx"),"probe");if(meta!=null)File.WriteAllText(Path.Combine(d,"voice.meta.json"),meta);if(feature)File.WriteAllBytes(Path.Combine(d,"features.f32"),new byte[768*4*2]);
 }
 [STAThread]static int Main(){string root=AppDomain.CurrentDomain.BaseDirectory;string[] names={"LibProbeSingle","LibProbeMulti","LibProbeBad"};try{
  foreach(string n in names){string d=Path.Combine(root,"models","rvc",n);if(Directory.Exists(d))Directory.Delete(d,true);}
  Model(root,"LibProbeSingle","{\"version\":\"v2\",\"sampleRate\":40000,\"featureDim\":768,\"frameSamples\":400,\"speakerCount\":1,\"speakerId\":0,\"f0\":1,\"speakerInfo\":[]}",true,true);
  Model(root,"LibProbeMulti","{\"version\":\"v1\",\"sampleRate\":48000,\"featureDim\":256,\"frameSamples\":480,\"speakerCount\":2,\"speakerId\":0,\"f0\":0,\"speakerInfo\":[{\"id\":0,\"name\":\"alice\"},{\"id\":1,\"name\":\"bob\"}]}",true,false);
  Model(root,"LibProbeBad","{bad json",true,false);
  var app=new Application();System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");string dir=Environment.GetEnvironmentVariable("TF_EVIDENCE014")??Path.GetFullPath("../../build/alpha3-evidence");Directory.CreateDirectory(dir);
  t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(dir,"profile/0.1.4/Guest"));
  var w=(Window)Activator.CreateInstance(t,true);app.MainWindow=w;w.Width=1520;w.Height=960;w.Show();Pump();
  var conf=Get(w,"conf");Set(conf,"animations014",false);Set(conf,"navigation014",0);Set(conf,"inspector014",false);Set(conf,"liveMode014",0);
  var list=(IList)Call(w,"ScanLibrary014",true);Check(list.Count>=3,"scan finds single/multi/broken models");
  Call(w,"go",6);Pump();Shot(w,Path.Combine(dir,"library-cards.png"));Check((int)Get(w,"page")==6,"library card view opens");
  Set(conf,"libraryView014","list");Set(conf,"librarySelected014","LibProbeMulti");Call(w,"render");Pump();Shot(w,Path.Combine(dir,"library-list.png"));
  Set(conf,"libraryView014","card");Set(conf,"librarySection014","异常模型");Call(w,"render");Pump();var bad=((IList)Call(w,"ScanLibrary014",false)).Cast<object>().First(x=>(string)x.GetType().GetField("Name").GetValue(x)=="LibProbeBad");Check((string)bad.GetType().GetField("Error").GetValue(bad)!="","broken model reports diagnostic");
  Set(conf,"librarySection014","全部音色");Set(conf,"librarySearch014","Multi");Call(w,"render");Pump();Check(((IList)Call(w,"ScanLibrary014",false)).Count>=3,"search/filter path renders");
  Set(conf,"librarySearch014","");Set(conf,"librarySelected014","LibProbeMulti");Call(w,"render");Pump();
  Shot(w,Path.Combine(dir,"library-detail.png"));
  w.Close();return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}finally{foreach(string n in names){try{string d=Path.Combine(root,"models","rvc",n);if(Directory.Exists(d))Directory.Delete(d,true);}catch{}}}}
}
