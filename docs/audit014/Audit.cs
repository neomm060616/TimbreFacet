using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Reflection;
class Audit {
 [STAThread] static void Main(){
 var sw=Stopwatch.StartNew();
 var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");
 var folder=Path.GetFullPath("probe-profile/0.1.3/Guest");
 t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,folder);
 var timer=new DispatcherTimer(DispatcherPriority.ApplicationIdle);
 timer.Interval=TimeSpan.FromMilliseconds(650);
 int[] pages={0,7,6,8,4,1,2,5,3};int i=0;
 var proc=Process.GetCurrentProcess();
 timer.Tick+=delegate{
 timer.Stop();
 try{
 var w=Application.Current.MainWindow;
 var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 var page=(int)t.GetField("page",flags).GetValue(w);
 if(page!=(i==8?1:pages[i]))throw new Exception("page mismatch "+page);
 proc.Refresh();
 Console.WriteLine("page={0} elapsed_ms={1} cpu_ms={2} ws={3} size={4}x{5}",page,sw.ElapsedMilliseconds,proc.TotalProcessorTime.TotalMilliseconds,proc.WorkingSet64,w.ActualWidth,w.ActualHeight);
 if(i==8){w.Close();return;}
 var b=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
 b.Render(w);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));
 using(var f=File.Create("page-"+page+".png"))png.Save(f);
 t.GetMethod("go",flags).Invoke(w,new object[]{pages[++i]});
 timer.Start();
 }catch(Exception e){Console.WriteLine(e);Environment.Exit(1);}
 };
 timer.Start();
 t.GetMethod("Main",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
 Console.WriteLine("closed "+i);
 }
}
