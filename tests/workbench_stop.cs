using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
class StopTest {
 static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 [STAThread]static int Main(){
  var app=new Application();System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");
  t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.GetFullPath("qa-home"));
  var w=(Window)Activator.CreateInstance(t,true);w.ShowInTaskbar=false;w.WindowState=WindowState.Minimized;w.Show();
  foreach(string kind in new[]{"人声分离","TTS","模型处理"}){
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};int step=0;bool ok=false;
   timer.Tick+=delegate{
    var d=app.Windows.OfType<Window>().FirstOrDefault(x=>x.Title==kind);
    if(d==null)return;d.ShowInTaskbar=false;d.WindowState=WindowState.Minimized;
    var panel=(StackPanel)((ScrollViewer)d.Content).Content;
    var inputs=panel.Children.OfType<DockPanel>().SelectMany(y=>y.Children.OfType<TextBox>()).ToList();
    var buttons=panel.Children.OfType<StackPanel>().Single().Children.OfType<Button>().ToList();
    var log=panel.Children.OfType<TextBox>().Single();
    if(step==0){
     if(kind=="人声分离"){inputs[0].Text=Path.GetFullPath(@"..\..\build\speech.wav");inputs[2].Text=Path.GetFullPath("cancel-output");}
     if(kind=="TTS"){inputs[0].Text=new string('好',2500);inputs[4].Text=Path.GetFullPath("cancel-speech.wav");}
     if(kind=="模型处理")inputs[0].Text=Path.GetFullPath(@"..\..\merge\_tf_merge_test.pth");
     Click(buttons[0]);
    }else if(step==1 && buttons[1].IsEnabled){Click(buttons[1]);}
    else if(step>1 && (buttons[0].IsEnabled||step>50)){
     ok=log.Text.Contains("已取消");Console.WriteLine(kind+" "+log.Text.Substring(Math.Max(0,log.Text.Length-70)));
     timer.Stop();d.Close();
    }
    step++;
   };
   timer.Start();t.GetMethod("workbench",(BindingFlags)52).Invoke(w,new object[]{kind});if(!ok)return 1;
  }
  return 0;
 }
}
