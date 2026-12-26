using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

partial class Installer {
 static string stateDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TimbreFacet","Installer");
 static string lastLog,cleanupWarning;
 static StreamWriter logWriter;
 static readonly UTF8Encoding utf8=new UTF8Encoding(false,true);
 static readonly StringComparer ci=StringComparer.OrdinalIgnoreCase;
 static readonly string[] regNames={"DisplayName","DisplayVersion","DisplayIcon","UninstallString","InstallLocation"};
 static readonly byte[] copyBuffer=new byte[256*1024];
 static void log(string message){
  if(logWriter!=null)try{logWriter.WriteLine(DateTime.UtcNow.ToString("o")+" "+message);}catch(IOException){}
 }
 static void warn(string message){
  cleanupWarning="安装已成功，部分旧文件保留。详见 "+lastLog;
  log("RETAIN "+message);
 }
 static void withLog(Action runOperation){
  using(var held=new LocalPaths014.Pins()){
   held.Hold(LocalPaths014.Full(stateDir),true);
   cleanupWarning=null;
   lastLog=Path.Combine(stateDir,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".log");
   using(var logFile=new StreamWriter(new FileStream(lastLog,FileMode.CreateNew,FileAccess.Write,FileShare.Read),utf8)){
    logWriter=logFile;
    try{runOperation();}catch(Exception e){log("ERROR "+e);throw;}finally{logWriter=null;}
   }
  }
 }
 sealed class Item {
  public string Path,Hash;
  public long Length;
  public Item(string path,string hash,long length){Path=LocalPaths014.Relative(path);Hash=hash;Length=length;}
 }
 static string digest(Stream file){
  using(var sha=new SHA256Cng())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
 }
 static string bytesHash(byte[] data){using(var s=new MemoryStream(data))return digest(s);}
 static bool matches(FileStream f,Item spec){return f.Length==spec.Length&&same(digest(f),spec.Hash);}
 static void verifyFile(string file,Item spec){
  using(var f=LocalPaths014.OpenRead(file,true))if(!matches(f,spec))throw new IOException("文件内容不匹配："+file);
 }
 sealed class Catalog {
  public readonly Dictionary<string,Item> Main=new Dictionary<string,Item>(ci),Packs=new Dictionary<string,Item>(ci);
  public readonly Dictionary<string,Dictionary<string,Item>> Releases=new Dictionary<string,Dictionary<string,Item>>(ci);
  public Catalog(){
   Releases.Add("main",Main);
   using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("deployment014.tsv"))
   using(var reader=new StreamReader(input,utf8)){
    string line;
    while((line=reader.ReadLine())!=null){
     string[] cells=line.Split('\t');
     if(cells.Length!=4||cells[1].Length!=64)throw new InvalidDataException("安装目录校验表损坏");
     var spec=new Item(cells[3],cells[1],long.Parse(cells[2]));
     if(cells[0]=="pack")Packs.Add(spec.Path,spec);
     else{
      if(!Releases.ContainsKey(cells[0]))Releases.Add(cells[0],new Dictionary<string,Item>(ci));
      Releases[cells[0]].Add(spec.Path,spec);
     }
    }
   }
   using(var source=File.OpenRead(self))Main.Add(setupName,new Item(setupName,digest(source),source.Length));
   if(!Main.ContainsKey(appName)||!Main.ContainsKey(releaseNotesName)||Packs.Count==0||Main.Keys.Any(Packs.ContainsKey))throw new InvalidDataException("部署资源不完整");
  }
  public byte[] Manifest(){
   return utf8.GetBytes(string.Join("\r\n",Packs.Keys.OrderBy(n=>n,ci))+"\r\n");
  }
 }
 sealed class OldInstall {
  public string Root,Release;
  public Dictionary<string,Item> Files;
  public Item List;
 }
 // Only expected names are loaded. Missing payload files are harmless; a truncated or
 // ambiguous manifest is not sufficient evidence of ownership.
 static Item loadDeployed(string p,Catalog cat){
  string path=Path.Combine(p,manifestName);
  using(var file=LocalPaths014.OpenRead(path,true)){
   if(file.Length>16*1024*1024)throw new InvalidDataException("部署清单过大："+path);
   var item=new Item(manifestName,digest(file),file.Length);file.Position=0;
   var seen=new HashSet<string>(ci);
   using(var lines=new StreamReader(file,utf8,false)){
    string line;
    while((line=lines.ReadLine())!=null){
     var rel=LocalPaths014.Relative(line);
     if(!cat.Packs.ContainsKey(rel)||!seen.Add(rel))throw new InvalidDataException("部署清单含未知或重复项："+line);
     LocalPaths014.Child(p,rel);
    }
   }
   if(seen.Count!=cat.Packs.Count)throw new InvalidDataException("部署清单不完整："+path);
   return item;
  }
 }
 static OldInstall inspect(string old,Catalog cat){
  if(old==null)return null;
  old=LocalPaths014.Full(old);
  if(old.Length<=3)throw new IOException("不能在磁盘根目录清理安装");
  using(var pins=new LocalPaths014.Pins()){
   pins.Hold(old,false);
   string a=Path.Combine(old,appName),b=Path.Combine(old,setupName);
   using(var appFile=LocalPaths014.OpenRead(a,true))
   using(var setupFile=LocalPaths014.OpenRead(b,true)){
    string mainHash=digest(appFile),setupHash=digest(setupFile);
    foreach(var v in cat.Releases){
     if(!same(mainHash,v.Value[appName].Hash)||!same(setupHash,v.Value[setupName].Hash))continue;
     var item=new OldInstall{Root=old,Release=v.Key,Files=v.Value};
     if(v.Key!="013")item.List=loadDeployed(old,cat);
     else if(LocalPaths014.Exists(Path.Combine(old,manifestName)))throw new InvalidDataException("0.1.3 安装目录中存在未知部署清单。");
     log("VERIFIED "+v.Key+" "+old);return item;
    }
   }
  }
  throw new IOException("旧安装的主程序或安装器无法核实，已保留原目录："+old);
 }
 static string validate(string text){
  string p=LocalPaths014.Full(Environment.ExpandEnvironmentVariables(text.Trim().Trim('"')));
  // Longest Python header currently has a 150-character relative path.
  if(p.Length<4||p.Length>100||File.Exists(p))throw new IOException("请选择有效的本地子文件夹，路径长度不超过 100 个字符。");
  if(LocalPaths014.Contains(Environment.GetFolderPath(Environment.SpecialFolder.Windows),p)
    ||LocalPaths014.Overlap(p,LocalPaths014.Full(stateDir))||LocalPaths014.Contains(p,self))
   throw new IOException("请为应用选择独立目录，且从下载目录运行安装程序。");
  string old=previous();
  if(old!=null&&!same(p,old)&&LocalPaths014.Overlap(old,p))throw new IOException("新旧安装目录不能互相包含。");
  string miss=missingPack();
  if(miss!=null)throw new IOException("缺少离线资源包："+miss+"。请将两个 ZIP 与安装程序放在一起或保留发布目录结构。");
  if(!same(p,old)){
   if(new[]{appName,setupName,manifestName}.Any(n=>LocalPaths014.Exists(Path.Combine(p,n))))throw new IOException("该目录已有其他安装文件。");
   long need=2*new FileInfo(self).Length+Packs014.Uncompressed.Sum()+64L*1024*1024;
   if(new DriveInfo(Path.GetPathRoot(p)).AvailableFreeSpace<need)throw new IOException("磁盘空间不足，需约 "+Math.Ceiling(need/1048576.0)+" MB。");
  }
  return p;
 }
 static void verifyPacks(Action<int,string> step){
  for(int i=0;i<Packs014.Names.Length;i++){
   string pack=packPath(Packs014.Names[i]);
   if(pack==null||new FileInfo(pack).Length!=Packs014.Lengths[i])throw new IOException("离线资源包大小不符："+Packs014.Names[i]);
   int previousPct=-1;
   string hash=sha256File(pack,pct=>{
    if(pct==previousPct)return;previousPct=pct;
    step(1+i*4+pct*4/100,"校验 "+Packs014.Names[i]+" "+pct+"%");
   });
   if(!same(hash,Packs014.Sha256[i]))throw new InvalidDataException("离线资源包 SHA256 不符："+pack);
   log("PACK "+hash+" "+pack);
  }
 }
 static void verifyStartup(string dir){
  var info=new ProcessStartInfo(Path.Combine(dir,appName),"--verify-install"){
   UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=dir,WindowStyle=ProcessWindowStyle.Hidden
  };
  using(var proc=Process.Start(info)){
   if(!proc.WaitForExit(60000)){
    try{proc.Kill();proc.WaitForExit(5000);}catch(InvalidOperationException){}
    throw new IOException("新版本启动检查超时。");
   }
   if(proc.ExitCode!=0)throw new IOException("新版本启动检查失败："+proc.ExitCode);
  }
  log("STARTUP OK "+dir);
 }
 static bool removeKnown(string root,Item spec,LocalPaths014.Pins pins,List<string> deleted){
  string path=LocalPaths014.Child(root,spec.Path);
  try{
   if(!LocalPaths014.Exists(path)){log("MISSING "+path);return true;}
   pins.Parent(path,false);
   using(var f=LocalPaths014.OpenRead(path,true,true)){
    if(!matches(f,spec)){warn("modified "+path);return false;}
    LocalPaths014.DeleteChecked(f,path);
   }
   deleted.Add(path);log("DELETE "+path);return true;
  }catch(Exception e){warn(path+" "+e.Message);return false;}
 }
 static bool removeDeployed(OldInstall old,Catalog cat,LocalPaths014.Pins pins,List<string> deleted){
  if(old.List==null)return true;
  verifyFile(Path.Combine(old.Root,manifestName),old.List);
  bool ok=true;
  foreach(var spec in cat.Packs.Values)ok&=removeKnown(old.Root,spec,pins,deleted);
  return ok;
 }
 static bool removeFiles(OldInstall old,LocalPaths014.Pins pins,List<string> deleted){
  bool ok=true;
  foreach(var spec in old.Files.Values)
   if(!same(spec.Path,appName)&&!same(spec.Path,setupName))ok&=removeKnown(old.Root,spec,pins,deleted);
  if(!ok)return false;
  if(old.List!=null&&!removeKnown(old.Root,old.List,pins,deleted))return false;
  return removeKnown(old.Root,old.Files[appName],pins,deleted)&&removeKnown(old.Root,old.Files[setupName],pins,deleted);
 }
 static bool cleanup(OldInstall old,Catalog cat){
  if(!LocalPaths014.Exists(old.Root))return true;
  var removed=new List<string>();
  try{
   using(var pins=new LocalPaths014.Pins()){
    pins.Hold(old.Root,false);
    if(!LocalPaths014.Exists(Path.Combine(old.Root,appName))&&!LocalPaths014.Exists(Path.Combine(old.Root,setupName))&&
       !LocalPaths014.Exists(Path.Combine(old.Root,manifestName))){log("ALREADY CLEAN "+old.Root);return true;}
    verifyFile(Path.Combine(old.Root,appName),old.Files[appName]);
    verifyFile(Path.Combine(old.Root,setupName),old.Files[setupName]);
    if(!removeDeployed(old,cat,pins,removed))return false;
    return removeFiles(old,pins,removed);
   }
  }finally{
   LocalPaths014.Prune(old.Root,removed,true,log);
   log("CLEANED "+removed.Count+" files from "+old.Root);
  }
 }
 static void removeOwnedLink(string path,string app){
  if(!LocalPaths014.Exists(path)||!owned(path,app))return;
  LocalPaths014.DeleteFile(path);log("SHORTCUT DELETE "+path);
 }
 static void retire(OldInstall old,Catalog cat,string destination){
  if(old==null)return;
  try{
   if(same(old.Root,destination)){
    // A same-directory upgrade only retires files no longer present in this build.
    var retired=new List<string>();
    using(var pins=new LocalPaths014.Pins()){
     pins.Hold(old.Root,false);
     foreach(var file in old.Files.Values){
      if(!cat.Main.ContainsKey(file.Path)&&!cat.Packs.ContainsKey(file.Path))removeKnown(old.Root,file,pins,retired);
     }
    }
    LocalPaths014.Prune(old.Root,retired,false,log);
   }else{
    if(LocalPaths014.Overlap(destination,old.Root))throw new IOException("安装目录重叠");
    if(!cleanup(old,cat))warn("旧安装部分保留："+old.Root);
   }
   if(old.Release=="013")foreach(var file in new[]{link,desk}){
    string prior=Path.Combine(Path.GetDirectoryName(file),Path.GetFileName(file).Replace(BuildInfo.Version,"0.1.3"));
    if(!same(file,prior))removeOwnedLink(prior,Path.Combine(old.Root,appName));
   }
   deleteRegistered(legacyKey,old.Root);
  }catch(Exception e){warn("旧目录未完全清理 "+old.Root+" "+e.Message);}
 }
 static void deleteRegistered(string path,string location){
  using(var reg=Registry.CurrentUser.OpenSubKey(path)){
   if(reg==null||!same(reg.GetValue("InstallLocation") as string,location))return;
  }
  Registry.CurrentUser.DeleteSubKey(path,false);log("REGISTRY DELETE "+path);
 }
 static void uninstall(string p){
  withLog(delegate{
   if(p==null||!same(p,previous()))throw new IOException("未找到对应的安装记录。");
   ensureStopped();
   var cat=new Catalog();var old=inspect(p,cat);
   if(!cleanup(old,cat))throw new IOException("部分受管文件被占用、修改或共享，已保留清单，请检查后重试。日志："+lastLog);
   foreach(string file in new[]{link,desk})removeOwnedLink(file,Path.Combine(p,appName));
   deleteRegistered(key,p);deleteRegistered(legacyKey,p);
   log("UNINSTALLED "+p);
  });
 }
 static void ensureStopped(){
  bool busy=false;
  foreach(var process in Process.GetProcessesByName("TimbreFacet"))using(process){if(!process.HasExited)busy=true;}
  if(busy)throw new IOException("请先关闭正在运行的 TimbreFacet。");
 }
 static void deleteSelfLater(){
  // This only runs from the checked, uniquely named /cleanup copy. No command
  // interpolation of TEMP or any path selected in the installer.
  string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
  string command=@"Wait-Process -Id $env:TF_REMOVE_PID -ErrorAction SilentlyContinue; Remove-Item -LiteralPath $env:TF_REMOVE_COPY -ErrorAction Stop";
  var info=new ProcessStartInfo(ps,"-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(command))){
   CreateNoWindow=true,UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden};
  info.EnvironmentVariables["TF_REMOVE_PID"]=Process.GetCurrentProcess().Id.ToString();
  info.EnvironmentVariables["TF_REMOVE_COPY"]=self;
  using(Process.Start(info)){}
 }
}
