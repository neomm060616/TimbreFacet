using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
partial class MainWindow {
 string decibel(float x){return x<=0?"−∞":x<.001?"<−60":(20*Math.Log10(x)).ToString("0.0");}
 string bankDir(string group){return Path.Combine(rootDir,"默认音源",group);}
 static void plainMigrationPath084(string path){
  if(string.IsNullOrWhiteSpace(path))throw new InvalidDataException("路径为空");
  string full=Path.GetFullPath(path);
  if(full.Length<3||full[1]!=':'||full[2]!='\\')throw new InvalidDataException("只支持本地固定盘路径");
 }
 static byte[] ReadAllLimited084(Stream source,long limit){
  using(var memory=new MemoryStream()){
   var buffer=new byte[32768];int n;
   while((n=source.Read(buffer,0,buffer.Length))>0){
    if(memory.Length+n>limit)throw new InvalidDataException("文件超过大小限制");
    memory.Write(buffer,0,n);
   }
   return memory.ToArray();
  }
 }
 static void migrationWrite084(string file,byte[] data){
  string tmp=file+".tmp-"+Guid.NewGuid().ToString("N");
  File.WriteAllBytes(tmp,data);
  if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
 }
 static void migrationWriteText084(string file,string text){migrationWrite084(file,new UTF8Encoding(false).GetBytes(text));}
 static string local084Path(BinaryReader reader){
  int length=reader.ReadInt32();
  if(length<0||length>32768)throw new InvalidDataException();
  if(length==0)return null;
  byte[] bytes=reader.ReadBytes(length);
  if(bytes.Length!=length)throw new EndOfStreamException();
  string path=new UTF8Encoding(false,true).GetString(bytes);
  if(path.Length<3||path[1]!=':'||path[2]!='\\'||!localFolder(Path.GetDirectoryName(path.TrimEnd('\\'))??path))throw new InvalidDataException();
  return path;
 }
 static void sendPath084(BinaryWriter w,string path){
  byte[] bytes=Encoding.UTF8.GetBytes(path??"");w.Write(bytes.Length);w.Write(bytes);
 }
 [StructLayout(LayoutKind.Explicit,Size=144)] struct JobLimits084{[FieldOffset(16)]public uint LimitFlags;}
 [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern SafeFileHandle CreateJobObject(IntPtr attributes,string name);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetInformationJobObject(SafeFileHandle job,int kind,ref JobLimits084 limits,uint size);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
 static SafeFileHandle bindOffline084(Process child){
  var job=CreateJobObject(IntPtr.Zero,null);var limits=new JobLimits084{LimitFlags=0x2000};
  try{
   if(job.IsInvalid||!SetInformationJobObject(job,9,ref limits,(uint)Marshal.SizeOf(limits))||!AssignProcessToJobObject(job,child.Handle))throw new IOException("任务隔离失败",new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
   return job;
  }catch{job.Dispose();try{if(!child.HasExited){child.Kill();child.WaitForExit(3000);}}catch{}throw;}
 }
}
