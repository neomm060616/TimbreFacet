using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

// Shared config and small helpers for the alpha.6 creation pages.
class InferBatchItem014 {
 public string input="",output="",status="等待",error="";
 public long elapsedMs=0;
 public bool IsActive{get{return status=="运行";}}
}
partial class Config {
 public bool inferShareParams014=false;
 public Mix inferMix014=null;
 public Dictionary<string,Mix> inferPresets014=new Dictionary<string,Mix>();
 public string inferPreset014="";
 public string inferBatchOut014="",inferNameRule014="{name}_rvc",inferBatchFormat014="WAV";
 public List<string> inferBatchFiles014=new List<string>();

 public string sepInput014="",sepBatch014="",sepOutput014="",sepModel014="去伴奏",sepFormat014="wav",sepDtype014="auto";
 public bool sepCopySecondary014=false;

 public string ttsVoice014="",ttsText014="",ttsOutput014="",ttsMode014="single",ttsLastOutput014="",ttsRvcModel014="";
 public int ttsRate014=0,ttsPitch014=0,ttsVolume014=90,ttsRvcSpeaker014=0;
 public bool ttsKeepSegments014=false;
 public List<string> ttsHistory014=new List<string>();
}
partial class MainWindow {
 readonly List<AudioPlayer014> creatorPlayers014=new List<AudioPlayer014>();

 Mix InferActiveMix014(){
  if(conf.inferMix014==null){
   conf.inferMix014=cloneMix(conf.ai);
   if(string.IsNullOrEmpty(conf.inferMix014.dir))conf.inferMix014.dir=modelDir;
   conf.inferMix014.speakerModel=conf.inferSpeakerModel;
   if(conf.inferSpeakerId>=0)conf.inferMix014.speakerId=conf.inferSpeakerId;
   tryBindModelIndex(conf.inferMix014.dir,conf.inferMix014);
  }
  return conf.inferShareParams014?conf.ai:conf.inferMix014;
 }
 void CopyInferParams014(Mix dst,Mix src){
  if(dst==null||src==null)return;
  dst.input=src.input;dst.send=src.send;dst.ear=src.ear;dst.pitch=src.pitch;dst.gate=src.gate;dst.chunk=src.chunk;dst.blend=src.blend;
  dst.k=src.k==null?new Mix().k:(float[])src.k.Clone();
 }
 Mix PrepareInferenceMix014(string model,int speakerId,Mix source){
  var m=cloneMix(source==null?InferActiveMix014():source);
  int oldSpeaker=m.speakerId;string oldModel=m.speakerModel;string oldDir=m.dir;
  bool changed=oldModel!=model||oldSpeaker!=speakerId;
  m.dir=model;m.speakerModel=model;m.speakerId=speakerId;m.k[28]=speakerId+1;
  if(changed||string.IsNullOrEmpty(m.index)||!File.Exists(m.index))tryBindModelIndex(model,m);
  m.speakerModel=model;m.speakerId=speakerId;m.k[28]=speakerId+1;
  if(!string.IsNullOrEmpty(m.index)&&!File.Exists(m.index))m.index="";
  return m;
 }
 void SelectInferenceModel014(string name){
  if(running||externalRvcActive)return;
  string dir=Path.Combine(modelsRoot,name??"");
  if(!localFolder(dir)||missing(dir,rvcModels)!=""){error="模型目录缺少 voice.onnx 或 content.onnx";render();return;}
  conf.modelDir=conf.ai.dir=dir;tryBindModelIndex(dir,conf.ai);conf.aiName=string.IsNullOrEmpty(name)?"默认音色":name;
  if(!conf.inferShareParams014&&conf.inferMix014!=null){
   conf.inferMix014.dir=dir;
   if(!string.Equals(conf.inferMix014.speakerModel,dir,StringComparison.OrdinalIgnoreCase)){conf.inferMix014.speakerModel=dir;conf.inferMix014.speakerId=conf.inferSpeakerId>=0?conf.inferSpeakerId:0;conf.inferMix014.k[28]=conf.inferMix014.speakerId+1;conf.inferMix014.index="";}
  }
  syncMix();save();error="";render();
 }
 void RegisterCreatorPlayer014(AudioPlayer014 p){
  if(p==null)return;creatorPlayers014.RemoveAll(x=>x==null);creatorPlayers014.Add(p);
 }
 void StopCreatorAudio014(){
  foreach(var p in creatorPlayers014.ToArray()){try{p.Stop();}catch{}}
 }
 // Page builders create fresh players on every structural re-render. Retire the
 // previous page's players so MediaPlayer handles, DispatcherTimers and decoded
 // waveform buffers are released instead of accumulating for the whole session.
 void RetireCreatorPlayers014(){
  foreach(var p in creatorPlayers014.ToArray()){try{p.Shutdown();}catch{}}
  creatorPlayers014.Clear();
 }
 void ShutdownCreatorPlayers014(){
  foreach(var p in creatorPlayers014.ToArray()){try{p.Shutdown();}catch{}}
  creatorPlayers014.Clear();
 }
 static string SafeFilePart014(string value){
  if(value==null)value="";
  var bad=Path.GetInvalidFileNameChars();var sb=new StringBuilder();foreach(char c in value)sb.Append(Array.IndexOf(bad,c)>=0?'_':c);string s=sb.ToString().Trim().Trim('.');
  if(s.Length>90)s=s.Substring(0,90);return s;
 }
 string InferBatchOutputFor014(string input,string outDir,string rule,string modelName,int index){
  if(string.IsNullOrWhiteSpace(outDir))return "";
  string name=Path.GetFileNameWithoutExtension(input??"audio");string r=string.IsNullOrWhiteSpace(rule)?"{name}_rvc":rule;
  r=r.Replace("{name}",name).Replace("{index}",(index+1).ToString("000")).Replace("{model}",modelName??"").Replace("{date}",DateTime.Now.ToString("yyyyMMdd_HHmmss"));
  r=SafeFilePart014(r);if(r.Length==0)r="output";
  if(!r.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))r+=".wav";
  return Path.Combine(outDir,r);
 }
 void LoadInferBatchFromConfig014(){
  if(inferBatchItems014.Count>0)return;
  if(conf.inferBatchFiles014==null)conf.inferBatchFiles014=new List<string>();
  foreach(var f in conf.inferBatchFiles014){if(!string.IsNullOrWhiteSpace(f)&&File.Exists(f))inferBatchItems014.Add(new InferBatchItem014{input=f,status="等待"});}
 }
 void SaveInferBatchFiles014(){
  conf.inferBatchFiles014=inferBatchItems014.Select(x=>x.input).ToList();save();
 }
 string UniqueOutput014(string path,List<InferBatchItem014> items,InferBatchItem014 self){
  if(string.IsNullOrEmpty(path))return path;string dir=Path.GetDirectoryName(path),baseName=Path.GetFileNameWithoutExtension(path),ext=Path.GetExtension(path);
  string candidate=path;int n=2;
  while((items!=null&&items.Any(x=>x!=self&&string.Equals(x.output,candidate,StringComparison.OrdinalIgnoreCase)))||(items!=null&&items.Any(x=>x!=self&&string.Equals(x.input,candidate,StringComparison.OrdinalIgnoreCase)))){
   candidate=Path.Combine(dir,baseName+"_"+(n++)+ext);
  }
  return candidate;
 }
 void RecomputeInferBatchOutputs014(){
  LoadInferBatchFromConfig014();
  foreach(var it in inferBatchItems014){
   if(it.status=="成功"||it.status=="运行")continue;
   string p=InferBatchOutputFor014(it.input,conf.inferBatchOut014,conf.inferNameRule014,Directory.Exists(modelDir)?new DirectoryInfo(modelDir).Name:conf.aiName,inferBatchItems014.IndexOf(it));
   it.output=UniqueOutput014(p,inferBatchItems014,it);
  }
 }
}
