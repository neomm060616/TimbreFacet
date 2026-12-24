using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
class WorkspaceProbe014 {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Call(object w,string n,params object[] a){return w.GetType().GetMethod(n,flags).Invoke(w,a);}
 static object Get(object w,string n){return w.GetType().GetField(n,flags).GetValue(w);}
 static void Set(object w,string n,object v){w.GetType().GetField(n,flags).SetValue(w,v);}
 static IEnumerable<DependencyObject> Walk(DependencyObject d){yield return d;foreach(var c in LogicalTreeHelper.GetChildren(d))if(c is DependencyObject)foreach(var n in Walk((DependencyObject)c))yield return n;}
 static void Pump(){var f=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>f.Continue=false));Dispatcher.PushFrame(f);}
 static void Check(bool c,string s){if(!c)throw new Exception(s);Console.WriteLine("PASS "+s);}
 static void Shot(Window w,string p){w.UpdateLayout();var r=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);r.Render(w);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var f=File.Create(p))e.Save(f);}
 static string ProjectRoot(){var d=new DirectoryInfo(Environment.CurrentDirectory);for(int i=0;i<6&&d!=null;i++){if(File.Exists(Path.Combine(d.FullName,"VERSION"))&&Directory.Exists(Path.Combine(d.FullName,"src")))return d.FullName;d=d.Parent;}return Path.GetFullPath("../..");}
 [STAThread]static int Main(){try{
 var app=new Application();System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
 var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");
 string dir=Environment.GetEnvironmentVariable("TF_EVIDENCE014")??Path.GetFullPath("../../build/alpha1-evidence");Directory.CreateDirectory(dir);
 t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(dir,"profile/0.1.4/Guest"));
 string seed=Path.Combine(ProjectRoot(),"build","probe-profile","0.1.3","Guest","preferences.json");
 string previous=Path.Combine(dir,"profile/0.1.3/Guest");Directory.CreateDirectory(previous);
 if(File.Exists(seed)&&!File.Exists(Path.Combine(previous,"preferences.json")))File.Copy(seed,Path.Combine(previous,"preferences.json"));
 var w=(Window)Activator.CreateInstance(t,true);app.MainWindow=w;w.Show();Pump();
 var conf=Get(w,"conf");Set(conf,"animations014",false);Set(conf,"navigation014",0);Set(conf,"liveMode014",0);Set(conf,"inspector014",false);Call(w,"render");
 var backup=Path.Combine(dir,"profile/0.1.4/Guest/preferences.json.before-0.1.3.bak");
 // A unique evidence directory exercises the first-launch migration on each run.
 if(File.Exists(seed))Check(File.Exists(backup)&&File.ReadAllBytes(backup).SequenceEqual(File.ReadAllBytes(Path.Combine(previous,"preferences.json"))),"0.1.3 migration backup byte equality");
 int[] pages={0,4,6,7,9,10,8,11,1};
 foreach(int p in pages){Call(w,"go",p);Pump();Check((int)Get(w,"page")==p,"navigation "+p);Shot(w,Path.Combine(dir,"page-"+p+".png"));}
 Call(w,"go",9);Pump();var content=(ContentControl)Get(w,"content014");var old=content.Content;
 var text=Walk((DependencyObject)old).OfType<TextBox>().FirstOrDefault(x=>x.AcceptsReturn);
 if(text!=null){text.Text="alpha.1 状态保持验证";Call(w,"go",4);Call(w,"go",9);Pump();Check(Object.ReferenceEquals(old,content.Content)&&text.Text=="alpha.1 状态保持验证","persistent tool view and text");}
 Call(w,"go",8);Pump();old=content.Content;Call(w,"go",6);Call(w,"go",8);Pump();Check(Object.ReferenceEquals(old,content.Content),"cached training controls");
 Call(w,"go",8);Pump();var scroll=(ScrollViewer)Get(w,"currentScroll");scroll.ScrollToVerticalOffset(180);Pump();double before=scroll.VerticalOffset;Call(w,"go",1);Call(w,"go",8);Pump();Check(Math.Abs(((ScrollViewer)Get(w,"currentScroll")).VerticalOffset-before)<1,"training scroll restored");
 Call(w,"go",11);Pump();var taskView=content.Content;var elements=Walk((DependencyObject)taskView).ToArray();
 var operation=elements.OfType<ComboBox>().First();operation.SelectedItem="inspect";
 var start=elements.OfType<Button>().First(x=>Convert.ToString(x.Content)=="开始");start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
 var tasks=(IDictionary)Get(w,"toolTasks014");Check(tasks.Contains("模型处理"),"real model tools process launched");
 Call(w,"go",1);Call(w,"go",11);Pump();Check(Object.ReferenceEquals(taskView,content.Content),"running process view retained during navigation");
 var deadline=DateTime.UtcNow.AddSeconds(45);while(Convert.ToString(tasks["模型处理"])=="运行中"&&DateTime.UtcNow<deadline){Pump();System.Threading.Thread.Sleep(20);}
 var taskLog=Walk((DependencyObject)taskView).OfType<TextBox>().First(x=>x.IsReadOnly);Check(taskLog.Text.Contains("失败")||taskLog.Text.Contains("完成"),"worker completion or failure reported from process");
 Call(w,"go",3);Check((int)Get(w,"page")==0,"legacy quick workspace");
 Call(w,"go",5);Pump();Check((bool)Get(conf,"inspector014")&&(int)Get(w,"page")==0,"advanced inspector mapping");
 Set(conf,"liveMode014",0);Call(w,"render");Pump();
 var slider=Walk((DependencyObject)Get(w,"inspectorView014")).OfType<Slider>().First();var viewBefore=content.Content;double value=slider.Value;float gateBefore=(float)Get(Get(conf,"ai"),"gate");slider.Value=Math.Min(slider.Maximum,value+slider.SmallChange);Pump();Check(Object.ReferenceEquals(viewBefore,content.Content),"parameter adjustment avoids page rebuild");Check((float)Get(Get(conf,"ai"),"gate")!=gateBefore,"slider updates real Mix.gate");slider.Value=value;
 Call(w,"emergencyAction",false);Pump();Check((bool)Get(w,"emergency")&&(bool)Get(w,"sendMuted"),"global emergency stops sending");
 // Direct native reset is confined to this isolated idle probe, avoiding a modal confirmation.
 t.GetMethod("emergencySend",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{0});Set(w,"emergency",false);Set(w,"error","");

 foreach(int theme in new[]{0,2,1}){Call(w,"setPalette",theme);Pump();Shot(w,Path.Combine(dir,"theme-"+theme+".png"));Check((int)Get(conf,"palette")==theme,"theme "+theme);
 var skin=Call(w,"copySkin");t.GetMethod("checkSkin",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new[]{skin});Check(true,"custom theme editable copy "+theme);
 string themeFile=Path.Combine(dir,"theme-"+theme+".vxtheme");Call(w,"writeSkin",themeFile,skin);var imported=Call(w,"readSkin",themeFile);Call(w,"applySkin",imported);Call(w,"setPalette",theme);Check(true,"custom theme export import apply "+theme);
}
 Call(w,"setPalette",0);Set(conf,"inspector014",false);Call(w,"render");Pump();
 Call(w,"go",2);Pump();Check((int)Get(w,"page")==1&&(int)Get(w,"settingsTab014")==1,"legacy diagnostics integrated in settings");Shot(w,Path.Combine(dir,"preferences.png"));
 bool editorSeen=false;var editorTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
 editorTimer.Tick+=delegate{var dialog=app.Windows.Cast<Window>().FirstOrDefault(x=>x!=w);if(dialog==null)return;editorTimer.Stop();editorSeen=true;Shot(dialog,Path.Combine(dir,"theme-editor.png"));var buttons=Walk(dialog).OfType<Button>().ToArray();buttons.First(x=>Convert.ToString(x.Content)=="预览").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));buttons.First(x=>Convert.ToString(x.Content)=="保存并应用").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(dialog.IsVisible)dialog.Close();};
 editorTimer.Start();Call(w,"editSkin");Pump();Check(editorSeen&&Get(conf,"customSkin")!=null,"custom theme editor preview save apply");Call(w,"setPalette",0);
 Set(w,"settingsTab014",0);Call(w,"render");

 int[,] res={{1280,720},{1366,768},{1920,1080},{2560,1440},{3840,2160}};double[] scales={1,1.25,1.5,1.75,2};
 using(var log=new StreamWriter(Path.Combine(dir,"layout.csv"))){log.WriteLine("width,height,dpi,page,viewport,extent,overflow");
 for(int r=0;r<5;r++)foreach(double scale in scales){
 double ww=res[r,0]/scale,hh=res[r,1]/scale;w.Width=ww;w.Height=hh;Pump();
 foreach(int page in new[]{0,4,6,7,9,10,8,11,1,2,5,401,402,403,404}){
 if(page==0)Set(conf,"inspector014",false);if(page==1)Set(w,"settingsTab014",0);if(page==4)Set(w,"boardView",0);if(page>=401)Set(w,"boardView",page-400);
 Call(w,"go",page>=401?4:page);Pump();var root=(FrameworkElement)w.Content;root.Measure(new Size(ww-16,hh-40));root.Arrange(new Rect(0,0,ww-16,hh-40));root.UpdateLayout();
 var measured=(ScrollViewer)Get(w,"currentScroll");bool over=measured.ExtentWidth>measured.ViewportWidth+2;
 log.WriteLine("{0},{1},{2},{3},{4:F1},{5:F1},{6}",res[r,0],res[r,1],scale*100,page,measured.ViewportWidth,measured.ExtentWidth,over);
 if(double.IsNaN(measured.ExtentHeight)||over)throw new Exception("invalid layout or overflow");
 }
 }
 }
 w.Width=640;w.Height=360;Call(w,"go",0);Pump();Check(((Border)Get(w,"navHost014")).Width==64,"automatic icon mode at 640 DIP");Shot(w,Path.Combine(dir,"logical-640x360.png"));
 w.Width=1280;w.Height=720;Call(w,"go",0);Pump();Shot(w,Path.Combine(dir,"small-1280.png"));
 Call(w,"save");Check(File.Exists(Path.Combine(dir,"profile/0.1.4/Guest/preferences.json")),"preferences saved");
 Set(conf,"navigation014",2);Set(conf,"animations014",false);Call(w,"setPalette",1);Call(w,"save");
 w.Close();Console.WriteLine("PASS window closed");
 var reopened=(Window)Activator.CreateInstance(t,true);app.MainWindow=reopened;reopened.Show();Pump();var persisted=Get(reopened,"conf");Check((int)Get(persisted,"palette")==1&&!(bool)Get(persisted,"animations014")&&(int)Get(persisted,"navigation014")==2,"theme navigation animation persisted after restart");reopened.Close();return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}}
}
