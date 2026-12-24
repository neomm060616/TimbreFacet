using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
class StartupProbe014 {
 [STAThread]static int Main(){try{
 var clock=System.Diagnostics.Stopwatch.StartNew();
 var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");
 t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.GetFullPath("../../build/startup014/0.1.4/Guest"));
 var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};int count=0;bool opened=false,splash=false;
 timer.Tick+=delegate{if(++count>100){Console.WriteLine("FAIL startup timeout");Environment.Exit(1);}if(Application.Current==null)return;
 foreach(Window w in Application.Current.Windows){if(w.GetType().Name=="StartupBrand")splash=true;if(w.GetType()==t){opened=true;Console.WriteLine("PASS actual Main entry title="+w.Title+" splash="+splash+" elapsed_ms="+clock.ElapsedMilliseconds+" working_set="+System.Diagnostics.Process.GetCurrentProcess().WorkingSet64);timer.Stop();w.Close();break;}}
 };timer.Start();t.GetMethod("Main",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);return opened?0:1;
 }catch(Exception e){Console.WriteLine(e);return 1;}}
}
