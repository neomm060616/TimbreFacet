using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
// rc.1 isolated config compatibility probe. TF_PROBE_HOME selects the sandbox home;
// the probe prints key=value lines and PowerShell asserts them.
class Config014Probe {
 static BindingFlags flags=(BindingFlags)52;
 [STAThread] static int Main(){
  try{
   var app=new Application();
   SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var asm=Assembly.LoadFrom("TimbreFacet.exe");var t=asm.GetType("MainWindow");
   string sandbox=Environment.GetEnvironmentVariable("TF_PROBE_HOME");
   if(!String.IsNullOrEmpty(sandbox))t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,sandbox);
   var w=(Window)Activator.CreateInstance(t,true);
   bool canSave=(bool)t.GetField("canSave",flags).GetValue(w);
   object conf=t.GetField("conf",flags).GetValue(w);
   Func<string,object> F=n=>conf.GetType().GetField(n,flags).GetValue(conf);
   var ai=F("ai");var k=(float[])ai.GetType().GetField("k").GetValue(ai);
   Console.WriteLine("canSave="+canSave);
   Console.WriteLine("aiLen="+k.Length);
   Console.WriteLine("palette="+F("palette"));
   Console.WriteLine("dark="+F("dark"));
   Console.WriteLine("aiName="+F("aiName"));
   Console.WriteLine("inferShare="+F("inferShareParams014"));
   Console.WriteLine("inferMixNull="+((object)F("inferMix014")==null));
   Console.WriteLine("voiceKeys="+string.Join("|",((IDictionary)F("voices")).Keys.Cast<object>().Select(x=>Convert.ToString(x))));
   Console.WriteLine("presetKeys="+string.Join("|",((IDictionary)F("presets")).Keys.Cast<object>().Select(x=>Convert.ToString(x))));
   Console.WriteLine("importKeys="+string.Join("|",((IDictionary)F("imports")).Keys.Cast<object>().Select(x=>Convert.ToString(x))));
   Console.WriteLine("taskHist="+((IList)F("taskHistory014")).Count);
   Console.WriteLine("libRecent="+((IList)F("libraryRecent014")).Count);
   Console.WriteLine("logged="+t.GetField("logged",flags).GetValue(w));
   string home=Convert.ToString(t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null));
   Console.WriteLine("themeImages="+((!string.IsNullOrEmpty(home)&&Directory.Exists(Path.Combine(home,"ThemeImages")))?Directory.GetFiles(Path.Combine(home,"ThemeImages"),"*",SearchOption.AllDirectories).Length:0));
   Console.WriteLine("preferencesExists="+((!string.IsNullOrEmpty(home))&&File.Exists(Path.Combine(home,"preferences.json"))));
   Environment.ExitCode=0;
  }catch(Exception e){Console.WriteLine("FAIL "+e);Environment.ExitCode=2;}
  return Environment.ExitCode;
 }
}
