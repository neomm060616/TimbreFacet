using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
class ConfigProbe {
 static BindingFlags flags=(BindingFlags)52;
 [STAThread] static void Main(){
  try{
   var app=new Application();
   SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var asm=Assembly.LoadFrom("TimbreFacet.exe");var t=asm.GetType("MainWindow");
   string sandbox=Environment.GetEnvironmentVariable("TF_PROBE_HOME");
   if(!String.IsNullOrEmpty(sandbox))t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,sandbox);
   
   var w=(Window)Activator.CreateInstance(t,true);
   bool canSave=(bool)t.GetField("canSave",flags).GetValue(w);
   object conf=t.GetField("conf",flags).GetValue(w);
   object ai=conf.GetType().GetField("ai").GetValue(conf);
   float[] k=(float[])ai.GetType().GetField("k").GetValue(ai);
   object cur=conf.GetType().GetField("current").GetValue(conf);
   object mix=cur.GetType().GetField("mix").GetValue(cur);
   float[] ck=(float[])mix.GetType().GetField("k").GetValue(mix);
   Console.WriteLine("canSave="+canSave+" aiLen="+k.Length+" currentLen="+ck.Length+" k26="+k[26]+" k27="+k[27]+" k28="+k[28]);
   Environment.ExitCode=(canSave&&k.Length==29&&ck.Length==29)?0:1;
  }catch(Exception e){Console.WriteLine("FAIL "+e);Environment.ExitCode=2;}
 }
}
