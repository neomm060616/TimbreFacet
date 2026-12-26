using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;

static class Safety {
 const BindingFlags fields=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
 static Window w;
 static object config;
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateHardLink(string name,string existing,IntPtr unused);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateSymbolicLink(string name,string existing,int flags);
 static object get(object owner,string key){return owner.GetType().GetField(key,fields).GetValue(owner);}
 static void set(object owner,string key,object value){owner.GetType().GetField(key,fields).SetValue(owner,value);}
 static object call(string name,params object[] args){return w.GetType().GetMethod(name,fields).Invoke(w,args);}
 static void pump(){var frame=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));Dispatcher.PushFrame(frame);}
 static IEnumerable<DependencyObject> walk(DependencyObject d){
  yield return d;
  foreach(object item in LogicalTreeHelper.GetChildren(d))
   if(item is DependencyObject)foreach(var x in walk((DependencyObject)item))yield return x;
 }
 static Button button(string label){return walk(w).OfType<Button>().First(b=>Convert.ToString(b.Content)==label);}
 static void press(Button button){button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));pump();}
 static bool dialog(Action operation,bool yes,string entry=null){
  bool seen=false;var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(60)};
  timer.Tick+=delegate{
   var d=Application.Current.Windows.Cast<Window>().FirstOrDefault(v=>v.Owner==w);
   if(d==null)return;
   timer.Stop();seen=true;
   if(entry!=null)walk(d).OfType<TextBox>().First().Text=entry;
   press(walk(d).OfType<Button>().First(b=>yes?b.IsDefault:b.IsCancel));
  };
  timer.Start();operation();timer.Stop();pump();return seen;
 }
 static void must(bool v,string test){if(!v)throw new Exception(test);Console.WriteLine("PASS "+test);}
 static string root;
 static string make(string name){
  var dir=Path.Combine(root,name);Directory.CreateDirectory(dir);
  File.WriteAllText(Path.Combine(dir,"voice.onnx"),"private test voice");
  File.WriteAllText(Path.Combine(dir,"content.onnx"),"private test encoder");
  File.WriteAllText(Path.Combine(dir,"voice.meta.json"),"{\"sampleRate\":40000,\"featureDim\":768,\"version\":\"v2\",\"speakerCount\":2,\"f0\":1}");
  File.WriteAllBytes(Path.Combine(dir,"features.f32"),new byte[3072]);
  return dir;
 }
 static object model(string name){return ((IEnumerable)call("ScanLibrary014",true)).Cast<object>().Single(e=>(string)get(e,"Name")==name);}
 static void blocked(string name){
  var dir=Path.Combine(root,name);var item=model(name);
  bool shown=dialog(()=>call("LibraryDeletePhysical014",item),false);
  must(!shown&&File.Exists(Path.Combine(dir,"voice.onnx"))&&((string)get(w,"error")).Length>0,"delete blocked before confirmation "+name);
 }
 [STAThread] static int Main(string[] args){
  try{
   var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   string run=AppDomain.CurrentDomain.BaseDirectory;
   root=Path.Combine(run,@"models\rvc");
   if(Directory.Exists(root))throw new Exception("a new sandbox is required");
   var help=make("AAA");var nested=make("Nested");var single=make("Single");make("Disposable");make("SharedViaPreset");
   string outside=Path.Combine(run,"external-shared.dat");File.WriteAllText(outside,"protected");
   Directory.CreateDirectory(Path.Combine(nested,"more"));
   must(CreateHardLink(Path.Combine(nested,@"more\shared.onnx"),outside,IntPtr.Zero),"nested link fixture");
   string hardlink=make("Linked");File.Delete(Path.Combine(hardlink,"content.onnx"));
   must(CreateHardLink(Path.Combine(hardlink,"content.onnx"),outside,IntPtr.Zero),"top-level link fixture");
   string symlink=make("Symlink");File.Delete(Path.Combine(symlink,"content.onnx"));
   must(CreateSymbolicLink(Path.Combine(symlink,"content.onnx"),outside,0),"symlink fixture");
   string users=make("UserFiles");File.WriteAllText(Path.Combine(users,"recording.wav"),"recording");
   var type=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");
   type.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(run,@"profile\0.1.4\Guest"));
   w=(Window)Activator.CreateInstance(type,true);w.Width=1260;w.Height=800;w.ShowActivated=false;w.Show();pump();
   config=get(w,"conf");set(config,"animations014",false);call("go",6);pump();
   if(args.Contains("--before")){
    must((bool)call("Hardlinked014",nested),"preflight recognizes nested hard link");
    w.Close();return 0;
   }
   blocked("Nested");blocked("Linked");blocked("Symlink");blocked("UserFiles");set(w,"running",true);blocked("AAA");set(w,"running",false);
   var preset=get(config,"current");
   set(get(preset,"mix"),"index",Path.Combine(root,@"SharedViaPreset\features.f32"));
   blocked("SharedViaPreset");
   set(get(preset,"mix"),"index","");
   var disposable=model("Disposable");
   using(var file=new FileStream(Path.Combine(root,@"Disposable\voice.onnx"),FileMode.Open,FileAccess.Read,FileShare.None))blocked("Disposable");
   must(dialog(()=>call("LibraryDeletePhysical014",disposable),false)&&Directory.Exists(Path.Combine(root,"Disposable")),"cancel physical delete");
   must(dialog(()=>call("LibraryDeletePhysical014",disposable),true)&&!Directory.Exists(Path.Combine(root,"Disposable")),"confirmed deletion of independent model");
   must(File.ReadAllText(outside)=="protected"&&File.ReadAllText(Path.Combine(users,"recording.wav"))=="recording","shared and unrelated files untouched");
   var item=model("Single");call("LibrarySelect014",item);pump();
   call("LibraryFavorite014",item);pump();
   must(((IList)get(config,"libraryFavorites014")).Contains("Single")&&((IList)get(config,"libraryRecent014"))[0].ToString()=="Single","favorite and recent");
   must(dialog(()=>press(button("创建分类")),true,"测试分类"),"category dialog");
   var cats=(IDictionary)get(config,"libraryCategories014");
   must(cats.Contains("测试分类")&&((IList)cats["测试分类"]).Contains("Single"),"category holds selected model");
   press(button("测试分类"));
   must((string)get(config,"librarySection014")=="测试分类"&&walk(w).OfType<TextBlock>().Any(b=>b.Text=="Single"),"category filter displays assigned model");
   var search=walk(w).OfType<TextBox>().First(b=>AutomationProperties.GetName(b)=="搜索音色");search.Text="Sing";press(button("搜索"));
   must((string)get(config,"librarySearch014")=="Sing","search button");
   press(button("切换列表视图"));must((string)get(config,"libraryView014")=="list","card to list");
   press(button("模型诊断"));must(((string)get(config,"libraryDiagnostic014")).Contains("768"),"metadata / index diagnostic");
   call("LibraryApplyRealtime014",item);pump();
   must((string)get(config,"modelDir")==single&&((string)get(get(config,"ai"),"index")).EndsWith("features.f32"),"apply real-time binding and index");
   call("LibraryApplyOffline014",item);pump();must((int)get(w,"page")==7,"offline application");
   call("go",6);call("LibraryRemoveRecord014",item);pump();
   must(((IList)get(config,"libraryHidden014")).Contains("Single")&&File.Exists(Path.Combine(single,"voice.onnx")),"hide retains file");
   w.Close();return 0;
  }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
 }
}
