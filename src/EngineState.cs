using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

partial class Config { public int inferSpeakerId=-1; public string inferSpeakerModel=""; }
class Mix {
 public int speakerId;
 public string speakerModel="";
 public float input=0,send=0,ear=0,pitch=0,gate=-54,chunk=0,blend=20;
 public string dir="",index="";
 public float[] id=null;
 public float[] k=new float[]{0,0,0,0,0,0,0,0,-48,0,-18,3,0,-1,0,0,0,0,0,6,605,0,0,4,2,80,50,0,0};
}
partial class MainWindow {
 [DllImport(dll)] static extern void mixSettings(float[] values,int off);
 [DllImport(dll)] static extern void readMeters([Out]float[] levels);
 [DllImport(dll)] static extern int beginCheck();
 [DllImport(dll)] static extern int checkState([Out]float[] data);
 Mix mix{get{return aiMode?conf.ai:conf.current.mix;}}
 Mix cloneMix(Mix m){return json.Deserialize<Mix>(json.Serialize(m));}
 bool sendMuted=true,freezeMeters;
 bool aiMode=true;
 string modelsRoot{get{return Path.Combine(rootDir,"models","rvc");}}
 string modelDir{
  get{
   if(!string.IsNullOrEmpty(conf.modelDir))return conf.modelDir;
   try{
    var d=Directory.Exists(modelsRoot)?Directory.GetDirectories(modelsRoot).Where(x=>{string n=Path.GetFileName(x);return !n.StartsWith("_")&&!n.StartsWith(".");}).OrderBy(x=>x).FirstOrDefault(x=>File.Exists(Path.Combine(x,"voice.onnx"))&&File.Exists(Path.Combine(x,"content.onnx"))):null;
    if(d!=null)return d;
   }catch{}
   return Path.Combine(modelsRoot,"未选择模型");
  }
 }
 public class SpName {public int id{get;set;} public string name{get;set;}}
 public class SpMeta {public int speakerCount=1,speakerId; public SpName[] speakerInfo;}
 static SpMeta speakers(string d){
  try{var s=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<SpMeta>(File.ReadAllText(Path.Combine(d,"voice.meta.json")));
   if(s.speakerCount>0&&s.speakerCount<=65536){if(s.speakerId<0||s.speakerId>=s.speakerCount)s.speakerId=0;return s;}
  }catch{}return new SpMeta();
 }
 static string speakerFile(string d,int id){
  var s=speakers(d);
  string f=Path.Combine(d,"features_spkid"+id+".f32");
  if(File.Exists(f))return f;
  string alt=Path.Combine(d,"_s"+id,"features.f32");
  if(File.Exists(alt))return alt;
  if(Directory.Exists(d)){
   var raw=Directory.GetFiles(d,"*_spkid"+id+".index").FirstOrDefault();
   if(raw!=null){
    string root=AppDomain.CurrentDomain.BaseDirectory;
    string py=Path.Combine(root,"runtime","python","python.exe");
    if(!File.Exists(py))py=Path.Combine(root,"webui","rvc_webui",".venv","Scripts","python.exe");
    try{
     var psi=new System.Diagnostics.ProcessStartInfo(py,"-IB \""+Path.Combine(root,"tools","speaker_index.py")+"\" \""+raw+"\" \""+alt+"\""){UseShellExecute=false,CreateNoWindow=true};
     using(var proc=System.Diagnostics.Process.Start(psi)){if(!proc.WaitForExit(60000))proc.Kill();}
    }catch(Exception e){System.Diagnostics.Debug.WriteLine(e);}
    return alt;
   }
  }
  if(id!=s.speakerId){
   // Native multi-speaker exports are sibling folders (<experiment>_sN).
   // Accept a sibling only if it is an alias of the same voice graph.
   if(!string.IsNullOrEmpty(d)&&id>=0&&id<s.speakerCount){
    string stem=d.TrimEnd('\\','/'),suffix="_s"+s.speakerId;
    if(stem.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))stem=stem.Substring(0,stem.Length-suffix.Length);
    foreach(string sibling in new[]{stem+"_s"+id,stem}){
     string file=Path.Combine(sibling,"features.f32");
     if(!File.Exists(file)||!File.Exists(Path.Combine(sibling,"voice.meta.json")))continue;
     try{
      var other=speakers(sibling);
      if(other.speakerId==id&&other.speakerCount==s.speakerCount&&
         LocalPaths014.SameFile(Path.Combine(d,"voice.onnx"),Path.Combine(sibling,"voice.onnx"))&&LocalPaths014.Exists(file))return file;
     }catch(IOException){}catch(UnauthorizedAccessException){}
    }
   }
   return alt;
  }
  return Path.Combine(d,"features.f32");
 }
 F speakerPicker(bool offline){
  var d=modelDir;var s=speakers(d);var m=conf.ai;
  if(conf.inferSpeakerModel!=d||conf.inferSpeakerId<0||conf.inferSpeakerId>=s.speakerCount){conf.inferSpeakerId=s.speakerId;conf.inferSpeakerModel=d;}
  if(!offline&&(m.speakerModel!=d||m.speakerId<0||m.speakerId>=s.speakerCount))tryBindModelIndex(d,m);
  var names=Enumerable.Range(0,s.speakerCount).Select(i=>i+"").ToList();
  foreach(var n in s.speakerInfo??new SpName[0])if(n!=null&&n.id>=0&&n.id<names.Count)names[n.id]+=" "+n.name;
  int id=offline?conf.inferSpeakerId:m.speakerId;
  var pick=combo(names,names[id],v=>{
   int next=names.IndexOf(v);if(next<0||next==id)return;
   if(offline){
    conf.inferSpeakerId=next;
    if(!conf.inferShareParams014&&conf.inferMix014!=null){conf.inferMix014.speakerModel=d;conf.inferMix014.speakerId=next;conf.inferMix014.k[28]=next+1;conf.inferMix014.dir=d;conf.inferMix014.index="";}
   }
   else{string prev=m.index;m.speakerId=next;tryBindModelIndex(d,m);
    if(running&&prev!=m.index){stop();toggle();}else syncMix();}
   save();render();
  });
  pick.IsEnabled=names.Count>1&&!inferenceBusy&&!inferenceBatchBusy;
  return row("108 * 160",T("Speaker"),pick,T(File.Exists(speakerFile(d,id))?"已找到索引":"无对应索引",12,"sub"));
 }
 void ensureDefaultModel(){
  if(!aiMode)return;
  if(!string.IsNullOrEmpty(conf.modelDir)&&missing(conf.modelDir,rvcModels)=="")return;
  try{
   var d=Directory.Exists(modelsRoot)?Directory.GetDirectories(modelsRoot).Where(x=>{string n=Path.GetFileName(x);return !n.StartsWith("_")&&!n.StartsWith(".");}).OrderBy(x=>x).FirstOrDefault(x=>File.Exists(Path.Combine(x,"voice.onnx"))&&File.Exists(Path.Combine(x,"content.onnx"))):null;
   if(d!=null){conf.modelDir=conf.ai.dir=d;conf.aiName=Path.GetFileName(d);tryBindModelIndex(d,conf.ai);}
  }catch{}
 }
 int modelFeatureDim084(string dir){
  try{
   string f=Path.Combine(dir??"","voice.meta.json");
   if(File.Exists(f)){
    var meta=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(f));
    if(meta!=null&&meta.ContainsKey("featureDim")){int d=Convert.ToInt32(meta["featureDim"]);if(d==256||d==768)return d;}
   }
  }catch{}
  return 768;
 }
 void tryBindModelIndex(string dir,Mix target){
  if(target==null)return;
  try{
   var metaSp=speakers(dir);
   if(target.speakerModel!=dir||target.speakerId<0||target.speakerId>=metaSp.speakerCount)target.speakerId=metaSp.speakerId;
   target.speakerModel=dir;target.k[28]=target.speakerId+1;
   string file=speakerFile(dir,target.speakerId);
   if(!string.IsNullOrEmpty(dir)&&File.Exists(file)){
    long n=new FileInfo(file).Length;
    int dim=modelFeatureDim084(dir);long stride=(long)dim*4;long rows=n/stride;string metaFile=Path.ChangeExtension(file,"meta.json");
    bool metaOk=true;
    if(File.Exists(metaFile)){
     try{
      var meta=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(metaFile));
      if(meta==null||!meta.ContainsKey("dim")||Convert.ToInt32(meta["dim"])!=dim||!meta.ContainsKey("savedRows")||Convert.ToInt64(meta["savedRows"])!=rows)metaOk=false;
     }catch{metaOk=false;}
    }
    if(n>0&&n%stride==0&&n<=4096L*stride&&rows>=1&&metaOk){target.index=file;return;}
   }
  }catch{}
  target.index="";
 }
 void selectEngine(bool useAI,bool reference=false){
  if(reference)return;
  if(takeButton!=null){error="试录中不能切换引擎";return;}
  if(useAI==aiMode)return;
  if(rec){error="请先停止录音再切换引擎";return;}
  if(externalRvcActive){error="请先关闭 RVC 原窗，再使用内置引擎";return;}
  leavePreview();
  bool wasRunning=running;
  if(running)stop();
  aiMode=useAI;phase=0;workerMs=0;blocks=0;
  error=wasRunning?"已释放原设备，确认路由后请点开始变声":"";
  render();
 }
 bool syncMix(){
  var m=mix;
  syncConsole();
  if(configureV2(m.k,m.k.Length,null,aiMode?m.index:null)==0){error="音频主机拒绝当前参数";return false;}
  mixSettings(new[]{m.input,m.send,m.ear,m.pitch,m.gate,m.chunk,m.blend},sendMuted?1:0);
  return true;
 }
 void voice(string name){
  if(!aiMode)return;
  if(name!="默认音色"&&!conf.voices.ContainsKey(name)){error="音色预设不存在";return;}
  var m=name=="默认音色"?new Mix():cloneMix(conf.voices[name]);
  if(running&&(m.dir!=conf.modelDir||m.chunk!=mix.chunk||m.index!=mix.index||restart(m))){
   error="模型或分块不同，请先停止变声再应用";render();return;
  }
  conf.ai=m;if(!string.IsNullOrEmpty(m.dir))conf.modelDir=m.dir;conf.aiName=name;error="";syncMix();save();render();
 }
 void resetBench(){
  if(running){error="停止后再恢复默认";return;}
  if(aiMode){voice("默认音色");return;}
  conf.current.mix=new Mix();choose("自然男声");
 }
}
