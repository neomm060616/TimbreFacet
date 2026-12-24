using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;

static class History014Test {
 const BindingFlags inst=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static Window window;
 static object conf;
 static string root,output;
 static object get(object instance,string name){return instance.GetType().GetField(name,inst).GetValue(instance);}
 static void set(object instance,string name,object value){instance.GetType().GetField(name,inst).SetValue(instance,value);}
 static object call(string name,params object[] args){return window.GetType().GetMethod(name,inst).Invoke(window,args);}
 static IEnumerable<DependencyObject> walk(DependencyObject target){
  yield return target;
  foreach(object item in LogicalTreeHelper.GetChildren(target))if(item is DependencyObject)
   foreach(var child in walk((DependencyObject)item))yield return child;
 }
 static void pump(){
  var frame=new DispatcherFrame();
  Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));Dispatcher.PushFrame(frame);
 }
 static void wait(Func<bool> predicate){
  var watch=Stopwatch.StartNew();
  while(!predicate()&&watch.Elapsed.TotalSeconds<20){pump();Thread.Sleep(15);}
  if(!predicate())throw new Exception("timeout");
 }
 static void require(bool ok,string test){if(!ok)throw new Exception(test);Console.WriteLine("PASS "+test);}
 static void shot(Window w,string name){
  w.UpdateLayout();
  var image=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);
  image.Render(w);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
  using(var file=File.Create(Path.Combine(root,name+".png")))enc.Save(file);
 }
 static IList live{get{return (IList)get(window,"taskItems014");}}
 static IList saved{get{return (IList)get(conf,"taskHistory014");}}
 static bool contains(IList set,string name){return set.Cast<object>().Any(item=>(string)get(item,"name")==name);}
 static bool visible(string name){return walk((DependencyObject)get(window,"content014")).OfType<TextBlock>().Any(t=>t.Text.Contains(name));}
 static object start(string name){
  var task=call("BeginTask014",name,"验收",false,new Action(()=>{}),null,"testing");
  call("MarkTaskRunning014",task);return task;
 }
 static object complete(string name,string status){
  object item=start(name);call("FinishTask014",item,status,output,"marker "+name);return item;
 }
 static void click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 static Button filter(string which){
  return walk((DependencyObject)get(window,"content014")).OfType<Button>().Single(x=>AutomationProperties.GetAutomationId(x)=="task-clear-"+which);
 }
 static void clear(string which,bool accept=true,Action inside=null){
  bool found=false;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
  timer.Tick+=delegate{
   Window dialog=Application.Current.Windows.Cast<Window>().FirstOrDefault(x=>x.Owner==window);
   if(dialog==null)return;
   timer.Stop();
   found=true;
   if(inside!=null)inside();
   shot(dialog,"confirm-"+which);
   click(walk(dialog).OfType<Button>().Single(x=>accept?x.IsDefault:x.IsCancel));
  };
  timer.Start();click(filter(which));timer.Stop();pump();
  require(found,"confirmation "+which+" "+accept);
 }
 static void runCases(){
  var good=complete("record-success","success");
  complete("record-fail","failed");complete("record-cancel","cancelled");
  var running=start("record-running");
  var waiting=call("BeginTask014","record-waiting","任务",false,new Action(()=>{}),null,"");
  require(live.Count==5&&saved.Count==3&&visible("record-success"),"A finished/current and active rows");
  clear("Success",false);require(live.Contains(good)&&saved.Count==3,"decline keeps everything");
  clear("Failure");require(!contains(live,"record-fail")&&!contains(saved,"record-fail")&&contains(saved,"record-cancel"),"B remove failed only");
  clear("Cancelled");require(!contains(saved,"record-cancel")&&!visible("record-cancel"),"C remove cancelled");
  string cfg=(string)get(window,"cfg");
  using(var locked=File.Open(cfg,FileMode.Open,FileAccess.Read,FileShare.None)){
   clear("Success");require(saved.Count==1&&live.Contains(good)&&visible("未清理"),"locked config rolls back UI and memory");
  }
  clear("Success");require(!live.Contains(good)&&!visible("record-success")&&saved.Count==0,"F remove completed in-session task");
  var dated=complete("old-result","成功");set(dated,"finished",DateTime.Now.AddDays(-8));set(saved[0],"finished",DateTime.Now.AddDays(-8));
  var now=complete("new-result","成功");set(now,"created",DateTime.Now.AddDays(-15));set(saved[0],"created",DateTime.Now.AddDays(-15));
  clear("Week");require(live.Contains(now)&&!live.Contains(dated)&&saved.Count==1,"F seven days uses completion, not creation");
  clear("All",true,()=>{complete("during-dialog","success");call("FinishTask014",running,"成功",output,"early");});
  require(contains(saved,"during-dialog")&&live.Contains(running)&&saved.Count==2&&!contains(saved,"new-result"),"I new and just-finished jobs survive modal loop");
  var remaining=start("ongoing");
  clear("All");require(live.Contains(remaining)&&live.Contains(waiting)&&live.Count==2&&saved.Count==0,"D+E waiting and running survive clear all");
  click(filter("All"));pump();
  require(live.Count==2&&saved.Count==0&&visible("没有符合条件"),"H repeated clear is a no-op");
  call("FinishTask014",remaining,"已取消",output,"late");
  call("FinishTask014",waiting,"失败",output,"late");
  clear("All");complete("persist-this","success");
  require(File.ReadAllText(output)=="preserve audio and exports","no file deletion");
  call("go",4);pump();call("go",0);pump();
  require(visible("persist-this")&&!visible("record-success"),"cached navigation refreshed");
  call("save");
 }
 static void copyUi(string speech){
  string source=Path.Combine(root,"copy-source"),copies=Path.Combine(root,"copies");
  Directory.CreateDirectory(source);
  File.Copy(speech,Path.Combine(source,"test.wav"));
  set(window,"datasetCopiesRoot014",copies);set(conf,"trainDataset",source);
  call("go",10);pump();
  set(window,"sepCurrentPrimary014",speech);set(window,"sepCurrentSecondary014",speech);
  set(conf,"sepCopySecondary014",true);
  Func<string,Button> named=s=>walk((DependencyObject)get(window,"content014")).OfType<Button>().Single(b=>Convert.ToString(b.Content)==s);
  click(named("复制到训练数据集副本"));click(named("取消复制"));
  wait(()=>get(window,"datasetCopyCts014")==null);
  require((string)get(live[0],"status")=="已取消","copy cancel button and task state");
  click(named("复制到训练数据集副本"));
  call("go",0);pump();
  wait(()=>get(window,"datasetCopyCts014")==null);
  string final=(string)get(live[0],"resultPath");
  require((string)get(live[0],"status")=="成功"&&Directory.GetFiles(final).Length==3&&Directory.GetFiles(source).Length==1,"copy, page switch and delivery");
  require(visible("创建训练数据集副本"),"copy status in task manager");
  clear("All");require(Directory.Exists(final),"copy remains after history cleanup");
 }
 [STAThread] public static int Main(string[] args){
  try{
   root=args[0];output=Path.Combine(root,"result.keep");
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var type=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");
   type.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(root,@"profile\0.1.4\Guest"));
   window=(Window)Activator.CreateInstance(type,true);window.Width=1200;window.Height=760;window.ShowActivated=false;
   window.Show();pump();conf=get(window,"conf");set(conf,"animations014",false);call("render");pump();
   if(args[1]=="restart"){
    require(saved.Count==1&&contains(saved,"persist-this")&&live.Count==0&&visible("persist-this"),"G fresh process loads only surviving history");
    clear("All");require(saved.Count==0&&!visible("persist-this"),"clear previous sessions only");
    copyUi(args[2]);
   }else if(args[1]=="final"){
    require(saved.Count==0&&File.ReadAllText(output)=="preserve audio and exports","G second restart still clean, output present");
   }else{File.WriteAllText(output,"preserve audio and exports");runCases();}
   window.Close();app.Shutdown();return 0;
  }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
 }
}
