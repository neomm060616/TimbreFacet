using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// Dataset inputs are opened read-only. The only publish operation is a same-volume
// rename of a newly-created sibling, after verifying every staged file.
internal static class DatasetCopy014 {
 sealed class Entry {
  internal string Source,Relative;
  internal long Size,Stamp;
 }
 sealed class Plan {
  internal readonly List<Entry> Files=new List<Entry>();
  internal readonly HashSet<string> Names=new HashSet<string>(LocalPaths014.Compare);
  internal readonly HashSet<string> Directories=new HashSet<string>(LocalPaths014.Compare);
  internal long Bytes,Space;
  internal void Add(string source,string relative,bool track){
   relative=LocalPaths014.Relative(relative);
   if(track){
    string stem=Path.GetFileNameWithoutExtension(relative),ext=Path.GetExtension(relative);
    for(int i=2;Names.Contains(relative)||Directories.Contains(relative);i++)relative=stem+"_sep"+i+ext;
   }
   if(Directories.Contains(relative)||!Names.Add(relative))throw new IOException("目标文件名冲突："+relative);
   using(var input=LocalPaths014.OpenRead(source,false)){
    var row=new Entry{Source=source,Relative=relative,Size=input.Length,Stamp=File.GetLastWriteTimeUtc(source).Ticks};
    checked{Bytes+=row.Size;Space+=Math.Max(4096,row.Size);}
    Files.Add(row);
   }
  }
  internal void Scan(string root,LocalPaths014.Pins pins,CancellationToken token,Action<long,long,string> progress){
   var todo=new Stack<string>();todo.Push(root);
   while(todo.Count!=0){
    token.ThrowIfCancellationRequested();
    string current=todo.Pop();pins.Hold(current,false);
    foreach(string path in Directory.EnumerateFileSystemEntries(current)){
     token.ThrowIfCancellationRequested();
     string rel=LocalPaths014.Relative(path.Substring(root.TrimEnd('\\').Length+1));
     FileAttributes attributes=File.GetAttributes(path);
     if((attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("源目录包含链接或重解析点，已停止："+path);
     if((attributes&FileAttributes.Directory)!=0){
      if(Names.Contains(rel)||!Directories.Add(rel))throw new IOException("重复目录："+path);
      todo.Push(path);
     }else{
      Add(path,rel,false);
      if(Files.Count%128==0&&progress!=null)progress(0,-1,"正在检查 "+Files.Count+" 个文件 · "+path);
     }
    }
   }
  }
 }
 static void Copy(Entry item,string target,byte[] buffer,CancellationToken cancel,Action<int> written,Action created){
  byte[] hash;
  using(var input=LocalPaths014.OpenRead(item.Source,false))
  using(var sha=new SHA256Cng()){
   if(input.Length!=item.Size||File.GetLastWriteTimeUtc(item.Source).Ticks!=item.Stamp)
    throw new IOException("生成清单后源文件发生变化："+item.Source);
   using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.SequentialScan)){
    created();
    while(true){
     cancel.ThrowIfCancellationRequested();
     int size=input.Read(buffer,0,buffer.Length);if(size==0)break;
     output.Write(buffer,0,size);sha.TransformBlock(buffer,0,size,null,0);written(size);
    }
    sha.TransformFinalBlock(new byte[0],0,0);hash=sha.Hash;
   }
  }
  using(var copy=LocalPaths014.OpenRead(target,true))
  using(var sha=new SHA256Cng()){
   while(true){
    cancel.ThrowIfCancellationRequested();
    int n=copy.Read(buffer,0,buffer.Length);if(n==0)break;
    sha.TransformBlock(buffer,0,n,null,0);
   }
   sha.TransformFinalBlock(new byte[0],0,0);
   if(copy.Length!=item.Size||!hash.SequenceEqual(sha.Hash))throw new IOException("副本 SHA256 不匹配："+target);
  }
 }
 static void reportRemaining(Plan plan,int verified,string parent,Action<string> log){
  if(log==null)return;
  string first=verified<plan.Files.Count?plan.Files[verified].Source:"完成校验后尚未提交";
  log("未提交副本，已校验 "+verified+" / "+plan.Files.Count+"，未完成 "+(plan.Files.Count-verified)+"。"+first);
  if(plan.Files.Count==0||!Directory.Exists(parent))return;
  try{
   string file=Path.Combine(parent,"copy-incomplete-"+Guid.NewGuid().ToString("N")+".txt");
   using(var output=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(true))){
    for(int i=0;i<plan.Files.Count;i++)output.WriteLine((i<verified?"已校验但未发布":"未完成")+"\t"+plan.Files[i].Source+"\t"+plan.Files[i].Relative);
   }
   log("未完成文件清单："+file);
  }catch(Exception e){log("未完成清单保存失败："+e.Message);}
 }
 internal static int Run(string dataset,string destination,string primary,string secondary,CancellationToken cancel,
                         Action<long,long,string> progress,Action<string> log){
  cancel.ThrowIfCancellationRequested();
  string root=string.IsNullOrWhiteSpace(dataset)?null:LocalPaths014.Full(dataset);
  string final=LocalPaths014.Full(destination),parent=Path.GetDirectoryName(final);
  if(string.IsNullOrEmpty(parent))throw new IOException("请选择新的副本目录");
  if(root!=null){
   if(LocalPaths014.Overlap(root,final))throw new IOException("数据集与目标目录不能相同或互相包含："+root+" → "+final);
   if(!Directory.Exists(root))throw new DirectoryNotFoundException("训练数据集不存在或不可访问："+root);
  }
  if(LocalPaths014.Exists(final))throw new IOException("目标副本已存在，未覆盖："+final);
  string stage=Path.Combine(parent,".tf-copy-"+Guid.NewGuid().ToString("N"));
  if(root!=null&&LocalPaths014.Overlap(root,stage))throw new IOException("临时目录与数据集重叠");
  var plan=new Plan();
  using(var pins=new LocalPaths014.Pins()){
   if(root!=null)plan.Scan(root,pins,cancel,progress);
   foreach(string input in secondary==null?new[]{primary}:new[]{primary,secondary}){
    cancel.ThrowIfCancellationRequested();
    string path=LocalPaths014.Full(input);pins.Parent(path,false);
    if(!File.Exists(path))throw new FileNotFoundException("分离结果不存在："+path);
    plan.Add(path,Path.GetFileName(path),true);
   }
   foreach(var item in plan.Files){
    LocalPaths014.Child(final,item.Relative);LocalPaths014.Child(stage,item.Relative);
   }
   var drive=new DriveInfo(Path.GetPathRoot(final));
   long needed=checked(plan.Space+(plan.Directories.Count+1L)*4096L);
   if(drive.AvailableFreeSpace<needed)throw new IOException("磁盘空间不足："+drive.Name+" 需至少 "+needed+" 字节，可用 "+drive.AvailableFreeSpace+" 字节。");
   cancel.ThrowIfCancellationRequested();pins.Hold(parent,true);
   LocalPaths014.NewDirectory(stage);
   var created=new List<string>();var folders=new List<string>();
   int verified=0;long done=0;bool published=false;
   try{
    using(var destPins=new LocalPaths014.Pins()){
     destPins.Hold(stage,false);
     foreach(string rel in plan.Directories.OrderBy(n=>n.Length)){
      cancel.ThrowIfCancellationRequested();
      string dir=LocalPaths014.Child(stage,rel);
      LocalPaths014.NewDirectory(dir);folders.Add(dir);destPins.Hold(dir,false);
     }
     byte[] buffer=new byte[256*1024];
     foreach(var item in plan.Files){
      cancel.ThrowIfCancellationRequested();
      string target=LocalPaths014.Child(stage,item.Relative);
      if(progress!=null)progress(done,plan.Bytes,item.Source);
      try{
       Copy(item,target,buffer,cancel,count=>{done+=count;if(progress!=null)progress(done,plan.Bytes,item.Source);},()=>created.Add(target));
       verified++;
      }catch(OperationCanceledException){throw;}
      catch(Exception ex){throw new IOException("复制失败："+item.Source+" → "+target+" · "+ex.Message,ex);}
     }
    }
    cancel.ThrowIfCancellationRequested();
    if(LocalPaths014.Exists(final))throw new IOException("目标副本已存在，未覆盖："+final);
    Directory.Move(stage,final);published=true;
    return verified;
   }finally{
    if(!published){
     foreach(var file in created){
      try{LocalPaths014.DeleteFile(file);}catch(Exception e){if(log!=null)log("保留临时文件："+file+" · "+e.Message);}
     }
     LocalPaths014.Prune(stage,created.Concat(folders.Select(d=>Path.Combine(d,"_"))),true,log);
     reportRemaining(plan,verified,parent,log);
    }
   }
  }
 }
}
