using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

class TrainCancelProbe {
 static BindingFlags flags=(BindingFlags)52; static Window w; static Type t;
 static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){var f=new DispatcherFrame();var tm=new DispatcherTimer(DispatcherPriority.Background,Dispatcher.CurrentDispatcher){Interval=TimeSpan.FromMilliseconds(30)};tm.Tick+=(s,e)=>{tm.Stop();f.Continue=false;};tm.Start();Dispatcher.PushFrame(f);tm.Stop();Thread.Sleep(5);}}
 static object F(string name){return t.GetField(name,flags).GetValue(w);}
 [STAThread] static void Main(string[] args){
  var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var asm=Assembly.LoadFrom("TimbreFacet.exe");t=asm.GetType("MainWindow");w=(Window)Activator.CreateInstance(t,true);w.ShowInTaskbar=false;w.WindowState=WindowState.Minimized;w.Show();Pump(400);
  var conf=F("conf");var ct=conf.GetType();
  string dataset=args.Length>0?args[0]:@"E:\实时变声器\软件\TimbreFacet-0.1.3-dev\qa_dataset";
  string exp=args.Length>1?args[1]:"qa_cancel";
  ct.GetField("trainMode").SetValue(conf,"single");
  ct.GetField("trainDataset").SetValue(conf,dataset);
  ct.GetField("trainExp").SetValue(conf,exp);
  ct.GetField("trainSr").SetValue(conf,"40k");
  ct.GetField("trainVersion").SetValue(conf,"v2");
  ct.GetField("trainUseF0").SetValue(conf,true);
  ct.GetField("trainF0").SetValue(conf,"pm");
  ct.GetField("trainEpochs").SetValue(conf,30);
  ct.GetField("trainBatch").SetValue(conf,1);
  ct.GetField("trainSaveEvery").SetValue(conf,30);
  ct.GetField("trainIndex").SetValue(conf,false);
  ct.GetField("trainExport").SetValue(conf,false);
  ct.GetField("trainResume").SetValue(conf,false);
  ct.GetField("trainGpus").SetValue(conf,"0");ct.GetField("trainFeatureGpus").SetValue(conf,"0");ct.GetField("trainRmvpeGpus").SetValue(conf,"0");
  t.GetField("page",flags).SetValue(w,8);
  t.GetMethod("render",flags).Invoke(w,null);Pump(200);
  t.GetMethod("startTraining",flags).Invoke(w,null);
  var sw=Stopwatch.StartNew();bool started=false;
  while(sw.ElapsedMilliseconds<300000){
   string log=(string)F("trainLog")??"";string stage=(string)F("trainStage")??"";
   if(stage.StartsWith("预检失败")){Console.WriteLine("preflight failed: "+stage+" error="+(string)F("trainError"));Console.Out.Flush();return;}
   if(log.Contains("Training epoch")){started=true;break;}
   Pump(200);
  }
  Console.WriteLine("started="+started+" stage="+F("trainStage"));
  if(started)t.GetMethod("stopTraining",flags).Invoke(w,null);
  sw.Restart();while(sw.ElapsedMilliseconds<30000&&(bool)F("trainBusy"))Pump(200);
  Console.WriteLine("busy="+F("trainBusy")+" stage="+F("trainStage")+" error="+F("trainError"));
  Console.Out.Flush();
 }
}
