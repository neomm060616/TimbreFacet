using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
class ModelFilterProbe {
 static BindingFlags flags=(BindingFlags)52;
 [STAThread] static void Main(){
  try{
   var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var asm=Assembly.LoadFrom("TimbreFacet.exe");var t=asm.GetType("MainWindow");
   string sandbox=Environment.GetEnvironmentVariable("TF_PROBE_HOME");
   if(!String.IsNullOrEmpty(sandbox))t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,sandbox);
   var w=(Window)Activator.CreateInstance(t,true);
   if(!String.IsNullOrEmpty(sandbox))t.GetMethod("save",flags).Invoke(w,null);
   string root=(string)t.GetProperty("modelsRoot",flags).GetValue(w);
   Directory.CreateDirectory(Path.Combine(root,"_base"));
   if(!File.Exists(Path.Combine(root,"_base","fcpe.onnx")))throw new Exception("Missing bundled F0");
   var names=(IEnumerable)t.GetMethod("sharedModelNames",flags).Invoke(w,null);
   bool found=false;foreach(var n in names)if((string)n=="_base")found=true;
   Console.WriteLine("modelsRoot="+root+" baseFiltered="+(!found));
   if(found){Environment.ExitCode=1;return;}
   Environment.ExitCode=0;
  }catch(Exception e){Console.WriteLine("FAIL "+e);Environment.ExitCode=2;}
 }
}

