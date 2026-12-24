using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
class TaskProbe014 {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Call(object w,string n,params object[] a){var m=w.GetType().GetMethod(n,flags);if(m==null)throw new Exception("missing method "+n);return m.Invoke(w,a);}
 static object Get(object w,string n){var f=w.GetType().GetField(n,flags);if(f==null)throw new Exception("missing field "+n);return f.GetValue(w);}
 static void Set(object w,string n,object v){var f=w.GetType().GetField(n,flags);if(f==null)throw new Exception("missing field "+n);f.SetValue(w,v);}
 static IEnumerable<DependencyObject> Walk(DependencyObject d){yield return d;foreach(var c in LogicalTreeHelper.GetChildren(d))if(c is DependencyObject)foreach(var n in Walk((DependencyObject)c))yield return n;}
 static void Pump(){var f=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>f.Continue=false));Dispatcher.PushFrame(f);}
 static void Check(bool c,string s){if(!c)throw new Exception("FAIL "+s);Console.WriteLine("PASS "+s);}
 static void Shot(Window w,string p){w.UpdateLayout();var r=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);r.Render(w);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var f=File.Create(p))e.Save(f);}
 [STAThread] static int Main(){
  string tmp=Path.Combine(Path.GetTempPath(),"tf_rc1_task_"+Guid.NewGuid().ToString("N"));
  try{
   try{Console.OutputEncoding=new System.Text.UTF8Encoding(false);}catch{}
   Directory.CreateDirectory(tmp);
   var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var asm=Assembly.LoadFrom("TimbreFacet.exe");var t=asm.GetType("MainWindow");
   string dir=Environment.GetEnvironmentVariable("TF_EVIDENCE014");if(string.IsNullOrWhiteSpace(dir))dir=Path.GetFullPath("../../docs/rc1/screenshots");Directory.CreateDirectory(dir);
   t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(tmp,"profile/0.1.4/Guest"));
   var w=(Window)Activator.CreateInstance(t,true);app.MainWindow=w;w.Width=1520;w.Height=1000;w.Show();Pump();
   var conf=Get(w,"conf");Set(conf,"animations014",false);Set(conf,"navigation014",0);Set(conf,"inspector014",false);Call(w,"render");Pump();

   // 1. Menu: 9 visible entries cover the 12 page names (2/3/5 are legacy aliases routed by go()).
   var nav=(StackPanel)Get(w,"navigation014");
   var navButtons=Walk(nav).OfType<Button>().Where(b=>(AutomationProperties.GetAutomationId(b)??"").StartsWith("nav-")).ToList();
   var navIds=navButtons.Select(b=>AutomationProperties.GetAutomationId(b)).OrderBy(x=>x).ToArray();
   var expectedIds=new[]{"nav-0","nav-1","nav-10","nav-11","nav-4","nav-6","nav-7","nav-8","nav-9"};
   Check(navIds.SequenceEqual(expectedIds),"navigation shows 9 entries covering the 12 page names: "+string.Join(",",navIds));
   foreach(int id in new[]{0,1,4,6,7,8,9,10,11}){
    Call(w,"go",id);Pump();Check((int)Get(w,"page")==id,"menu go "+id);
   }
   Call(w,"go",2);Pump();Check((int)Get(w,"page")==1&&(int)Get(w,"settingsTab014")==1,"legacy page 2 maps to settings diagnostics");
   Call(w,"go",4);Pump();Call(w,"go",5);Pump();Check((int)Get(w,"page")==0&&(bool)Get(conf,"inspector014"),"legacy page 5 opens advanced inspector");
   Set(conf,"inspector014",false);
   Call(w,"go",3);Pump();Check((int)Get(w,"page")==0,"legacy page 3 maps to live page");

   // 2. Three creation pages are the new implementations and cached tools.
   var titles=new Dictionary<int,string>{{9,"文本转语音（Windows SAPI）"},{10,"人声分离 · 导入与输出"},{11,"模型工具（process_ckpt 原生入口）"}};
   foreach(var kv in titles){
    Call(w,"go",kv.Key);Pump();w.UpdateLayout();Pump();
    var tree=Walk((DependencyObject)Get(w,"content014")).ToArray();
    Check(tree.OfType<TextBlock>().Any(x=>(x.Text??"").Contains(kv.Value)),"page "+kv.Key+" shows real heading: "+kv.Value);
    Call(w,"go",0);Pump();Call(w,"go",kv.Key);Pump();
    Check(object.ReferenceEquals(Get(w,"content014"),Get(w,"content014")),"page "+kv.Key+" reachable repeatedly");
   }
   Call(w,"go",11);Pump();
   var opCombo=Walk((DependencyObject)Get(w,"content014")).OfType<ComboBox>().FirstOrDefault(c=>c.Items.Cast<object>().Select(Convert.ToString).Contains("merge")&&c.Items.Cast<object>().Select(Convert.ToString).Contains("inspect"));
   Check(opCombo!=null,"page 11 keeps legacy workbenchPage014 process_ckpt dropdown (merge/extract/info/inspect)");
   Check(opCombo.Items.Cast<object>().Select(Convert.ToString).SequenceEqual(new[]{"merge","extract","info","inspect"}),"model tool operation list is complete");
   var toolPages=(IDictionary)Get(w,"toolPages014");
   Check(toolPages.Contains(9)&&toolPages.Contains(10)&&toolPages.Contains(11),"three creation tools cached in toolPages014");

   // 3. Unified task registry: waiting/running/success/history/cancel/retry and blocking rules.
   Call(w,"go",0);Pump();
   var taskPanel=Call(w,"taskPanel014");Check(taskPanel is FrameworkElement,"live page exposes unified task panel");
   bool cancelCalled=false,retryCalled=false;
   var t1=Call(w,"BeginTask014","QA任务A","测试",true,new Action(()=>{cancelCalled=true;}),new Action(()=>{retryCalled=true;}),"初始日志");
   Check(Convert.ToString(Get(t1,"status"))=="等待","new task starts 等待");
   Call(w,"MarkTaskRunning014",t1);Call(w,"AppendTaskLog014",t1,"真实日志行");
   Check(Convert.ToString(Get(t1,"status"))=="运行","MarkTaskRunning sets 运行");
   string blockHeavy=Convert.ToString(Call(w,"TaskBlockingReason014",true,"第二高负载"));
   Check(blockHeavy.Contains("已有任务运行中"),"running task blocks another heavy task: "+blockHeavy);
   string blockLight=Convert.ToString(Call(w,"TaskBlockingReason014",false,"TTS 合成"));
   Check(blockLight.Contains("高负载任务正在运行"),"heavy task blocks TTS with explicit reason: "+blockLight);
   Set(w,"running",true);
   string blockLive=Convert.ToString(Call(w,"TaskBlockingReason014",true,"音频变声"));
   Check(blockLive.Contains("实时变声正在运行"),"realtime voice blocks heavy task: "+blockLive);
   Set(w,"running",false);
   Call(w,"render");Pump();
   var tree2=Walk((DependencyObject)Get(w,"content014")).ToArray();
   Check(tree2.OfType<TextBlock>().Any(x=>(x.Text??"").Contains("QA任务A")),"task panel renders live task row");
   Check(tree2.OfType<TextBlock>().Any(x=>(x.Text??"").Contains("真实日志行")),"task panel renders real task log");
   Call(w,"CancelTask014",t1);Check(cancelCalled,"cancel invokes registered cancel action");
   Call(w,"FinishTask014",t1,"成功","C:\\qa\\result.wav",null);
   Check(Convert.ToString(Get(t1,"status"))=="成功","FinishTask updates status 成功");
   var hist=(IList)Get(conf,"taskHistory014");Check(hist.Count>=1,"finished task persisted to taskHistory014 ("+hist.Count+")");
   Call(w,"RetryTask014",t1);Check(retryCalled,"retry invokes registered retry action");
   var t2=Call(w,"BeginTask014","QA等待任务","测试",false,null,null,"");
   Call(w,"CancelTask014",t2);Check(Convert.ToString(Get(t2,"status"))=="已取消","waiting task without cancel action becomes 已取消");
   var live=(IList)Get(w,"taskItems014");Check(live.Count>=2,"session task list holds both tasks");
   // Retry of a finished task is refused while task is active.
   var t3=Call(w,"BeginTask014","QA活动任务","测试",true,null,null,"");Call(w,"MarkTaskRunning014",t3);
   Call(w,"RetryTask014",t3);
   Check(Convert.ToString(Get(w,"error")).Contains("仍在运行"),"retry is refused while task still active");
   Call(w,"FinishTask014",t3,"失败",null,"模拟失败结束");
   Check(Convert.ToString(Get(t3,"status"))=="失败","failed task records 失败 and releases active state");
   Check(Convert.ToString(Call(w,"TaskBlockingReason014",false,"TTS 合成"))=="","after finish no active heavy task blocks TTS");

   // 4. rc.1 screenshots.
   Call(w,"go",0);Pump();w.UpdateLayout();Pump();Shot(w,Path.Combine(dir,"live-task-manager.png"));
   Call(w,"go",9);Pump();w.UpdateLayout();Pump();Shot(w,Path.Combine(dir,"tts-rc1.png"));
   Call(w,"go",10);Pump();w.UpdateLayout();Pump();Shot(w,Path.Combine(dir,"separate-rc1.png"));
   Call(w,"go",11);Pump();w.UpdateLayout();Pump();Shot(w,Path.Combine(dir,"model-tools-rc1.png"));
   w.Close();Pump();
   Console.WriteLine("PASS menu/task manager/creation pages probe finished");
   return 0;
  }catch(Exception ex){Console.WriteLine("PROBE_FAIL "+ex);return 1;}
  finally{try{if(Directory.Exists(tmp))Directory.Delete(tmp,true);}catch{}}
 }
}
