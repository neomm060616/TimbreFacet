using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Threading;
class SpeakerProbe{
 static IEnumerable<ComboBox> Boxes(DependencyObject d){
  if(d is ComboBox){yield return (ComboBox)d;yield break;}
  foreach(object v in LogicalTreeHelper.GetChildren(d))if(v is DependencyObject)foreach(var c in Boxes((DependencyObject)v))yield return c;
 }
 static IEnumerable<Button> Buttons(DependencyObject d){
  if(d is Button){yield return (Button)d;yield break;}
  foreach(object v in LogicalTreeHelper.GetChildren(d))if(v is DependencyObject)foreach(var c in Buttons((DependencyObject)v))yield return c;
 }
 [STAThread]static int Main(){
  try{
   new Application();System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.GetFullPath("qa-home"));var w=(Window)Activator.CreateInstance(t,true);
   var flags=(BindingFlags)52;var config=t.GetField("conf",flags).GetValue(w);var ct=config.GetType();
   var m=ct.GetField("ai").GetValue(config);var mt=m.GetType();
   foreach(string name in new[]{"multi","百灵女声"}){
    string d=Path.GetFullPath(@"models\rvc\"+name);
    ct.GetField("modelDir").SetValue(config,d);mt.GetField("dir").SetValue(m,d);
    foreach(string page in new[]{"inferencePage","rvcPage"}){
     foreach(int id in new[]{0,1}){
      var root=(DependencyObject)t.GetMethod(page,flags).Invoke(w,null);
      if(name=="multi"){
       string alg=id==0?"Harvest":"CREPE";
       var button=Buttons(root).Single(x=>Convert.ToString(x.Content)==alg);
       button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       if(((float[])mt.GetField("k").GetValue(m))[21]!=id+4)throw new Exception(alg);
       Console.WriteLine(page+" "+alg+" selected");
      }
      var box=Boxes(root).Single(b=>b.Items.Count>0&&(b.Items[0].ToString()=="0 alice"||b.Items[0].ToString()=="0"));
      if(name!="multi"){if(box.IsEnabled)throw new Exception("single enabled");Console.WriteLine(page+" single disabled");break;}
      if(!box.IsEnabled)throw new Exception("multi disabled");
      box.SelectedIndex=id;
      bool offline=page=="inferencePage";
      int value=(int)(offline?ct.GetField("inferSpeakerId").GetValue(config):mt.GetField("speakerId").GetValue(m));
      string index=(string)mt.GetField("index").GetValue(m);
      Console.WriteLine(page+" "+value+" "+index);
      if(value!=id||!offline&&(((float[])mt.GetField("k").GetValue(m))[28]!=id+1||(id==1?index!="":!index.EndsWith("features_spkid0.f32"))))throw new Exception("binding");
     }
    }
   }
   return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
