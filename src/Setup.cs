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
class Installer {
 static string key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\TimbreFacetOffline";
 static string legacyKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\TimbreFacetOffline010";
 static string standard=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","TimbreFacet-"+BuildInfo.Version);
 static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"音棱 TimbreFacet "+BuildInfo.Version+".lnk");
 static string desk=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"音棱 TimbreFacet "+BuildInfo.Version+".lnk");
 static string self=Assembly.GetExecutingAssembly().Location;
 const string manifestName=".timbrefacet-deployed.txt";
 static string[] baseNames={"TimbreFacet.exe","TimbreFacetCore.dll","LICENSE.txt","Setup.exe","onnxruntime.dll","DirectML.dll","README.md","CHANGELOG.md","CHANGELOG-"+BuildInfo.Version+".md","MODEL_GUIDE.md","README-FOR-GEMINI.md","tools\\import_voice.py","tools\\f0_worker.py","tools\\rvc_model_tools.py","tools\\speaker_index.py","tools\\separate.py","models\\rvc\\_base\\content.onnx","tools\\synth_modules.py","tools\\rvc_train_worker.py","tools\\ffmpeg\\ffmpeg.exe","models\\rvc\\_base\\rmvpe.onnx","models\\rvc\\_base\\fcpe.onnx"};
 static string[] names=baseNames.Concat(SourceManifest.Names).ToArray();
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
 // rc.1: the single-file Setup embeds the app, WebUI and _base weights; the two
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
  using(var sha=SHA256.Create())using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1<<20)){
   var buf=new byte[1<<20];long done=0,total=Math.Max(1,fs.Length);int n;
   while((n=fs.Read(buf,0,buf.Length))>0){sha.TransformBlock(buf,0,n,null,0);done+=n;if(progress!=null)progress((int)Math.Min(100,done*100/total));}
   sha.TransformFinalBlock(new byte[0],0,0);
   return string.Concat(Array.ConvertAll(sha.Hash,b=>b.ToString("x2")));
  }
 }
 static HashSet<string> loadDeployed(string p){
  var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  try{string f=Path.Combine(p,manifestName);if(File.Exists(f))foreach(string l in File.ReadAllLines(f))if(l.Trim().Length>0)set.Add(l.Trim());}catch{}
  return set;
 }
 static void saveDeployed(string p,HashSet<string> set){
  try{File.WriteAllLines(Path.Combine(p,manifestName),set.ToArray(),new UTF8Encoding(false));}catch{}
 }
 static void removeDeployed(string p){
  try{
   string f=Path.Combine(p,manifestName);if(!File.Exists(f))return;
   string root=Path.GetFullPath(p).TrimEnd('\\')+"\\";
   foreach(string rel in File.ReadAllLines(f)){
    if(string.IsNullOrWhiteSpace(rel))continue;
    string full=Path.GetFullPath(Path.Combine(p,rel));
    if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))continue;
    try{if(File.Exists(full))File.Delete(full);}catch{}
   }
   foreach(string d in Directory.EnumerateDirectories(p,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length)){
    try{if(!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);}catch{}
   }
   File.Delete(f);
  }catch{}
 }
 static void extractPack(string zipPath,string p,HashSet<string> deployed,Action<int,string> step,int from,int to,string label){
  long total=0;using(var probe=ZipFile.OpenRead(zipPath)){foreach(var e in probe.Entries)total+=Math.Max(1,e.Length);}
  string rootFull=Path.GetFullPath(p).TrimEnd('\\')+"\\";long done=0;int last=-1;
  using(var archive=ZipFile.OpenRead(zipPath)){
   foreach(var e in archive.Entries){
    if(string.IsNullOrEmpty(e.Name))continue;
    string rel=e.FullName.Replace('/','\\');
    string dest=Path.GetFullPath(Path.Combine(p,rel));
    if(!dest.StartsWith(rootFull,StringComparison.OrdinalIgnoreCase))throw new Exception("离线资源包包含非法路径："+e.FullName);
    Directory.CreateDirectory(Path.GetDirectoryName(dest));
    using(var src=e.Open())using(var dst=File.Create(dest))src.CopyTo(dst,1<<20);
    deployed.Add(rel);
    done+=Math.Max(1,e.Length);
    int pct=from+(int)Math.Min(to-from,Math.Floor((to-from)*(done>total?1.0:(double)done/total)));
    if(pct!=last){last=pct;step(pct,"正在部署 "+label+"："+e.FullName);}
   }
  }
 }
 static string previous(){
  foreach(string k in new[]{key,legacyKey}){
   using(var r=Registry.CurrentUser.OpenSubKey(k)){
    string p=r==null?null:r.GetValue("InstallLocation") as string;
    if(!string.IsNullOrEmpty(p)&&File.Exists(Path.Combine(p,names[0]))&&File.Exists(Path.Combine(p,names[3])))return p;
   }
  }
  return null;
 }
 static string validate(string text){
  string raw=Environment.ExpandEnvironmentVariables(text.Trim().Trim('"'));
  if(raw.Length<3||raw[1]!=':'||(raw[2]!='\\'&&raw[2]!='/'))throw new Exception("请输入完整的本地路径，例如 D:\\应用\\TimbreFacet");
  string p=Path.GetFullPath(raw).TrimEnd('\\');
  if(p.Length<4||p.Length>205||p.Substring(3).Split('\\').Any(x=>x.IndexOfAny(Path.GetInvalidFileNameChars())>=0||x.EndsWith(".")||x.EndsWith(" ")))throw new Exception("请选择有效的子文件夹，路径长度不超过 205 个字符。");
  var drive=new DriveInfo(p.Substring(0,3));
  if(same(p,Environment.GetFolderPath(Environment.SpecialFolder.Windows))||same(p,Environment.GetFolderPath(Environment.SpecialFolder.System)))throw new Exception("请选择应用程序目录。");
  if(!drive.IsReady||drive.DriveType==DriveType.Network)throw new Exception("请选择可用的本机磁盘。");
  string miss=missingPack();
  if(miss!=null)throw new Exception("缺少离线资源包："+miss+"。请将 PythonRuntime 与 SeparateWeights 两个 ZIP 与 Setup 放在同一文件夹，或保持发布目录结构（Setup 位于安装包的上级目录）后重试。");
  long needBytes=2L*new FileInfo(self).Length+150000000L;
  for(int i=0;i<Packs014.Uncompressed.Length;i++)needBytes+=Packs014.Uncompressed[i];
  if(drive.AvailableFreeSpace<needBytes)throw new Exception("磁盘剩余空间不足，请预留约 "+Math.Ceiling(needBytes/1048576.0)+" MB。");
  if(File.Exists(p))throw new Exception("该路径指向文件，请选择文件夹。");
  if(!same(previous(),p)&&names.Any(n=>File.Exists(Path.Combine(p,n))||Directory.Exists(Path.Combine(p,n))))throw new Exception("已有同名文件，请换一个文件夹以免覆盖。");
  if(same(self,Path.Combine(p,"Setup.exe")))throw new Exception("请从下载的安装包运行升级。");
  return p;
 }
 static bool owned(string file,string app){
  if(!File.Exists(file))return false;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  return same((string)shell.CreateShortcut(file).TargetPath,app);
 }
 static void shortcut(string file,string app,string old){
  if(File.Exists(file)&&!owned(file,app)&&!owned(file,old))throw new Exception("已有其他同名快捷方式，请先重命名。");
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic sc=shell.CreateShortcut(file);sc.TargetPath=app;sc.WorkingDirectory=Path.GetDirectoryName(app);sc.Save();
 }
 static void removeFiles(string p){
  foreach(var n in names){string f=Path.Combine(p,n);if(File.Exists(f))File.Delete(f);}
  if(Directory.Exists(p)){
   foreach(string d in Directory.EnumerateDirectories(p,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length)){
    if(!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);
   }
  }
  if(Directory.Exists(p)&&!Directory.EnumerateFileSystemEntries(p).Any())Directory.Delete(p);
 }
 static void uninstall(string p){
  if(p==null||!same(p,previous()))throw new Exception("未找到对应的安装记录。");
  string app=Path.Combine(p,names[0]);
  foreach(var f in new[]{link,desk})if(owned(f,app))File.Delete(f);
  removeDeployed(p);
  removeFiles(p);Registry.CurrentUser.DeleteSubKeyTree(key,false);
 }
 static void deleteSelfLater(){
  try{
   string cmd="/c ping 127.0.0.1 -n 2 >nul & del /f /q \""+self+"\"";
   Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec")??"cmd.exe",cmd){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
  }catch{}
 }
 static void extract(string p,Action<int,string> step){
  Directory.CreateDirectory(p);
  string stage=Path.Combine(p,".vc-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);
  int moved=0;
  try{
   for(int i=0;i<names.Length;i++){
    var n=names[i];string tmp=Path.Combine(stage,n);
    Directory.CreateDirectory(Path.GetDirectoryName(tmp));
    if(i==3)File.Copy(self,tmp);
    else using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream(n))
     using(var dest=File.Create(tmp))source.CopyTo(dest);
    step(8+i*48/names.Length,"正在解压 "+n);
   }
   try{
    foreach(string n in names){
     string dst=Path.Combine(p,n),src=Path.Combine(stage,n);
     Directory.CreateDirectory(Path.GetDirectoryName(dst));
     if(File.Exists(dst))File.Replace(src,dst,src+".bak");else File.Move(src,dst);
     moved++;
    }
   }catch{
    foreach(var n in names.Take(moved)){
     string dst=Path.Combine(p,n),bak=Path.Combine(stage,n+".bak");
     if(File.Exists(bak))File.Replace(bak,dst,null);else File.Delete(dst);
    }throw;
   }
  }finally{
   if(Directory.Exists(stage))Directory.Delete(stage,true);
  }
 }
 static void install(string p,bool desktop,Action<int,string> step){
  string old=previous(),app=Path.Combine(p,names[0]),oldApp=old==null?"":Path.Combine(old,names[0]);
  if(old!=null&&Process.GetProcessesByName("TimbreFacet").Length>0)throw new Exception("请先关闭正在运行的 TimbreFacet。");
  foreach(var f in desktop?new[]{link,desk}:new[]{link})if(File.Exists(f)&&!owned(f,app)&&!owned(f,oldApp))throw new Exception("已有其他同名快捷方式，请先重命名。");
  for(int i=0;i<Packs014.Names.Length;i++){
   string pack=packPath(Packs014.Names[i]);if(pack==null)throw new Exception("缺少离线资源包："+Packs014.Names[i]);
   if(new FileInfo(pack).Length!=Packs014.Lengths[i])throw new Exception("离线资源包大小不匹配（下载不完整？）："+Packs014.Names[i]);
   string hash=sha256File(pack,pct=>step(1+i*3+pct*3/100,"正在校验 "+Packs014.Names[i]+"  "+pct+"%"));
   if(!same(hash,Packs014.Sha256[i]))throw new Exception("离线资源包校验失败（SHA256 不匹配）："+Packs014.Names[i]);
  }
  step(8,"正在解压主程序与 WebUI 上游源码");
  extract(p,step);
  var deployed=loadDeployed(p);
  extractPack(packPath(Packs014.Names[0]),p,deployed,step,56,82,"Python 运行时");
  extractPack(packPath(Packs014.Names[1]),p,deployed,step,82,97,"人声分离权重");
  saveDeployed(p,deployed);
  step(98,"正在创建快捷方式");
  shortcut(link,app,oldApp);
  if(desktop)shortcut(desk,app,oldApp);else if(old!=null&&owned(desk,oldApp))File.Delete(desk);
  using(var r=Registry.CurrentUser.CreateSubKey(key)){
   r.SetValue("DisplayName","音棱 TimbreFacet "+BuildInfo.Version);r.SetValue("DisplayVersion",BuildInfo.Version);r.SetValue("DisplayIcon",app);
   r.SetValue("UninstallString","\""+Path.Combine(p,"Setup.exe")+"\" /remove");r.SetValue("InstallLocation",p);
  }
  if(old!=null&&!same(p,old))removeFiles(old);
  try{Registry.CurrentUser.DeleteSubKeyTree(legacyKey,false);}catch{}
  step(100,"安装完成");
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
    done=true;label("heading").Text="安装完成";label("intro").Text="运行库、分离权重、完整 WebUI 上游源码与全部工具已离线自动部署到安装目录，可直接运行 TimbreFacet.exe。";label("status").Text="已安装到以下位置";btn("install").Content="完成";label("foot").Text="点击右上角关闭，可稍后启动。";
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
  win.Icon=brandIcon();var intro=get<TextBlock>("intro");if(intro!=null)intro.Text="仅为当前 Windows 用户安装  ·  版本 "+BuildInfo.Version;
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
  var old=previous();get<CheckBox>("desktop").IsChecked=old!=null&&owned(desk,Path.Combine(old,names[0]));
  path.Text=old??standard;
 }
 [STAThread]static int Main(string[] args){
  try{
   if(args.Length==2&&args[0]=="/currentUser"){
    install(validate(args[1]),true,(v,s)=>{});return 0;
   }
   if(args.Length==1&&args[0]=="/remove"){
    if(!same(self,Path.Combine(previous()??"",names[3])))throw new Exception("请通过 Windows 已安装的应用卸载。");
    if(MessageBox.Show("卸载 TimbreFacet？预设和录音将保留。","卸载",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return 0;
    string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()+".exe");
    File.Copy(self,temp);Process.Start(temp,"/cleanup "+Process.GetCurrentProcess().Id);return 0;
   }
   if(args.Length==2&&args[0]=="/cleanup"&&same(Path.GetDirectoryName(self),Path.GetTempPath().TrimEnd('\\'))){
    try{Process.GetProcessById(int.Parse(args[1])).WaitForExit(5000);}catch(ArgumentException){}
    uninstall(previous());MessageBox.Show("已卸载。配置保留在 %LOCALAPPDATA%\\TimbreFacet\\"+BuildInfo.Version+"，录音仍在原目录。");deleteSelfLater();return 0;
   }
   ui();win.ShowDialog();return 0;
  }catch(Exception e){
   MessageBox.Show(e.Message,"TimbreFacet");
   return 1;
  }
 }
}
