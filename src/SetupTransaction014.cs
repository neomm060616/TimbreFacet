using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

// Files are staged on the destination volume. A durable journal precedes the first
// change and is renamed only after startup, shortcuts and HKCU have succeeded.
// Recovery uses the same embedded inventory; directory contents never grant ownership.
partial class Installer {
 sealed class Change {
  public Item Next,Before;
  public string File,Temp,Backup;
 }
 static string pending{get{return Path.Combine(stateDir,"pending014.bin");}}
 static string committed{get{return Path.Combine(stateDir,"committed014.bin");}}
 static readonly byte[] purpose=Encoding.ASCII.GetBytes("TimbreFacet Offline 014 installer journal v1");
 sealed class Transaction {
  public Catalog Cat;
  public OldInstall Old;
  public string Root,Id;
  public bool RootExisted,RegExisted;
  public readonly List<Change> Changes=new List<Change>();
  public readonly Dictionary<string,Change> Names=new Dictionary<string,Change>(ci);
  public readonly Dictionary<string,string> Settings=new Dictionary<string,string>();
  public readonly Dictionary<string,byte[]> Links=new Dictionary<string,byte[]>(ci);
  public string Stage{get{return Path.Combine(Root,".tf-"+Id);}}
  string Ready{get{return Path.Combine(Stage,"ready");}}
  public string App{get{return Path.Combine(Root,appName);}}
  public string PriorApp{get{return Old==null?null:Path.Combine(Old.Root,appName);}}
  public Item Manifest;
  public byte[] Content;
  public Transaction(Catalog catalog,string root){
   Cat=catalog;Root=root;Id=Guid.NewGuid().ToString("N");
   RootExisted=Directory.Exists(root);
   Content=catalog.Manifest();
   Manifest=new Item(manifestName,bytesHash(Content),Content.Length);
  }
  public Item next(string rel){
   if(same(rel,manifestName))return Manifest;
   Item item;
   if(Cat.Main.TryGetValue(rel,out item)||Cat.Packs.TryGetValue(rel,out item))return item;
   throw new InvalidDataException("未知安装项目："+rel);
  }
  public Item previousItem(string rel){
   if(Old==null||!same(Root,Old.Root))return null;
   if(same(rel,manifestName))return Old.List;
   Item item;
   if(Old.Files.TryGetValue(rel,out item)||(Old.List!=null&&Cat.Packs.TryGetValue(rel,out item)))return item;
   return null;
  }
  public void add(Item spec,Item before){
   string slot=Path.Combine(Stage,Changes.Count.ToString("D6"));
   var change=new Change{Next=spec,Before=before,File=LocalPaths014.Child(Root,spec.Path),Temp=slot+".new",Backup=slot+".old"};
   Names.Add(spec.Path,change);Changes.Add(change);
  }
  public void plan(LocalPaths014.Pins pins,Action<int,string> step){
   long needed=0;int count=0;
   foreach(var spec in Cat.Main.Values.Concat(Cat.Packs.Values).Concat(new[]{Manifest})){
    string path=LocalPaths014.Child(Root,spec.Path);
    if(++count%512==0)step(10,"检查目标目录 · "+count+" 项");
    Item before=null;
    if(LocalPaths014.Exists(path)){
     pins.Parent(path,false);
     before=previousItem(spec.Path);
     if(before==null)throw new IOException("拒绝覆盖用户已有文件："+path);
     using(var file=LocalPaths014.OpenRead(path,true)){
      string hash=digest(file);
      if(same(hash,spec.Hash)&&file.Length==spec.Length)continue;
      if(!same(hash,before.Hash)||file.Length!=before.Length)throw new IOException("已有文件已修改，拒绝覆盖："+path);
     }
    }
    add(spec,before);needed+=Math.Max(4096,spec.Length);
   }
   if(new DriveInfo(Path.GetPathRoot(Root)).AvailableFreeSpace<needed+64L*1024*1024)
    throw new IOException("可用空间不足，更新需要 "+Math.Ceiling(needed/1048576.0)+" MB 及临时空间。");
   using(var r=Registry.CurrentUser.OpenSubKey(key)){
    RegExisted=r!=null;
    if(r!=null)foreach(string name in regNames){
     var value=r.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
     if(value==null)continue;
     if(r.GetValueKind(name)!=RegistryValueKind.String)throw new IOException("无法备份安装记录："+name);
     Settings.Add(name,(string)value);
    }
   }
   foreach(var file in new[]{link,desk}){
    pins.Parent(file,true);
    byte[] original=null;
    if(LocalPaths014.Exists(file)){
     if(!owned(file,App)&&!owned(file,PriorApp))throw new IOException("已有其他同名快捷方式："+file);
     using(var f=LocalPaths014.OpenRead(file,true)){
      if(f.Length>1024*1024)throw new IOException("快捷方式大小异常："+file);
      using(var data=new MemoryStream()){f.CopyTo(data);original=data.ToArray();}
     }
    }
    Links.Add(file,original);
   }
   log("PLAN "+Root+" "+Changes.Count+" writes, "+needed+" bytes");
  }
  public void save(){
   byte[] payload;
   using(var ms=new MemoryStream()){
    using(var w=new BinaryWriter(ms,utf8,true)){
     w.Write(Cat.Main[setupName].Hash);w.Write(Root);w.Write(Id);w.Write(RootExisted);
     w.Write(Old!=null);
     if(Old!=null){
      w.Write(Old.Root);w.Write(Old.Release);w.Write(Old.List!=null);
      if(Old.List!=null){w.Write(Old.List.Hash);w.Write(Old.List.Length);}
     }
     w.Write(RegExisted);w.Write(Settings.Count);
     foreach(var setting in Settings){w.Write(setting.Key);w.Write(setting.Value);}
     foreach(string file in new[]{link,desk}){
      w.Write(file);byte[] bytes=Links[file];w.Write(bytes==null?-1:bytes.Length);if(bytes!=null)w.Write(bytes);
     }
     w.Write(Changes.Count);
     foreach(var c in Changes){w.Write(c.Next.Path);w.Write(c.Before!=null);}
    }
    payload=ProtectedData.Protect(ms.ToArray(),purpose,DataProtectionScope.CurrentUser);
   }
   string temp=pending+"."+Id;
   using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    f.Write(payload,0,payload.Length);f.Flush(true);
   }
   File.Move(temp,pending);
   log("PREPARED "+Id);logWriter.Flush();
  }
  public static Transaction load(string file,Catalog cat){
   byte[] payload;
   using(var f=LocalPaths014.OpenRead(file,true)){
    if(f.Length>32*1024*1024)throw new InvalidDataException("恢复记录过大");
    using(var ms=new MemoryStream()){f.CopyTo(ms);payload=ProtectedData.Unprotect(ms.ToArray(),purpose,DataProtectionScope.CurrentUser);}
   }
   using(var r=new BinaryReader(new MemoryStream(payload),utf8)){
    if(!same(r.ReadString(),cat.Main[setupName].Hash))throw new IOException("请使用上次中断的原安装包恢复。");
    var t=new Transaction(cat,LocalPaths014.Full(r.ReadString()));
    t.Id=Guid.ParseExact(r.ReadString(),"N").ToString("N");t.RootExisted=r.ReadBoolean();
    if(t.Root.Length<=3||LocalPaths014.Overlap(t.Root,stateDir))throw new InvalidDataException("无效的恢复路径");
    if(r.ReadBoolean()){
     t.Old=new OldInstall{Root=LocalPaths014.Full(r.ReadString()),Release=r.ReadString()};
     t.Old.Files=cat.Releases[t.Old.Release];
     if(r.ReadBoolean())t.Old.List=new Item(manifestName,r.ReadString(),r.ReadInt64());
     if(!same(t.Old.Root,t.Root)&&LocalPaths014.Overlap(t.Old.Root,t.Root))throw new InvalidDataException("恢复目录重叠");
    }
    t.RegExisted=r.ReadBoolean();int count=r.ReadInt32();
    for(int i=0;i<count;i++){
     string name=r.ReadString();if(!regNames.Contains(name))throw new InvalidDataException("无效的注册信息");
     t.Settings.Add(name,r.ReadString());
    }
    foreach(string path in new[]{link,desk}){
     if(!same(r.ReadString(),path))throw new IOException("快捷方式目录发生了变化。");
     int n=r.ReadInt32();t.Links.Add(path,n<0?null:r.ReadBytes(n));
    }
    count=r.ReadInt32();
    for(int i=0;i<count;i++){
     var next=t.next(r.ReadString());bool replace=r.ReadBoolean();
     var old=replace?t.previousItem(next.Path):null;
     if(replace&&old==null)throw new InvalidDataException("无法核实旧版本文件："+next.Path);
     t.add(next,old);
    }
    return t;
   }
  }
  void stageFile(Change c,Stream source){
   if(source==null)throw new InvalidDataException("缺少内嵌资源："+c.Next.Path);
   using(var output=new FileStream(c.Temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    int read;long total=0;
    while((read=source.Read(copyBuffer,0,copyBuffer.Length))>0){
     total+=read;if(total>c.Next.Length)throw new InvalidDataException("资源超长："+c.Next.Path);
     output.Write(copyBuffer,0,read);
    }
    if(total!=c.Next.Length)throw new EndOfStreamException(c.Next.Path);
   }
   verifyFile(c.Temp,c.Next);
  }
  public void stage(Action<int,string> step){
   var assembly=Assembly.GetExecutingAssembly();
   int i=0,last=-1;
   foreach(var item in Cat.Main.Values){
    Change c;
    int pct=11+22*(++i)/Cat.Main.Count;
    if(last!=pct){last=pct;step(pct,"准备主程序 · "+item.Path);}
    if(!Names.TryGetValue(item.Path,out c))continue;
    using(var source=same(item.Path,setupName)?File.OpenRead(self):assembly.GetManifestResourceStream(item.Path))stageFile(c,source);
   }
   var seen=new HashSet<string>(ci);long bytes=0,total=Math.Max(1,Packs014.Uncompressed.Sum());
   foreach(var pack in Packs014.Names)using(var zip=ZipFile.OpenRead(packPath(pack))){
    foreach(var e in zip.Entries){
     string rel=LocalPaths014.Relative(e.FullName);
     Item spec;
     if(!Cat.Packs.TryGetValue(rel,out spec)||!seen.Add(rel)||e.Length!=spec.Length)throw new InvalidDataException("无效离线资源："+rel);
     Change c;
     if(Names.TryGetValue(rel,out c))using(var source=e.Open())stageFile(c,source);
     bytes+=e.Length;int pct=33+(int)(40*bytes/total);
     if(last!=pct){last=pct;step(pct,"准备离线资源 · "+rel);}
    }
   }
   if(seen.Count!=Cat.Packs.Count)throw new InvalidDataException("资源包条目不完整");
   Change list;
   if(Names.TryGetValue(manifestName,out list))using(var stream=new MemoryStream(Content))stageFile(list,stream);
  }
  public void deploy(LocalPaths014.Pins pins,Action<int,string> step){
   using(var marker=new FileStream(Ready,FileMode.CreateNew,FileAccess.Write,FileShare.None)){marker.WriteByte(1);marker.Flush(true);}
   int i=0;
   foreach(var c in Changes){
    pins.Parent(c.File,true);
    if(c.Before!=null){
     verifyFile(c.File,c.Before);File.Replace(c.Temp,c.File,c.Backup);
    }else File.Move(c.Temp,c.File);
    if(++i%512==0)step(73+10*i/Changes.Count,"部署 "+i+" / "+Changes.Count);
   }
   i=0;int total=Cat.Main.Count+Cat.Packs.Count;
   foreach(var spec in Cat.Main.Values.Concat(Cat.Packs.Values)){
    string file=LocalPaths014.Child(Root,spec.Path);
    pins.Parent(file,false);verifyFile(file,spec);
    if(++i%512==0)step(83+12*i/total,"验证已部署文件 "+i+" / "+total);
   }
   loadDeployed(Root,Cat);log("VERIFIED TARGET "+total+" files "+Root);
   step(96,"检查程序启动");verifyStartup(Root);
  }
  public void register(bool desktop){
   foreach(string file in new[]{link,desk}){
    if(same(file,desk)&&!desktop){
     if(Links[file]!=null)removeOwnedLink(file,PriorApp);
     continue;
    }
    string temp=Path.Combine(Path.GetDirectoryName(file),".tf-"+Id+".lnk");
    if(LocalPaths014.Exists(temp))throw new IOException("快捷方式临时文件已存在");
    try{
     shortcut(temp,App,PriorApp);
     if(!owned(temp,App))throw new IOException("无法验证快捷方式："+temp);
     if(Links[file]==null)File.Move(temp,file);
     else{
      verifyFile(file,new Item("old.lnk",bytesHash(Links[file]),Links[file].Length));
      File.Replace(temp,file,null);
     }
    }finally{if(File.Exists(temp)&&owned(temp,App))LocalPaths014.DeleteFile(temp);}
   }
   using(var reg=Registry.CurrentUser.CreateSubKey(key)){
    reg.SetValue("DisplayName","音棱 TimbreFacet "+BuildInfo.DisplayVersion);reg.SetValue("DisplayVersion",BuildInfo.DisplayVersion);
    reg.SetValue("DisplayIcon",App);reg.SetValue("UninstallString","\""+Path.Combine(Root,setupName)+"\" /remove");
    reg.SetValue("InstallLocation",Root);reg.Flush();
   }
  }
  void restoreRegistration(){
   if(RegExisted){
    using(var r=Registry.CurrentUser.CreateSubKey(key))foreach(string k in regNames){
     if(Settings.ContainsKey(k))r.SetValue(k,Settings[k]);else r.DeleteValue(k,false);
    }
   }else{
    using(var r=Registry.CurrentUser.OpenSubKey(key,true)){
     if(r!=null)foreach(string name in regNames)r.DeleteValue(name,false);
    }
    bool empty;
    using(var r=Registry.CurrentUser.OpenSubKey(key))empty=r!=null&&r.ValueCount==0&&r.SubKeyCount==0;
    if(empty)Registry.CurrentUser.DeleteSubKey(key,false);
   }
   foreach(var pair in Links){
    string path=pair.Key;
    using(var pins=new LocalPaths014.Pins()){
     pins.Parent(path,true);
     if(LocalPaths014.Exists(path)){
      using(var f=LocalPaths014.OpenRead(path,true))if(pair.Value!=null&&same(digest(f),bytesHash(pair.Value)))continue;
      if(!owned(path,App))throw new IOException("快捷方式已变更，未覆盖："+path);
      LocalPaths014.DeleteFile(path);
     }
     if(pair.Value!=null)using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(pair.Value,0,pair.Value.Length);
    }
   }
  }
  public void rollback(){
   log("ROLLBACK "+Id);
   if(LocalPaths014.Exists(Stage)&&LocalPaths014.Exists(Ready)){
    using(var pins=new LocalPaths014.Pins()){
     pins.Hold(Stage,false);
     foreach(var c in Changes.AsEnumerable().Reverse()){
      if(LocalPaths014.Exists(c.Backup)){
       pins.Parent(c.File,false);
       if(c.Before==null)throw new IOException("未知备份："+c.Backup);
       verifyFile(c.Backup,c.Before);
       if(LocalPaths014.Exists(c.File)){verifyFile(c.File,c.Next);File.Replace(c.Backup,c.File,null);}
       else File.Move(c.Backup,c.File);
      }else if(c.Before==null&&!LocalPaths014.Exists(c.Temp)&&LocalPaths014.Exists(c.File)){
       pins.Parent(c.File,false);
       using(var f=LocalPaths014.OpenRead(c.File,true,true)){
        if(!matches(f,c.Next))throw new IOException("已更改，未回滚："+c.File);
        LocalPaths014.DeleteChecked(f,c.File);
       }
      }
     }
    }
   }
   restoreRegistration();discard(false);log("ROLLBACK COMPLETE "+Id);
  }
  public void discard(bool success){
   if(Directory.Exists(Stage)){
    using(var pins=new LocalPaths014.Pins()){
     pins.Hold(Stage,false);
     foreach(var c in Changes){
      if(LocalPaths014.Exists(c.Temp))LocalPaths014.DeleteFile(c.Temp);
      if(success&&c.Before!=null&&LocalPaths014.Exists(c.Backup)){
       verifyFile(c.Backup,c.Before);LocalPaths014.DeleteFile(c.Backup);
      }
     }
    }
    if(LocalPaths014.Exists(Ready))LocalPaths014.DeleteFile(Ready);
    Directory.Delete(Stage,false);
   }
   if(!success)LocalPaths014.Prune(Root,Changes.Select(c=>c.File),!RootExisted,log);
   LocalPaths014.DeleteFile(success?committed:pending);
  }
 }
 static void recoverPending(){
  if(!LocalPaths014.Exists(pending)&&!LocalPaths014.Exists(committed))return;
  withLog(delegate{
   ensureStopped();var cat=new Catalog();
   if(LocalPaths014.Exists(pending))Transaction.load(pending,cat).rollback();
   if(LocalPaths014.Exists(committed)){
    var t=Transaction.load(committed,cat);
    if(!same(previous(),t.Root))throw new IOException("已提交的安装位置发生变化，未执行清理。");
    inspect(t.Root,cat);verifyStartup(t.Root);retire(t.Old,cat,t.Root);t.discard(true);
   }
  });
 }
 static void install(string path,bool desktop,Action<int,string> step){
  recoverPending();
  withLog(delegate{
   string root=validate(path),prior=previous();
   if(prior!=null)ensureStopped();
   var cat=new Catalog();var old=inspect(prior,cat);
   verifyPacks(step);
   var t=new Transaction(cat,root){Old=old};
   bool prepared=false,complete=false;
   try{
    using(var pins=new LocalPaths014.Pins()){
     if(old!=null)pins.Hold(old.Root,false);
     t.plan(pins,step);t.save();prepared=true;
     pins.Hold(root,true);LocalPaths014.NewDirectory(t.Stage);pins.Hold(t.Stage,false);
     t.stage(step);t.deploy(pins,step);step(98,"更新快捷方式与安装记录");
     t.register(desktop);step(98,"提交安装记录");File.Move(pending,committed);complete=true;log("COMMIT "+root);
    }
   }catch(Exception beforeCommit){
    if(prepared&&!complete){
     try{t.rollback();}
     catch(Exception rollback){throw new IOException(beforeCommit.Message+"。回滚未完成，请重试原安装包。"+rollback.Message+" 日志："+lastLog,beforeCommit);}
    }
    throw;
   }
   // No exception in old-location cleanup may roll back a verified new install.
   step(99,"清理已核实的旧文件");
   retire(old,cat,root);
   try{t.discard(true);}catch(Exception e){warn("暂存区清理将重试 "+e.Message);}
   step(100,cleanupWarning??"安装完成");
  });
 }
}
