using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

partial class MainWindow {
 // Only delete self-contained model outputs. Refuse other data even when the
 // directory name looks like an imported voice. A library hide has no file I/O.
 static bool ModelOutput014(string relative){
  return Regex.IsMatch(relative,@"\A(?:(?:voice|content|rmvpe|fcpe)\.onnx|voice\.meta\.json|features(?:_spkid[0-9]+)?\.(?:f32|meta\.json)|_s[0-9]+\\features\.(?:f32|meta\.json))\z",
   RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }
 static bool ModelPathUsed014(string dir,string candidate){
  if(string.IsNullOrWhiteSpace(candidate)||!Path.IsPathRooted(candidate))return false;
  string path=Path.GetFullPath(candidate).TrimEnd('\\');
  if(LocalPaths014.Contains(dir,path))return true;
  if(!File.Exists(path)&&!Directory.Exists(path))return false;
  return LocalPaths014.Contains(dir,LocalPaths014.Full(path));
 }
 bool VerifyModelReferences014(string dir){
  if(running||inferenceBusy||inferenceBatchBusy||modelImportBusy||trainBusy||externalRvcActive||ActiveHeavyTask014())
   throw new IOException("请先停止实时处理和模型任务");
  Func<string,bool> uses=path=>ModelPathUsed014(dir,path);
  Func<Mix,bool> shared=m=>m!=null&&(uses(m.dir)||uses(m.index)||uses(m.speakerModel));
  bool current=uses(conf.modelDir)||uses(conf.ai.dir);
  if((!current&&shared(conf.ai))||shared(conf.current.mix)||shared(conf.inferMix014)||
    conf.voices.Values.Any(shared)||conf.presets.Values.Any(p=>p!=null&&shared(p.mix))||
    conf.scenes.Values.Any(s=>s!=null&&(uses(s.modelFolder)||uses(s.indexFile)||uses(s.referenceFolder)||(s.settings!=null&&shared(s.settings.mix))))||
    conf.libraryCovers014.Values.Any(uses)||conf.imports.Values.Any(uses)||uses(conf.trainDataset))
   throw new IOException("预设、场景或其他任务引用此模型或索引，请先解除绑定");
  return current;
 }
 string ModelRoot014(ModelEntry014 e){
  if(e==null||string.IsNullOrWhiteSpace(e.Name)||e.Name.StartsWith("_")||e.Name.StartsWith("."))throw new IOException("受保护的模型目录");
  LocalPaths014.Component(e.Name);
  string dir=LocalPaths014.Full(e.Dir),expected=LocalPaths014.Child(LocalPaths014.Full(modelsRoot),e.Name);
  if(!LocalPaths014.Compare.Equals(dir,expected)||!Directory.Exists(dir))throw new IOException("目录不在当前音色库中");
  return dir;
 }
 static List<string> ModelFiles014(string dir,LocalPaths014.Pins pins,List<FileStream> opened){
  var files=new List<string>();
  var pending=new Stack<string>();pending.Push(dir);
  while(pending.Count>0){
   string folder=pending.Pop();pins.Hold(folder,false);
   foreach(string path in Directory.EnumerateFileSystemEntries(folder)){
    string rel=LocalPaths014.Relative(path.Substring(dir.Length+1));
    var attr=File.GetAttributes(path);
    if((attr&FileAttributes.ReparsePoint)!=0)throw new IOException("发现重解析点："+path);
    if((attr&FileAttributes.Directory)!=0){
     if(!Regex.IsMatch(rel,@"\A_s[0-9]+\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
      throw new IOException("目录包含其他数据："+path);
     pending.Push(path);continue;
    }
    if(!ModelOutput014(rel)||(attr&FileAttributes.ReadOnly)!=0)throw new IOException("保留未知或只读文件："+path);
    var handle=LocalPaths014.OpenRead(path,true,true);
    if(opened!=null)opened.Add(handle);else handle.Dispose();
    files.Add(path);
   }
  }
  if(!files.Any(path=>new[]{"voice.onnx","content.onnx","voice.meta.json"}.Contains(Path.GetFileName(path),LocalPaths014.Compare)))
   throw new IOException("未找到模型文件");
  return files;
 }
 void LibraryDeletePhysical014(ModelEntry014 e){
  try{
   string dir=ModelRoot014(e);bool current=VerifyModelReferences014(dir);
   List<string> planned;
   using(var pins=new LocalPaths014.Pins())planned=ModelFiles014(dir,pins,null);
   if(!confirm014("永久删除本地模型 "+e.Name+" 的 "+planned.Count+" 个模型文件？此操作不可撤销。"+
      (current?"\n将同时取消当前音色选择。":"")+"\n"+dir,"删除本地模型"))return;
   if(!LocalPaths014.Compare.Equals(dir,ModelRoot014(e))||VerifyModelReferences014(dir)!=current)
    throw new IOException("模型状态已发生变化，请重新确认");
   using(var pins=new LocalPaths014.Pins()){
    var handles=new List<FileStream>();
    try{
     var files=ModelFiles014(dir,pins,handles);
     if(!new HashSet<string>(planned,LocalPaths014.Compare).SetEquals(files))throw new IOException("模型文件已发生变化，请刷新");
     for(int i=0;i<files.Count;i++)LocalPaths014.DeleteChecked(handles[i],files[i]);
    }finally{foreach(var handle in handles)handle.Dispose();}
   }
   LocalPaths014.Prune(dir,planned,true,note);
   if(current){
    conf.ai.dir=conf.ai.speakerModel=conf.modelDir=conf.ai.index="";
    conf.ai.speakerId=0;conf.ai.k[28]=0;conf.aiName="默认音色";
   }
   libraryCache014.Remove(e.Dir);conf.librarySelected014=conf.libraryDiagnostic014="";
   conf.libraryRecent014.Remove(e.Name);conf.libraryFavorites014.Remove(e.Name);
   foreach(var members in conf.libraryCategories014.Values)members.Remove(e.Name);
   conf.libraryHidden014.Remove(e.Name);conf.libraryTags014.Remove(e.Name);conf.libraryCustomNames014.Remove(e.Name);
   conf.libraryCovers014.Remove(e.Name);conf.libraryImportTimes014.Remove(e.Name);conf.libraryLastUsed014.Remove(e.Name);
   if(TrySavePreferences014())error="已删除本地模型："+e.Name;
  }catch(Exception ex){error="无法安全删除："+ex.Message;}
  render();
 }
}
