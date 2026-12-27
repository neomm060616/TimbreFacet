using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

// Shared by Setup and local copy operations. Work only with canonical drive paths.
// The pin set keeps traversed directories open without FILE_SHARE_DELETE.
internal static class LocalPaths014 {
 internal static readonly StringComparer Compare = StringComparer.OrdinalIgnoreCase;
 const uint ReadAttributes=0x80, OpenExisting=3, OpenReparse=0x200000, BackupSemantics=0x2000000;
 [StructLayout(LayoutKind.Sequential)]
 struct Info {
  public FileAttributes Attributes;
  public System.Runtime.InteropServices.ComTypes.FILETIME Creation,Access,Write;
  public uint Volume,High,Low,Links,IndexHigh,IndexLow;
 }
 [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
 static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
 [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
 static extern uint GetLongPathName(string source,StringBuilder result,uint length);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern uint GetFinalPathNameByHandle(SafeFileHandle file,StringBuilder result,uint length,uint flags);
 [DllImport("kernel32.dll", SetLastError=true)]
 static extern bool GetFileInformationByHandle(SafeFileHandle h,out Info result);
 [DllImport("kernel32.dll", SetLastError=true)]
 static extern bool SetFileInformationByHandle(SafeFileHandle h,int kind,ref int flag,int size);
 [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
 static extern bool CreateDirectory(string path,IntPtr attributes);
 static IOException Failure(string path){
  var e=new Win32Exception(Marshal.GetLastWin32Error());
  return new IOException(path+" · "+e.Message,e);
 }
 static Info Check(SafeFileHandle h,string path,bool directory,bool single){
  Info info;
  if(h.IsInvalid||!GetFileInformationByHandle(h,out info))throw Failure(path);
  if((info.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("不允许链接或重解析点："+path);
  if(((info.Attributes&FileAttributes.Directory)!=0)!=directory)throw new IOException("文件类型不符："+path);
  if(single&&info.Links!=1)throw new IOException("拒绝修改硬链接或共享文件："+path);
  return info;
 }
 internal static bool Exists(string path){
  try{
   var attr=File.GetAttributes(path);
   if((attr&FileAttributes.ReparsePoint)!=0)throw new IOException("不允许链接或重解析点："+path);
   return true;
  }catch(FileNotFoundException){return false;}catch(DirectoryNotFoundException){return false;}
 }
 internal static void Component(string part){
  if(string.IsNullOrEmpty(part)||part=="."||part==".."||part.EndsWith(" ",StringComparison.Ordinal)||
     part.EndsWith(".",StringComparison.Ordinal)||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
   throw new InvalidDataException("路径含无效文件名："+part);
  string stem=part.Split('.')[0].TrimEnd().ToUpperInvariant();
  if(stem=="CON"||stem=="AUX"||stem=="NUL"||stem=="PRN"||stem=="CONIN$"||stem=="CONOUT$"||
     (stem.Length==4&&(stem.StartsWith("COM",StringComparison.Ordinal)||stem.StartsWith("LPT",StringComparison.Ordinal))&&"0123456789¹²³".IndexOf(stem[3])>=0))
   throw new InvalidDataException("路径含设备名："+part);
 }
 internal static string Relative(string value){
  if(string.IsNullOrWhiteSpace(value)||Path.IsPathRooted(value)||value.IndexOf(':')>=0)
   throw new InvalidDataException("需要有效的相对路径："+value);
  var rel=value.Replace('/','\\');
  foreach(var part in rel.Split('\\'))Component(part);
  return rel;
 }
 internal static string Full(string raw){
  string s=(raw??"").Replace('/','\\');
  if(s.Length<3||!char.IsLetter(s[0])||s[1]!=':'||s[2]!='\\'||s.IndexOf(':',2)>=0)
   throw new InvalidDataException("请选择本地磁盘上的绝对路径："+raw);
  foreach(string part in s.Substring(3).Split('\\'))
   if(part!=""&&part!="."&&part!="..")Component(part);
  var path=Path.GetFullPath(s);
  var drive=new DriveInfo(Path.GetPathRoot(path));
  if(!drive.IsReady||drive.DriveType==DriveType.Network)throw new IOException("需要可用的本地磁盘："+path);
  if(path.Length>3)path=path.TrimEnd('\\');
  string existing=path;
  while(!Exists(existing)){
   existing=Path.GetDirectoryName(existing);
   if(string.IsNullOrEmpty(existing))throw new DirectoryNotFoundException(path);
  }
  // Resolve DOS short-name aliases on the existing prefix. Refuse directory redirection.
  using(var pins=new Pins()){
   string dir=Directory.Exists(existing)?existing:Path.GetDirectoryName(existing);
   pins.Hold(dir,false);
   string absolute=pins.Canonical(dir);
   string suffix=path.Substring(dir.Length).TrimStart('\\');
   if(Directory.Exists(existing))return suffix.Length==0?absolute:Path.Combine(absolute,suffix);
   var buf=new StringBuilder(32768);
   uint n=GetLongPathName(existing,buf,(uint)buf.Capacity);
   if(n==0||n>=buf.Capacity)throw Failure(existing);
   return Path.Combine(absolute,Path.GetFileName(buf.ToString()))+path.Substring(existing.Length);
  }
 }
 internal static bool Contains(string parent,string path){
  string boundary=parent.TrimEnd('\\')+"\\";
  return Compare.Equals(parent,path)||path.StartsWith(boundary,StringComparison.OrdinalIgnoreCase);
 }
 internal static bool Overlap(string a,string b){return Contains(a,b)||Contains(b,a);}
 internal static string Child(string root,string relative){
  string item=Path.GetFullPath(Path.Combine(root,Relative(relative)));
  if(Compare.Equals(item,root)||!Contains(root,item))throw new IOException("路径超出目标目录："+relative);
  return item;
 }
 internal static void NewDirectory(string dir){
  if(!CreateDirectory(dir,IntPtr.Zero))throw Failure(dir);
 }
 internal sealed class Pins:IDisposable {
  readonly Dictionary<string,SafeFileHandle> held=new Dictionary<string,SafeFileHandle>(Compare);
  internal void Hold(string dir,bool create){
   if(held.ContainsKey(dir))return;
   var parent=Path.GetDirectoryName(dir);
   if(!string.IsNullOrEmpty(parent))Hold(parent,create);
   if(create&&!Exists(dir))NewDirectory(dir);
   var h=CreateFile(dir,ReadAttributes,3,IntPtr.Zero,OpenExisting,OpenReparse|BackupSemantics,IntPtr.Zero);
   try{Check(h,dir,true,false);held.Add(dir,h);}catch{h.Dispose();throw;}
  }
  internal string Canonical(string dir){
   // A SUBST drive can be an alias for a descendant of the source.
   var buf=new StringBuilder(32768);
   uint n=GetFinalPathNameByHandle(held[dir],buf,(uint)buf.Capacity,0);
   if(n==0||n>=buf.Capacity)throw Failure(dir);
   string result=buf.ToString();
   if(!result.StartsWith(@"\\?\",StringComparison.Ordinal)||result.Length<7||result[5]!=':')
    throw new IOException("需要本地磁盘路径："+dir);
   result=result.Substring(4);
   return result.Length>3?result.TrimEnd('\\'):result;
  }
  internal void Parent(string file,bool create){Hold(Path.GetDirectoryName(file),create);}
  public void Dispose(){foreach(var h in held.Values)h.Dispose();held.Clear();}
 }
 internal static FileStream OpenRead(string path,bool unique,bool delete=false){
  var h=CreateFile(path,0x80000000u|(delete?0x10000u:0),1,IntPtr.Zero,OpenExisting,OpenReparse,IntPtr.Zero);
  try{Check(h,path,false,unique);return new FileStream(h,FileAccess.Read,65536,false);}
  catch{h.Dispose();throw;}
 }
 internal static bool SameFile(string a,string b){
  using(var pins=new Pins()){
   pins.Parent(a,false);pins.Parent(b,false);
   using(var x=OpenRead(a,false))using(var y=OpenRead(b,false)){
    var left=Check(x.SafeFileHandle,a,false,false);var right=Check(y.SafeFileHandle,b,false,false);
    return left.Volume==right.Volume&&left.IndexHigh==right.IndexHigh&&left.IndexLow==right.IndexLow&&
     (left.IndexHigh!=0||left.IndexLow!=0);
   }
  }
 }
 internal static void DeleteChecked(FileStream file,string path){
  Check(file.SafeFileHandle,path,false,true);
  int yes=1;
  if(!SetFileInformationByHandle(file.SafeFileHandle,4,ref yes,4))throw Failure(path);
 }
 internal static void DeleteFile(string path){
  using(var pins=new Pins()){
   pins.Parent(path,false);
   using(var f=OpenRead(path,true,true))DeleteChecked(f,path);
  }
 }
 // Prune only exact directories derived from files we own. Never enumerate the user tree.
 internal static void Prune(string root,IEnumerable<string> files,bool includeRoot,Action<string> log){
  var dirs=new HashSet<string>(Compare);
  foreach(var file in files){
   for(string d=Path.GetDirectoryName(file);!string.IsNullOrEmpty(d)&&Contains(root,d)&&!Compare.Equals(root,d);d=Path.GetDirectoryName(d))dirs.Add(d);
  }
  if(includeRoot&&root.Length>3)dirs.Add(root);
  foreach(string dir in dirs.OrderByDescending(d=>d.Length)){
   try{
    if(!Exists(dir))continue;
    using(var pins=new Pins()){
     pins.Parent(dir,false);
     if(!Exists(dir))continue;
     Directory.Delete(dir,false);
    }
   }catch(IOException ex){
    // Non-empty parents normally contain user data and must remain.
    if((ex.HResult&65535)!=145&&log!=null)log("保留目录 "+dir+" "+ex.Message);
   }catch(UnauthorizedAccessException ex){if(log!=null)log("保留目录 "+dir+" "+ex.Message);}
  }
 }
}
