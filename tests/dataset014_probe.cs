using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

static class DatasetTests {
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool DeviceIoControl(SafeFileHandle h,uint code,IntPtr a,uint b,IntPtr c,uint d,out uint ret,IntPtr ov);
 static string root,primary,secondary;
 static int n;
 static string dir(string rel){string path=Path.Combine(root,rel);Directory.CreateDirectory(path);return path;}
 static string data(string rel,int sz){
  string file=Path.Combine(root,rel);Directory.CreateDirectory(Path.GetDirectoryName(file));
  using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write)){
   byte[] buf=new byte[Math.Min(65536,sz)];for(int i=0;i<buf.Length;i++)buf[i]=(byte)(i%241);
   while(sz>0){int amount=Math.Min(sz,buf.Length);f.Write(buf,0,amount);sz-=amount;}
  }
  return file;
 }
 static void must(bool ok,string label){if(!ok)throw new Exception(label);}
 static string hash(string file){using(var f=File.OpenRead(file))using(var sha=new SHA256Cng())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
 static int run(string src,string dst,Action<long,long,string> cb=null,CancellationToken ct=default(CancellationToken)){
  return DatasetCopy014.Run(src,dst,primary,secondary,ct,cb,line=>Console.WriteLine("  "+line));
 }
 static void deny(string test,Action operation,string reason){
  try{operation();}
  catch(Exception ex){
   if(!ex.Message.Contains(reason))throw;
   Console.WriteLine("PASS "+test+" "+ex.GetType().Name+" "+ex.Message);return;
  }
  throw new Exception(test+" was allowed");
 }
 static int Main(string[] args){
  root=args[0];
  try{
   string src=dir("Dataset"),dest=Path.Combine(root,@"Documents\DatasetCopies");
   string audio=data(@"Dataset\speaker 1\原声音频.wav",355321);
   dir(@"Dataset\empty");string collision=data(@"Dataset\main.wav",671);
   string before=hash(audio),prev=hash(collision);
   primary=data(@"separation\main.wav",598321);secondary=data(@"separation\伴奏.wav",8321);
   long last=0,totalBytes=0;
   n=run(src,dest,(done,total,path)=>{must(done>=last&&done<=total,"progress");last=done;totalBytes=total;});
   must(n==4&&last==totalBytes&&totalBytes==355321+671+598321+8321&&Directory.Exists(Path.Combine(dest,"empty")),"count/directory/bytes");
   must(hash(Path.Combine(dest,@"speaker 1\原声音频.wav"))==before&&hash(Path.Combine(dest,"main.wav"))==prev&&hash(Path.Combine(dest,"main_sep2.wav"))==hash(primary)&&hash(Path.Combine(dest,"伴奏.wav"))==hash(secondary),"SHA256");
   Console.WriteLine("PASS A+J "+root+" Chinese, spaces, empty directory, collision rename, bytes="+last+" SHA256="+before);
   deny("B child",()=>run(Path.Combine(root,"Documents"),dest),"互相包含");
   deny("B reverse",()=>run(dest,Path.Combine(root,"Documents")),"互相包含");
   deny("B same",()=>run(src,src.ToUpperInvariant().Replace('\\','/')+"/./"),"互相包含");
   string dataDir=dir("Data");data(@"Data\one.bin",3);
   must(run(dataDir,Path.Combine(root,"Database"))==3,"boundary");Console.WriteLine("PASS C Data vs Database");
   deny("D junction",()=>run(dir("junction-source"),Path.Combine(root,"junction-dest")),"junction-loop");
   deny("E symlink",()=>run(dir("symlink-source"),Path.Combine(root,"link-dest")),"link-out");
   deny("E ancestor reparse",()=>run(src,Path.Combine(root,@"symlink-source\link-out\inside")),"重解析点");
   string sparse=Path.Combine(dir("space-test"),"huge.bin");
   using(var s=new FileStream(sparse,FileMode.CreateNew,FileAccess.Write)){
    uint ret;must(DeviceIoControl(s.SafeFileHandle,0x900C4,IntPtr.Zero,0,IntPtr.Zero,0,out ret,IntPtr.Zero),"FSCTL_SET_SPARSE");
    s.SetLength(new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace+1024L*1024*1024*32);
   }
   try{deny("F real sparse",()=>run(Path.GetDirectoryName(sparse),Path.Combine(root,"no-space")),"磁盘空间不足");}
   finally{File.Delete(sparse);}
   var cts=new CancellationTokenSource();string cancelDest=Path.Combine(root,"cancel");
   bool started=false;
   try{run(src,cancelDest,(done,total,path)=>{if(done>10000&&done<total){started=true;cts.Cancel();}},cts.Token);throw new Exception("cancel ignored");}
   catch(OperationCanceledException){must(started&&!Directory.Exists(cancelDest),"cancelled in flight");}
   Console.WriteLine("PASS G cancelled after real write");
   string failDest=Path.Combine(root,"io-fail");FileStream locked=null;
   try{
    deny("H exclusive lock during copy",()=>run(src,failDest,(done,total,path)=>{
     if(done>0&&locked==null)locked=new FileStream(secondary,FileMode.Open,FileAccess.Read,FileShare.None);
    }),secondary);
   }finally{if(locked!=null)locked.Dispose();}
   must(!Directory.Exists(failDest)&&Directory.GetDirectories(root,".tf-copy-*").Length==0,"unfinished left");
   must(Directory.GetFiles(root,"copy-incomplete-*.txt").Any(p=>File.ReadAllText(p).Contains(secondary)),"failure log");
   deny("I existing copy",()=>run(src,dest),"已存在");
   must(hash(audio)==before&&hash(collision)==prev&&hash(Path.Combine(dest,"main.wav"))==prev,"original and previous copy");
   deny("invalid input",()=>run(Path.Combine(root,"absent"),Path.Combine(root,"not-created")),"不存在");
   string newTarget=Path.Combine(root,"new");
   must(run(null,newTarget)==2,"new dataset with no source");
   must(!Directory.Exists(Path.Combine(root,"no-space"))&&Directory.GetFiles(src,"*",SearchOption.AllDirectories).Length==2,"source contents unchanged");
   Console.WriteLine("PASS original hash preserved, no partial tree, copy without prior dataset");
   return 0;
  }catch(Exception ex){Console.WriteLine("FAIL "+ex);return 1;}
 }
}
