using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
class IndexBindProbe {
 static BindingFlags flags=(BindingFlags)52;
 [STAThread] static void Main(string[] args){
  try{
   var app=new Application();
   SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var asm=Assembly.LoadFrom("TimbreFacet.exe");var t=asm.GetType("MainWindow");var w=(Window)Activator.CreateInstance(t,true);
   object mix=Activator.CreateInstance(asm.GetType("Mix"));
   string good=args[0],bad=args[1];
   t.GetMethod("tryBindModelIndex",flags).Invoke(w,new object[]{good,mix});
   string idx=(string)mix.GetType().GetField("index").GetValue(mix);
   Console.WriteLine("goodIndex="+idx);
   if(string.IsNullOrEmpty(idx)||!idx.EndsWith("features.f32")){Environment.ExitCode=1;return;}
   t.GetMethod("tryBindModelIndex",flags).Invoke(w,new object[]{bad,mix});
   idx=(string)mix.GetType().GetField("index").GetValue(mix);
   Console.WriteLine("badIndex="+idx);
   if(!string.IsNullOrEmpty(idx)){Environment.ExitCode=2;return;}
   Environment.ExitCode=0;
  }catch(Exception e){Console.WriteLine("FAIL "+e);Environment.ExitCode=3;}
 }
}
