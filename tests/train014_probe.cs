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
class TrainProbe014 {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Call(object w,string n,params object[] a){return w.GetType().GetMethod(n,flags).Invoke(w,a);}
 static object Get(object w,string n){return w.GetType().GetField(n,flags).GetValue(w);}
 static void Set(object w,string n,object v){w.GetType().GetField(n,flags).SetValue(w,v);}
 static void Pump(){var f=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>f.Continue=false));Dispatcher.PushFrame(f);}
 static void Check(bool c,string s){if(!c)throw new Exception(s);Console.WriteLine("PASS "+s);}
 static void Shot(Window w,string p){w.UpdateLayout();var r=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);r.Render(w);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var f=File.Create(p))e.Save(f);}
 [STAThread]static int Main(){string tmp=Path.Combine(Path.GetTempPath(),"tf_alpha5_"+Guid.NewGuid().ToString("N"));try{
  Directory.CreateDirectory(tmp);string wav=Path.Combine(tmp,"a.wav");using(var bw=new BinaryWriter(File.Create(wav))){int sr=48000,n=sr;bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));bw.Write(36+n*2);bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));bw.Write(16);bw.Write((short)1);bw.Write((short)1);bw.Write(sr);bw.Write(sr*2);bw.Write((short)2);bw.Write((short)16);bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));bw.Write(n*2);for(int i=0;i<n;i++)bw.Write((short)(Math.Sin(2*Math.PI*440*i/sr)*12000));}
  var app=new Application();System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
  var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");string dir=Environment.GetEnvironmentVariable("TF_EVIDENCE014")??Path.GetFullPath("../../build/alpha5-evidence");Directory.CreateDirectory(dir);
  t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(dir,"profile/0.1.4/Guest"));
  var w=(Window)Activator.CreateInstance(t,true);app.MainWindow=w;w.Width=1520;w.Height=1000;w.Show();Pump();
  var conf=Get(w,"conf");Set(conf,"animations014",false);Set(conf,"navigation014",0);Set(conf,"inspector014",false);Set(conf,"trainDataset",tmp);Set(conf,"trainExp","QA_ALPHA5");
  Call(w,"go",8);Pump();Check((int)Get(w,"page")==8,"training workbench opens");Shot(w,Path.Combine(dir,"train-workbench.png"));
  var sum=Call(w,"ScanDataset014",tmp,"single");Check((int)sum.GetType().GetField("files",flags).GetValue(sum)==1&&(int)sum.GetType().GetField("valid",flags).GetValue(sum)==1,"dataset scan finds valid wav");
  double dur=(double)sum.GetType().GetField("validDur",flags).GetValue(sum);Check(Math.Abs(dur-1.0)<0.05,"dataset duration ~1s: "+dur);
  Call(w,"SaveProject014","QA_ALPHA5");var projects=(IList)Get(conf,"trainProjects014");Check(projects.Count>0,"training project saved");
  w.Close();return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}finally{try{if(Directory.Exists(tmp))Directory.Delete(tmp,true);}catch{}}}
}
