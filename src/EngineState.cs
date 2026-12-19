using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

class Mix {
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
 void ensureDefaultModel(){
  if(!aiMode)return;
  if(!string.IsNullOrEmpty(conf.modelDir)&&missing(conf.modelDir,rvcModels)=="")return;
  try{
   var d=Directory.Exists(modelsRoot)?Directory.GetDirectories(modelsRoot).Where(x=>{string n=Path.GetFileName(x);return !n.StartsWith("_")&&!n.StartsWith(".");}).OrderBy(x=>x).FirstOrDefault(x=>File.Exists(Path.Combine(x,"voice.onnx"))&&File.Exists(Path.Combine(x,"content.onnx"))):null;
   if(d!=null){conf.modelDir=conf.ai.dir=d;conf.aiName=Path.GetFileName(d);tryBindModelIndex(d,conf.ai);}
  }catch{}
 }
 void tryBindModelIndex(string dir,Mix target){
  if(target==null)return;
  try{
   string file=Path.Combine(dir??"","features.f32");
   if(!string.IsNullOrEmpty(dir)&&File.Exists(file)){
    long n=new FileInfo(file).Length;
    long rows=n/3072;string metaFile=Path.Combine(dir,"features.meta.json");
    bool metaOk=true;
    if(File.Exists(metaFile)){
     try{
      var meta=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(metaFile));
      if(meta==null||!meta.ContainsKey("dim")||Convert.ToInt32(meta["dim"])!=768||!meta.ContainsKey("savedRows")||Convert.ToInt64(meta["savedRows"])!=rows)metaOk=false;
     }catch{metaOk=false;}
    }
    if(n>0&&n%3072==0&&n<=4096L*3072L&&rows>=1&&metaOk){target.index=file;return;}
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
