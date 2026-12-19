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
   var asm=Assembly.LoadFrom("TimbreFacet.exe");var t=asm.GetType("MainWindow");var w=(Window)Activator.CreateInstance(t,true);
   string root=(string)t.GetProperty("modelsRoot",flags).GetValue(w);
   Directory.CreateDirectory(Path.Combine(root,"_base"));
   File.WriteAllBytes(Path.Combine(root,"_base","voice.onnx"),new byte[8]);
   File.WriteAllBytes(Path.Combine(root,"_base","content.onnx"),new byte[8]);
   var names=(IEnumerable)t.GetMethod("sharedModelNames",flags).Invoke(w,null);
   bool found=false;foreach(var n in names)if((string)n=="_base")found=true;
   Console.WriteLine("modelsRoot="+root+" baseFiltered="+(!found));
   if(found){Environment.ExitCode=1;return;}
   Environment.ExitCode=0;
  }catch(Exception e){Console.WriteLine("FAIL "+e);Environment.ExitCode=2;}
 }
}
