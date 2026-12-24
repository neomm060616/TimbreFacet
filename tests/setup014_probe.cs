using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

class SetupTest {
 [STAThread] public static int Main(string[] a){
  try{Installer.exercise(a);return 0;}catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
 }
}
partial class Installer {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateHardLink(string linkName,string source,IntPtr unused);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateSymbolicLink(string linkName,string source,int flags);
 static void must(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static void rejected(Action f,string reason){
  try{f();}catch(Exception e){
   if(!e.Message.Contains(reason))throw;
   Console.WriteLine("  rejected "+e.Message);return;
  }
  throw new Exception("expected rejection "+reason);
 }
 static void noop(int value,string text){}
 static string child(string p,string f){return Path.Combine(p,f);}
 static void data(string file,string text){Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,text);}
 static void crash(string phase){
  using(var proc=Process.Start(new ProcessStartInfo(self,phase){UseShellExecute=false,CreateNoWindow=true})){
   must(proc.WaitForExit(30000)&&proc.ExitCode==82,"abrupt stop "+phase);
  }
 }
 public static void exercise(string[] cmdline){
  string dir=Path.GetDirectoryName(self);
  key=@"Software\TimbreFacetRc2Tests\"+Path.GetFileName(dir);
  legacyKey=key+@"\obsolete";desk=child(dir,"desktop.lnk");link=child(dir,"programs.lnk");stateDir=child(dir,"journal");
  string a=child(dir,"A"),b=child(dir,"B"),c=child(dir,"C"),d=child(dir,"D");
  string runtime=@"runtime\python\python.exe",weight=@"assets\pymss_weights\weight.ckpt";
  if(cmdline.Length>0){
   install(d,true,(n,s)=>{if(n==int.Parse(cmdline[0])&&(n!=98||s=="提交安装记录"))Environment.Exit(82);});throw new Exception("no stop");
  }
  try{
   install(a,true,noop);
   var cat=new Catalog();
   var old=inspect(a,cat);must(old.List!=null&&same(previous(),a),"fresh");
   string proof=child(a,runtime);
   File.Delete(proof);
   install(a,true,noop);must(File.Exists(proof)&&File.Exists(child(a,weight)),"repair missing");
   install(a,true,noop);must(same(previous(),a)&&owned(link,child(a,appName)),"in-place");
   data(child(a,"fail.start"),"in-place rollback");File.Delete(proof);
   rejected(()=>install(a,true,noop),"42");
   must(!File.Exists(proof)&&same(previous(),a)&&File.Exists(child(a,weight)),"in-place failure");
   File.Delete(child(a,"fail.start"));install(a,true,noop);
   Console.WriteLine("PASS A same-directory upgrade, rollback and repair");
   string[] keep={@"models\rvc\my voice\voice.onnx",@"training\wav\1.wav",@"recordings\source.wav","preferences.json",@"runtime\python\user.py",@"assets\pymss_weights\personal.ckpt"};
   foreach(var n in keep)data(child(a,n),"user data");
   string fail=child(c,"fail.start");data(fail,"intentional");
   rejected(()=>install(c,true,noop),"42");
   must(File.Exists(proof)&&same(previous(),a)&&owned(desk,child(a,appName))&&File.Exists(fail)&&!File.Exists(child(c,appName)),"startup rollback");
   Console.WriteLine("PASS C startup failed, old files, registration and links restored");
   rejected(()=>install(child(a,"nested"),true,noop),"互相包含");
   rejected(()=>install(dir,true,noop),"独立目录");
   Console.WriteLine("PASS G containment refused");
   var blocker=child(c,weight);data(blocker,"unowned payload");
   rejected(()=>install(c,true,noop),"拒绝覆盖");must(File.ReadAllText(blocker)=="unowned payload","user file clobbered");
   File.Delete(blocker);
   string manifest=child(a,manifestName),outside=child(dir,"unowned.dat");data(outside,"private");
   var list=File.ReadAllBytes(manifest);
   foreach(var fake in new[]{"..\\unowned.dat",outside,@"models\rvc\my voice\voice.onnx",runtime,runtime.ToUpperInvariant().Replace('\\','/'),@"runtime\python\a:bad",""}){
    File.AppendAllText(manifest,fake+"\r\n");
    bool denied=false;
    try{install(b,true,noop);}catch(InvalidDataException){denied=true;}
    must(denied&&File.Exists(proof)&&!Directory.Exists(b)&&File.ReadAllText(outside)=="private","bad list "+fake);
    File.WriteAllBytes(manifest,list);
   }
   var partial=File.ReadAllLines(manifest).Skip(1);File.WriteAllLines(manifest,partial.ToArray(),utf8);
   rejected(()=>install(b,true,noop),"不完整");
   File.Delete(manifest);rejected(()=>install(b,true,noop),manifestName);File.WriteAllBytes(manifest,list);
   Console.WriteLine("PASS E truncated/missing/absolute/traversal/duplicate/ADS/non-managed list");
   File.Delete(child(a,weight));install(b,true,noop);
   must(!File.Exists(proof)&&!File.Exists(manifest)&&!File.Exists(child(a,appName))&&same(previous(),b)&&File.Exists(child(b,weight)),"migration");
   foreach(var n in keep)must(File.ReadAllText(child(a,n))=="user data",n);
   Console.WriteLine("PASS B+D+F moved, missing old payload tolerated, user data preserved");
   string busy=child(b,weight);old=inspect(b,cat);
   using(var hold=new FileStream(busy,FileMode.Open,FileAccess.Read,FileShare.None)){
    File.Delete(fail);install(c,true,noop);
    must(same(previous(),c)&&File.Exists(busy)&&File.Exists(child(c,weight))&&cleanupWarning!=null&&File.ReadAllText(lastLog).Contains(busy),"locked");
   }
   Console.WriteLine("PASS H locked payload retained and logged, new install live");
   withLog(delegate{must(cleanup(old,cat),"retry lock");});
   withLog(delegate{must(cleanup(old,cat),"already cleaned");});
   withLog(delegate{using(var pins=new LocalPaths014.Pins()){
    var removed=new System.Collections.Generic.List<string>();
    foreach(var i in cat.Packs.Values)must(removeKnown(b,i,pins,removed),"idempotent");
    must(removed.Count==0,"nothing removed");
   }});
   Console.WriteLine("PASS I repeated removal and retry");
   crash("96");must(File.Exists(pending)&&File.Exists(child(d,appName)),"precommit journal");
   recoverPending();must(same(previous(),c)&&!File.Exists(child(d,appName))&&!File.Exists(pending),"crash rollback");
   crash("98");must(same(previous(),d)&&owned(link,child(d,appName)),"registered uncommitted");
   recoverPending();must(same(previous(),c)&&owned(link,child(c,appName))&&owned(desk,child(c,appName)),"registry / links restored");
   crash("99");must(File.Exists(committed)&&File.Exists(child(c,appName))&&same(previous(),d),"committed journal");
   recoverPending();must(!File.Exists(child(c,appName))&&same(previous(),d)&&!File.Exists(committed),"crash clean");
   Console.WriteLine("PASS process exit before and after commit with restart recovery");
   string h=child(d,weight),shared=child(dir,"shared.dat");
   must(CreateHardLink(shared,h,IntPtr.Zero),"NTFS hardlink");
   string sy=child(d,runtime);File.Delete(sy);
   must(CreateSymbolicLink(sy,outside,0),"NTFS symlink "+Marshal.GetLastWin32Error());
   string changed=child(d,@"runtime\python\Lib\keep.py");data(changed,"changed after install");
   install(b,true,noop);
   must(File.Exists(shared)&&File.Exists(h)&&File.ReadAllText(outside)=="private"&&File.Exists(sy)&&File.ReadAllText(changed)=="changed after install","ownership");
   must(File.ReadAllText(lastLog).Contains("RETAIN"),"retention log");
   Console.WriteLine("PASS hard link, symbolic link and modified file protected");
   File.Delete(sy);File.Delete(shared);
   var sentinel=child(b,@"models\rvc\owned\user.onnx");data(sentinel,"user");
   uninstall(b);must(previous()==null&&File.ReadAllText(sentinel)=="user"&&!File.Exists(link)&&!File.Exists(desk)&&!File.Exists(child(b,weight)),"uninstall");
   Console.WriteLine("PASS isolated HKCU, links, uninstall, payload and user data");
  }finally{Registry.CurrentUser.DeleteSubKeyTree(key,false);}
 }
}
