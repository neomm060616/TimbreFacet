using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

class OfficialWebUiProbe {
 static BindingFlags flags=(BindingFlags)52; static Window w; static Type t;
 static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){var f=new DispatcherFrame();var tm=new DispatcherTimer(DispatcherPriority.Background,Dispatcher.CurrentDispatcher){Interval=TimeSpan.FromMilliseconds(30)};tm.Tick+=(s,e)=>{tm.Stop();f.Continue=false;};tm.Start();Dispatcher.PushFrame(f);tm.Stop();Thread.Sleep(5);}}
 [STAThread] static void Main(){
  var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var asm=Assembly.LoadFrom("TimbreFacet.exe");t=asm.GetType("MainWindow");w=(Window)Activator.CreateInstance(t,true);w.ShowInTaskbar=false;w.WindowState=WindowState.Minimized;w.Show();Pump(300);
  bool official=(bool)t.GetProperty("webUiOfficialAvailable",flags).GetValue(w,null);
  string src=(string)t.GetProperty("webUiSourceDir",flags).GetValue(w,null);
  Console.WriteLine("officialAvailable="+official+" source="+src);
  t.GetMethod("startWebUi",flags).Invoke(w,null);
  var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<200000){
   string url=(string)t.GetField("webUiUrl",flags).GetValue(w);bool busy=(bool)t.GetField("webUiBusy",flags).GetValue(w);
   if(!busy&&(!string.IsNullOrEmpty(url)||!string.IsNullOrEmpty((string)t.GetField("error",flags).GetValue(w))))break;Pump(200);
  }
  string mode=(string)t.GetField("webUiMode",flags).GetValue(w);
  Console.WriteLine("url="+t.GetField("webUiUrl",flags).GetValue(w)+" mode="+mode+" error="+t.GetField("error",flags).GetValue(w));
  Console.Out.Flush();
  // Give the browser page a moment, then stop and verify the port is released.
  Pump(3000);
  t.GetMethod("stopWebUi",flags).Invoke(w,new object[]{false});
  Pump(1500);
  string url2=(string)t.GetField("webUiUrl",flags).GetValue(w);
  Console.WriteLine("afterStop url='"+url2+"' mode="+(string)t.GetField("webUiMode",flags).GetValue(w));
  Console.Out.Flush();
 }
}
