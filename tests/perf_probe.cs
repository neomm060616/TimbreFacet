using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
// In-process approximate performance probe shared by 0.1.3 and 0.1.4 builds.
// It loads "TimbreFacet.exe" from the current directory, points static `home`
// at TF_PERF_HOME (isolated), invokes the real Main entry, waits for the main
// window and measures: startup -> window visible, working set, first/warm page
// build times via go(), and (0.1.4 only) AnalysisEngine014.Analyze pure DSP cost.
class PerfProbe {
 static readonly BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
 static readonly ManualResetEventSlim doneEvent=new ManualResetEventSlim(false);
 static Stopwatch clock=new Stopwatch();
 static Type t;
 static object F(object o,string n){return o.GetType().GetField(n,flags).GetValue(o);}
 static void Pump(){var f=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>f.Continue=false));Dispatcher.PushFrame(f);}
 [STAThread] static int Main(string[] args){
  try{Console.OutputEncoding=new System.Text.UTF8Encoding(false);}catch{}
  clock.Start();
  t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");
  string home=Environment.GetEnvironmentVariable("TF_PERF_HOME");
  if(!string.IsNullOrEmpty(home))t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,home);
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};int ticks=0;
  timer.Tick+=delegate{
   if(doneEvent.IsSet)return;
   ticks++;if(ticks>600){Console.WriteLine("PERF_FAIL timeout");doneEvent.Set();Environment.Exit(1);return;}
   if(Application.Current==null)return;
   Window main=null;foreach(Window w in Application.Current.Windows){if(w.GetType()==t){main=w;break;}}
   if(main==null||!main.IsVisible)return;
   doneEvent.Set();timer.Stop();
   long startup=clock.ElapsedMilliseconds;long ws=Process.GetCurrentProcess().WorkingSet64;
   Console.WriteLine("startup_ms="+startup+" working_set="+ws);
   var go=t.GetMethod("go",flags);
   var first=new Dictionary<int,double>();var second=new Dictionary<int,double>();
   int[] pages={1,4,6,7,8,0};
   foreach(int p in pages){var sw=Stopwatch.StartNew();go.Invoke(main,new object[]{p});Pump();sw.Stop();first[p]=sw.Elapsed.TotalMilliseconds;if(p==0)GC.Collect();}
   foreach(int p in pages){var sw=Stopwatch.StartNew();go.Invoke(main,new object[]{p});Pump();sw.Stop();second[p]=sw.Elapsed.TotalMilliseconds;}
   foreach(int p in pages)Console.WriteLine("page="+p+" first_ms="+first[p].ToString("0.0")+" second_ms="+second[p].ToString("0.0"));
   Console.WriteLine("ws_after_pages="+Process.GetCurrentProcess().WorkingSet64);
   // 0.1.4 analysis DSP cost (pure compute on the engine's internal rings).
   var aet=Assembly.LoadFrom("TimbreFacet.exe").GetType("AnalysisEngine014");
   if(aet!=null){
    var conf=F(main,"conf");
    object eng=Activator.CreateInstance(aet,true);
    var analyze=aet.GetMethod("Analyze",flags);
    for(int i=0;i<3;i++)analyze.Invoke(eng,new object[]{conf});
    var samples=new List<double>();
    for(int i=0;i<20;i++){var sw=Stopwatch.StartNew();analyze.Invoke(eng,new object[]{conf});sw.Stop();samples.Add(sw.Elapsed.TotalMilliseconds);}
    Console.WriteLine("analysis_frames=20 analysis_ms_avg="+samples.Average().ToString("0.00")+" analysis_ms_max="+samples.Max().ToString("0.00")+" fft=2048");
   }
   main.Close();Pump();
  };
  timer.Start();
  t.GetMethod("Main",flags).Invoke(null,null);
  Console.WriteLine("PERF_END");
  return 0;
 }
}
