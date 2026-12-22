using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

class InferenceProbe {
 static BindingFlags flags=(BindingFlags)52; static Window w; static Type t;
 static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){var f=new DispatcherFrame();var tm=new DispatcherTimer(DispatcherPriority.Background,Dispatcher.CurrentDispatcher){Interval=TimeSpan.FromMilliseconds(30)};tm.Tick+=(s,e)=>{tm.Stop();f.Continue=false;};tm.Start();Dispatcher.PushFrame(f);tm.Stop();Thread.Sleep(5);}}
 static object F(string name){return t.GetField(name,flags).GetValue(w);}
 static object P(string name){return t.GetProperty(name,flags).GetValue(w,null);}
 [STAThread] static void Main(string[] args){
  var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var asm=Assembly.LoadFrom("TimbreFacet.exe");t=asm.GetType("MainWindow");
   string sandbox=Environment.GetEnvironmentVariable("TF_PROBE_HOME");
   if(!String.IsNullOrEmpty(sandbox))t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,sandbox);
   w=(Window)Activator.CreateInstance(t,true);w.ShowInTaskbar=false;w.WindowState=WindowState.Minimized;w.Show();Pump(400);
  var conf=F("conf");var ct=conf.GetType();
  string input=args.Length>0?args[0]:@"E:\实时变声器\真人录音\历史音频084\0.8.4开发项目\build\r26-live-20261217-054008.wav";
  string output=args.Length>1?args[1]:Path.Combine(Environment.CurrentDirectory,"_qa_native_infer.wav");
  ct.GetField("inferInput").SetValue(conf,input);
  ct.GetField("inferOutput").SetValue(conf,output);
  if(args.Length>2){int rs;if(int.TryParse(args[2],out rs))ct.GetField("inferResample").SetValue(conf,rs);}
  Console.WriteLine("modelDir="+P("modelDir"));
  t.GetField("page",flags).SetValue(w,7);
  try{t.GetMethod("render",flags).Invoke(w,null);}catch(TargetInvocationException ex){Console.WriteLine("render error="+(ex.InnerException==null?ex.Message:ex.InnerException.Message));Console.Out.Flush();return;}
  Pump(300);
  t.GetMethod("startInference",flags).Invoke(w,null);
  var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<180000){
   bool busy=(bool)F("inferenceBusy");string detail=(string)F("inferenceDetail");string err=(string)F("inferenceError");
   if(!busy&&(!string.IsNullOrEmpty(detail)||!string.IsNullOrEmpty(err)))break;Pump(200);
  }
  Console.WriteLine("busy="+F("inferenceBusy")+" detail="+F("inferenceDetail")+" error="+F("inferenceError"));
  Console.WriteLine("outputExists="+File.Exists(output)+(File.Exists(output)?" size="+new FileInfo(output).Length:""));
  Console.Out.Flush();
 }
}
