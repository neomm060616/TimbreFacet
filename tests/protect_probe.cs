using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
class ProtectProbe {
 static BindingFlags flags=(BindingFlags)52;
 [STAThread] static void Main(){
  try{
   var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var asm=Assembly.LoadFrom("TimbreFacet.exe");var t=asm.GetType("MainWindow");
   string sandbox=Environment.GetEnvironmentVariable("TF_PROBE_HOME");
   if(!String.IsNullOrEmpty(sandbox))t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,sandbox);
   var w=(Window)Activator.CreateInstance(t,true);
   object conf=t.GetField("conf",flags).GetValue(w);
   object ai=conf.GetType().GetField("ai").GetValue(conf);
   float[] k=(float[])ai.GetType().GetField("k").GetValue(ai);
   var validate=t.GetMethod("validateMix",flags);
   for(int i=0;i<=50;i++){
    k[26]=(float)i;
    validate.Invoke(w,new object[]{ai});
   }
   k[26]=28.999998f;
   validate.Invoke(w,new object[]{ai});
   Console.WriteLine("steps=51 rounded="+k[26]);
   if(Math.Abs(k[26]-29f)>0.00001f){Environment.ExitCode=1;return;}
   Environment.ExitCode=0;
  }catch(Exception e){Console.WriteLine("FAIL "+e);Environment.ExitCode=2;}
 }
}
