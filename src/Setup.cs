using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Reflection;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
[assembly:AssemblyTitle("TimbreFacet 安装程序")]
[assembly:AssemblyProduct("TimbreFacet")]
[assembly:AssemblyVersion(BuildInfo.AssemblyVersion)]
[assembly:AssemblyFileVersion(BuildInfo.AssemblyVersion)]
partial class Installer {
 static string key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\TimbreFacetOffline";
 static string legacyKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\TimbreFacetOffline010";
 static string standard=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","TimbreFacet-"+BuildInfo.Version);
 static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"音棱 TimbreFacet "+BuildInfo.Version+".lnk");
 static string desk=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"音棱 TimbreFacet "+BuildInfo.Version+".lnk");
 static string self=Assembly.GetExecutingAssembly().Location;
 static string releaseNotesName{get{return "CHANGELOG-"+BuildInfo.Version+".md";}}
 const string manifestName=".timbrefacet-deployed.txt";
 const string appName="TimbreFacet.exe",setupName="Setup.exe";
 static ImageSource brandIcon(){
  try{
   using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("brandicon")){
    if(s==null)return null;
    var d=new IconBitmapDecoder(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
    BitmapFrame best=null;foreach(var f in d.Frames)if(best==null||f.PixelWidth>best.PixelWidth)best=f;
    return best;
   }
  }catch{return null;}
 }
 static Window win;
 static bool working,done;
 static string target;
 static T get<T>(string n){return (T)win.FindName(n);}
 static TextBlock label(string n){return get<TextBlock>(n);}
 static Button btn(string n){return get<Button>(n);}
 static TextBox path{get{return get<TextBox>("path");}}
 static bool same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 // Offline deployment: the single-file Setup embeds the app, WebUI and _base weights; the two
 // large archives ship next to it (same folder or the parent release folder)
 // and are verified + unpacked automatically. No manual copy / Python setup.
 static string packPath(string name){
  try{
   string here=Path.GetDirectoryName(self);
   foreach(string d in new[]{here,Path.GetDirectoryName(here.TrimEnd('\\'))}){
    if(string.IsNullOrEmpty(d))continue;
    string p=Path.Combine(d,name);if(File.Exists(p))return p;
   }
  }catch{}
  return null;
 }
 static string missingPack(){
  foreach(string n in Packs014.Names)if(packPath(n)==null)return n;
  return null;
 }
 static string sha256File(string path,Action<int> progress){
  using(var sha=new SHA256Cng())using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1<<20)){
   var buf=new byte[1<<20];long done=0,total=Math.Max(1,fs.Length);int n;
   while((n=fs.Read(buf,0,buf.Length))>0){sha.TransformBlock(buf,0,n,null,0);done+=n;if(progress!=null)progress((int)Math.Min(100,done*100/total));}
   sha.TransformFinalBlock(new byte[0],0,0);
   return string.Concat(Array.ConvertAll(sha.Hash,b=>b.ToString("x2")));
  }
 }
 static string previous(){
  foreach(string k in new[]{key,legacyKey}){
   using(var r=Registry.CurrentUser.OpenSubKey(k)){
    string p=r==null?null:r.GetValue("InstallLocation") as string;
    if(!string.IsNullOrEmpty(p)&&Directory.Exists(p)){
     p=LocalPaths014.Full(p);
     if(File.Exists(Path.Combine(p,appName))||File.Exists(Path.Combine(p,setupName))||File.Exists(Path.Combine(p,manifestName)))return p;
    }
   }
  }
  return null;
 }
 static bool owned(string file,string app){
  if(string.IsNullOrEmpty(app)||!File.Exists(file))return false;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  return same((string)shell.CreateShortcut(file).TargetPath,app);
 }
 static void shortcut(string file,string app,string old){
  if(File.Exists(file)&&!owned(file,app)&&!owned(file,old))throw new Exception("已有其他同名快捷方式，请先重命名。");
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic sc=shell.CreateShortcut(file);sc.TargetPath=app;sc.WorkingDirectory=Path.GetDirectoryName(app);sc.Save();
 }
 static void check(){
  path.ToolTip=path.Text;var hint=label("hint");
  try{
   string p=validate(path.Text),old=previous();
   hint.Text=old==null?"可直接输入路径，也可以浏览选择文件夹。":same(p,old)?"已识别现有版本，更新将保留配置和录音。":"将迁移安装并移除原目录的程序文件，保留配置和录音。";
   hint.Foreground=Brushes.SlateGray;btn("install").IsEnabled=true;
   btn("install").Content=old==null?"立即安装":same(p,old)?"更新安装":"迁移并安装";
  }catch(Exception ex){hint.Text=ex.Message;hint.Foreground=Brushes.Firebrick;btn("install").IsEnabled=false;}
 }
 static void launch(){
  if(done){win.Close();return;}
  try{
   target=validate(path.Text);working=true;btn("close").IsEnabled=btn("install").IsEnabled=false;
   Canvas waves=get<Canvas>("waves");
   if(SystemParameters.ClientAreaAnimation)
    waves.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(1,.55,TimeSpan.FromMilliseconds(650))
     {AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever});
   get<StackPanel>("options").Visibility=Visibility.Collapsed;get<StackPanel>("progressPanel").Visibility=Visibility.Visible;
   label("heading").Text="正在安装";label("detail").Text=target;btn("install").Content="安装中…";
   bool desktop=get<CheckBox>("desktop").IsChecked==true;
   install(target,desktop,(v,s)=>{get<ProgressBar>("bar").Value=v;label("status").Text=s;win.Dispatcher.Invoke(DispatcherPriority.Background,new Action(delegate{}));});
    done=true;label("heading").Text="安装完成";label("intro").Text="运行库、分离权重、完整 WebUI 上游源码与全部工具已离线自动部署到安装目录，可直接运行 TimbreFacet.exe。";label("status").Text=cleanupWarning??"已安装到以下位置";label("status").ToolTip=lastLog;btn("install").Content="完成";label("foot").Text="点击右上角关闭，可稍后启动。";
  }catch(Exception e){
   get<StackPanel>("options").Visibility=Visibility.Visible;get<StackPanel>("progressPanel").Visibility=Visibility.Collapsed;
   label("heading").Text="重新选择安装位置";check();MessageBox.Show(win,e.Message,"未能完成安装");
  }finally{
   var waves=get<Canvas>("waves");if(waves!=null){waves.BeginAnimation(UIElement.OpacityProperty,null);waves.Opacity=1;}
   working=false;btn("close").IsEnabled=btn("install").IsEnabled=true;
  }
 }
 static void ui(){
  win=(Window)XamlReader.Load(Assembly.GetExecutingAssembly().GetManifestResourceStream("wizard"));
  win.Icon=brandIcon();var intro=get<TextBlock>("intro");if(intro!=null)intro.Text="仅为当前 Windows 用户安装  ·  版本 "+BuildInfo.DisplayVersion;
  var waves=get<Canvas>("waves");
  for(int j=0;j<48;j++){
   var line=new System.Windows.Shapes.Polyline{Stroke=new SolidColorBrush(j<23?Color.FromRgb(107,238,255):Color.FromRgb(232,169,255)),StrokeThickness=1.15,Opacity=.36};
   for(int x=0;x<=308;x+=2){double t=x/308.0,u=j/47.0;
    double a=24+65*Math.Pow(Math.Sin(Math.PI*t),2);
    line.Points.Add(new Point(x,135+a*Math.Sin(8.8*t+2.8*u-1)*(1-.48*u)+36*(u-.5)*Math.Cos(t*11)));
   }waves.Children.Add(line);
  }
  win.MouseLeftButtonDown+=delegate{if(!working&&System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed)win.DragMove();};
  win.Closing+=(s,e)=>e.Cancel=working;
  btn("close").Click+=delegate{win.Close();};btn("reset").Click+=delegate{path.Text=standard;};
  btn("browse").Click+=delegate{
   using(var d=new Forms.FolderBrowserDialog{Description="选择安装文件夹（可新建）",SelectedPath=path.Text}){
    if(d.ShowDialog()==Forms.DialogResult.OK){
     var p=d.SelectedPath;path.Text=same(p,Path.GetPathRoot(p))?Path.Combine(p,"TimbreFacet"):p;
    }
   }
  };
  btn("install").Click+=delegate{launch();};path.TextChanged+=delegate{check();};
  var old=previous();get<CheckBox>("desktop").IsChecked=old!=null&&owned(desk,Path.Combine(old,appName));
  path.Text=old??standard;
 }
 [STAThread]static int Main(string[] args){
  try{
   using(var guard=new System.Threading.Mutex(false,@"Local\TimbreFacetSetup014")){
    try{if(!guard.WaitOne(10000))throw new IOException("安装程序正在运行。");}
    catch(System.Threading.AbandonedMutexException){}
    try{return run(args);}finally{guard.ReleaseMutex();}
   }
  }catch(Exception e){
   if(args.Length>0&&args[0]=="/currentUser"){Console.Error.WriteLine(e.Message);return 1;}
   MessageBox.Show(e.Message,"TimbreFacet");return 1;
  }
 }
 static int run(string[] args){
   recoverPending();
   if(args.Length==2&&args[0]=="/currentUser"){
    install(validate(args[1]),true,(v,s)=>{});return 0;
   }
   if(args.Length==1&&args[0]=="/remove"){
    if(!same(self,Path.Combine(previous()??"",setupName)))throw new Exception("请通过 Windows 已安装的应用卸载。");
    if(MessageBox.Show("卸载 TimbreFacet？预设和录音将保留。","卸载",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return 0;
    string temp=Path.Combine(Path.GetTempPath(),"TimbreFacet-Remove-"+Guid.NewGuid().ToString("N")+".exe");
    File.Copy(self,temp);Process.Start(temp,"/cleanup "+Process.GetCurrentProcess().Id);return 0;
   }
   if(args.Length==2&&args[0]=="/cleanup"&&Path.GetFileName(self).StartsWith("TimbreFacet-Remove-",StringComparison.Ordinal)&&same(Path.GetDirectoryName(self),Path.GetTempPath().TrimEnd('\\'))){
    try{Process.GetProcessById(int.Parse(args[1])).WaitForExit(5000);}catch(ArgumentException){}
    try{uninstall(previous());MessageBox.Show("已卸载。配置保留在 %LOCALAPPDATA%\\TimbreFacet\\"+BuildInfo.Version+"，录音仍在原目录。");return 0;}
    finally{deleteSelfLater();}
   }
   ui();win.ShowDialog();return 0;
 }
}
