using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

class ManifestProbe {
 static BindingFlags flags=(BindingFlags)52; static Window w; static Type t;
 static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){var f=new DispatcherFrame();var tm=new DispatcherTimer(DispatcherPriority.Background,Dispatcher.CurrentDispatcher){Interval=TimeSpan.FromMilliseconds(30)};tm.Tick+=(s,e)=>{tm.Stop();f.Continue=false;};tm.Start();Dispatcher.PushFrame(f);tm.Stop();Thread.Sleep(5);}}
 static object F(string name){return t.GetField(name,flags).GetValue(w);}
 [STAThread] static void Main(string[] args){
  var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var asm=Assembly.LoadFrom("TimbreFacet.exe");t=asm.GetType("MainWindow");w=(Window)Activator.CreateInstance(t,true);w.ShowInTaskbar=false;w.WindowState=WindowState.Minimized;w.Show();Pump(300);
  var conf=F("conf");var ct=conf.GetType();
  string root=args.Length>0?args[0]:@"E:\实时变声器\软件\TimbreFacet-0.1.3-dev\qa_multi";
  ct.GetField("trainMode").SetValue(conf,"multi");
  ct.GetField("trainDataset").SetValue(conf,root);
  ct.GetField("trainExp").SetValue(conf,"qa_ui_manifest");
  ct.GetField("trainMultiRows").SetValue(conf,root+"\\alice_0_1|alice|0|1\r\n"+root+"\\bob_1_1|bob|1|1");
  ct.GetField("trainMultiUseManifest").SetValue(conf,false);
  t.GetField("page",flags).SetValue(w,8);t.GetMethod("render",flags).Invoke(w,null);Pump(200);
  t.GetMethod("buildMultispeakerManifest084",flags).Invoke(w,null);Pump(300);
  var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<60000&&(bool)F("trainBusy"))Pump(150);
  Console.WriteLine("dirBuild stage="+F("trainStage")+" error="+F("trainError"));
  ct.GetField("trainExp").SetValue(conf,"qa_ui_manifest_rows");
  t.GetMethod("buildMultispeakerManifestFromRows084",flags).Invoke(w,null);Pump(300);
  sw.Restart();while(sw.ElapsedMilliseconds<60000&&(bool)F("trainBusy"))Pump(150);
  Console.WriteLine("rowsBuild stage="+F("trainStage")+" error="+F("trainError")+" useManifest="+F("conf").GetType().GetField("trainMultiUseManifest").GetValue(conf));
  Console.Out.Flush();
 }
}
