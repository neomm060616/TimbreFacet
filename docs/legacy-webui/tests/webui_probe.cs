using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
class WebUiProbe {
 static BindingFlags flags=(BindingFlags)52; static Window w; static Type t;
 static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){var f=new DispatcherFrame();var tm=new DispatcherTimer(DispatcherPriority.Background,Dispatcher.CurrentDispatcher){Interval=TimeSpan.FromMilliseconds(30)};tm.Tick+=(s,e)=>{tm.Stop();f.Continue=false;};tm.Start();Dispatcher.PushFrame(f);tm.Stop();Thread.Sleep(5);}}
 [STAThread] static void Main(){
  var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var asm=Assembly.LoadFrom("TimbreFacet.exe");t=asm.GetType("MainWindow");w=(Window)Activator.CreateInstance(t,true);w.ShowInTaskbar=false;w.WindowState=WindowState.Minimized;w.Show();Pump(300);
  t.GetMethod("startWebUi",flags).Invoke(w,null);
  var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<40000){
   string url=(string)t.GetField("webUiUrl",flags).GetValue(w);bool busy=(bool)t.GetField("webUiBusy",flags).GetValue(w);
   if(!busy&&(!string.IsNullOrEmpty(url)||!string.IsNullOrEmpty((string)t.GetField("error",flags).GetValue(w))))break;Pump(200);
  }
  Console.WriteLine("url="+t.GetField("webUiUrl",flags).GetValue(w)+" error="+t.GetField("error",flags).GetValue(w));
  Console.Out.Flush();Thread.Sleep(60000);
 }
}
