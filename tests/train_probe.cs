using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

class TrainProbe {
 static BindingFlags flags=(BindingFlags)52; static Window w; static Type t;
 static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){var f=new DispatcherFrame();var tm=new DispatcherTimer(DispatcherPriority.Background,Dispatcher.CurrentDispatcher){Interval=TimeSpan.FromMilliseconds(30)};tm.Tick+=(s,e)=>{tm.Stop();f.Continue=false;};tm.Start();Dispatcher.PushFrame(f);tm.Stop();Thread.Sleep(5);}}
 static object F(string name){return t.GetField(name,flags).GetValue(w);}
 [STAThread] static void Main(string[] args){
  Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(true)){AutoFlush=true});
  var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var asm=Assembly.LoadFrom("TimbreFacet.exe");t=asm.GetType("MainWindow");if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TF_PROBE_HOME")))t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Environment.GetEnvironmentVariable("TF_PROBE_HOME"));w=(Window)Activator.CreateInstance(t,true);w.ShowInTaskbar=false;w.WindowState=WindowState.Minimized;w.Show();Pump(400);
  var conf=F("conf");var ct=conf.GetType();
  if(args.Length==0||!Directory.Exists(args[0]))throw new ArgumentException("Dataset directory required");
  string dataset=args[0];
  string exp=args.Length>1?args[1]:"qa_wpf";
  string mode=args.Length>2?args[2]:"single";
  string sr=args.Length>3?args[3]:"40k";
  string version=args.Length>4?args[4]:"v2";
  bool useF0=!(args.Length>5&&args[5]=="0");
  string f0=args.Length>6?args[6]:"pm";
  int exportSpeaker=args.Length>7?int.Parse(args[7]):-1;
  bool resume=!(args.Length>8&&args[8]=="0");
  ct.GetField("trainMode").SetValue(conf,mode);
  ct.GetField("trainDataset").SetValue(conf,dataset);
  ct.GetField("trainExp").SetValue(conf,exp);
  ct.GetField("trainSr").SetValue(conf,sr);
  ct.GetField("trainVersion").SetValue(conf,version);
  ct.GetField("trainUseF0").SetValue(conf,useF0);
  ct.GetField("trainF0").SetValue(conf,f0);
  ct.GetField("trainEpochs").SetValue(conf,args.Length>9?int.Parse(args[9]):1);
  ct.GetField("trainBatch").SetValue(conf,1);
  ct.GetField("trainSaveEvery").SetValue(conf,1);
  ct.GetField("trainIndex").SetValue(conf,true);
  ct.GetField("trainExport").SetValue(conf,true);
  ct.GetField("trainExportSpeaker").SetValue(conf,exportSpeaker);
  ct.GetField("trainResume").SetValue(conf,resume);
  ct.GetField("trainMultiUseManifest").SetValue(conf,false);
  ct.GetField("trainGpus").SetValue(conf,"0");
  ct.GetField("trainFeatureGpus").SetValue(conf,"0");
  ct.GetField("trainRmvpeGpus").SetValue(conf,"0");
  t.GetField("page",flags).SetValue(w,8);
  try{t.GetMethod("render",flags).Invoke(w,null);}catch(TargetInvocationException ex){Console.WriteLine("render error="+(ex.InnerException==null?ex.Message:ex.InnerException.Message));Console.Out.Flush();return;}
  Pump(300);
  t.GetMethod("startTraining",flags).Invoke(w,null);
  var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<600000){
   bool busy=(bool)F("trainBusy");string stage=(string)F("trainStage");
   if(!busy&&!string.IsNullOrEmpty(stage)&&(stage.StartsWith("训练完成")||stage.StartsWith("训练失败")||stage=="已取消"||stage=="预检失败"||stage=="清单生成失败"))break;Pump(300);
  }
  Console.WriteLine("busy="+F("trainBusy")+" stage="+F("trainStage")+" progress="+F("trainProgress")+" error="+F("trainError")+" exportNote="+F("trainExportNote"));
  Console.Out.Flush();
 }
}
