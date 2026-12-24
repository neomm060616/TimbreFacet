using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Media;

partial class MainWindow {
 bool inferenceBusy;
 string inferenceStatus="";
 string inferenceDetail="";
 string inferenceError="";
 SoundPlayer inferencePlayer;
 CancellationTokenSource inferenceCts014=null;
 TaskItem014 inferenceTask014=null;
 bool inferenceBatchBusy=false;
 readonly List<InferBatchItem014> inferBatchItems014=new List<InferBatchItem014>();
 CancellationTokenSource inferBatchCts014=null;
 CancellationTokenSource inferBatchItemCts014=null;
 InferBatchItem014 inferBatchCurrent014=null;
 TaskItem014 inferenceBatchTask014=null;
 Action inferBatchRefresh014=null;

 string inferenceF0Name(){
  int a=(int)Math.Round(conf.ai.k[21]);
  return a==1?"YIN":a==2?"RMVPE":a==3?"FCPE":a==4?"Harvest":a==5?"CREPE":"PM";
 }
 string inferenceOutputPath(){
  if(!string.IsNullOrWhiteSpace(conf.inferOutput))return conf.inferOutput.Trim();
  if(!string.IsNullOrWhiteSpace(conf.inferInput)){
   try{
    string dir=Path.GetDirectoryName(conf.inferInput);
    if(localFolder(dir))return Path.Combine(dir,Path.GetFileNameWithoutExtension(conf.inferInput)+"_rvc.wav");
   }catch{}
  }
  try{return Path.Combine(conf.path,"inference_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".wav");}catch{return "";}
 }
 void chooseInferenceInput(){
  if(inferenceBusy)return;
  var d=new Microsoft.Win32.OpenFileDialog{Title="选择要转换的音频",Filter="音频文件|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.ogg|所有文件|*.*",CheckFileExists=true};
  if(d.ShowDialog()!=true)return;
  if(!localFolder(Path.GetDirectoryName(d.FileName))){error="请选择本地音频文件";render();return;}
  string oldAuto=inferenceOutputPath();bool wasAuto=string.IsNullOrWhiteSpace(conf.inferOutput)||string.Equals(conf.inferOutput,oldAuto,StringComparison.OrdinalIgnoreCase);
  conf.inferInput=d.FileName;
  if(wasAuto){conf.inferOutput="";conf.inferOutput=inferenceOutputPath();}
  save();error="";render();
 }
 void chooseInferenceOutput(){
  if(inferenceBusy)return;
  var d=new Microsoft.Win32.SaveFileDialog{Title="选择输出 WAV 位置",Filter="WAV 音频|*.wav",DefaultExt=".wav",FileName=string.IsNullOrEmpty(inferenceOutputPath())?"output_wav":Path.GetFileNameWithoutExtension(inferenceOutputPath())};
  if(d.ShowDialog()!=true)return;
  if(!localFolder(Path.GetDirectoryName(d.FileName))){error="请选择本地输出目录";render();return;}
  conf.inferOutput=d.FileName.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)?d.FileName:d.FileName+".wav";
  save();error="";render();
 }
 void openInferenceFolder(){
  try{
   string path=inferenceOutputPath();
   if(!string.IsNullOrEmpty(path)){string dir=Path.GetDirectoryName(path);if(localFolder(dir)){Process.Start("explorer.exe","\""+dir+"\"");return;}}
   Directory.CreateDirectory(conf.path);Process.Start("explorer.exe","\""+conf.path+"\"");
  }catch(Exception ex){error="无法打开输出目录："+ex.Message;}
 }
 void playInferenceResult(){
  string path=inferenceOutputPath();
  if(string.IsNullOrEmpty(path)||!File.Exists(path)){error="还没有可播放的推理输出";render();return;}
  try{
   stopInferencePlayback();
   inferencePlayer=new SoundPlayer(path);
   inferencePlayer.Play();
   error="正在播放推理结果";
  }catch(Exception ex){error="无法播放推理结果："+ex.Message;}
  render();
 }
 void stopInferencePlayback(){
  try{if(inferencePlayer!=null){inferencePlayer.Stop();inferencePlayer.Dispose();}}catch{}
  inferencePlayer=null;
  StopCreatorAudio014();
 }
 float[] resampleInference084(float[] source,int from,int to){
  if(source==null||source.Length==0||to<=0||to==from)return source;
  int n=(int)Math.Round(source.Length*(double)to/from);
  if(n<1)n=1;
  var dst=new float[n];
  double step=(double)from/to;
  double cutoff=to<from?(double)to/from:1.0;
  const int taps=16;
  for(int i=0;i<n;i++){
   double center=i*step;
   int start=(int)Math.Floor(center)-taps;
   int end=(int)Math.Floor(center)+taps+1;
   double sum=0,weightSum=0;
   for(int j=start;j<end;j++){
    if(j<0||j>=source.Length)continue;
    double x=center-j;
    double t=x/taps;
    double window=0.42+0.5*Math.Cos(Math.PI*t)+0.08*Math.Cos(2*Math.PI*t);
    double sinc;
    if(Math.Abs(x)<1e-9)sinc=cutoff;
    else sinc=Math.Sin(Math.PI*x*cutoff)/(Math.PI*x*cutoff);
    double w=window*sinc;
    sum+=source[j]*w;weightSum+=w;
   }
   dst[i]=(float)(weightSum==0?0:sum/weightSum);
  }
  return dst;
 }
 bool writeInferenceWav084(string output,float[] result,int sampleRate){
  string tmp=output+".tmp-"+Process.GetCurrentProcess().Id+"-"+Guid.NewGuid().ToString("N");
  try{
   using(var w=new BinaryWriter(new FileStream(tmp,FileMode.Create,FileAccess.Write)))
   using(var s=new MemoryStream()){
    int n=result.Length;
    for(int i=0;i<n;i++){short v=(short)Math.Round(Math.Max(-1,Math.Min(1,result[i]))*32767);var b=BitConverter.GetBytes(v);s.Write(b,0,2);}
    byte[] pcm=s.ToArray();
    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Length);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(sampleRate);w.Write(sampleRate*2);w.Write((short)2);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length);w.Write(pcm);
   }
   if(File.Exists(output))File.Delete(output);
   File.Move(tmp,output);
   return true;
  }catch{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}return false;}
 }
 string runInferenceCore084(string model,string input,string output,Mix m,int resampleSr,CancellationToken cancel=default(CancellationToken)){
  cancel.ThrowIfCancellationRequested();
  var data=new float[60*48000+1];
  int n=decodeFile(input,data,data.Length);
  if(n<=0)throw new InvalidDataException("无法解码输入音频（支持 WAV/MP3/FLAC，最长 60 秒）");
  if(n==data.Length)throw new InvalidDataException("输入音频超过 60 秒");
  Array.Resize(ref data,n);
  cancel.ThrowIfCancellationRequested();
  var sw=Stopwatch.StartNew();
  var p=new float[]{0,0,1,1,1,0,1};
  int actual=0;var result=offlineJob084(data,m,p,model,a=>actual=a,cancel);
  sw.Stop();
  cancel.ThrowIfCancellationRequested();
  float peak=0;double sum=0;int clipped=0;
  for(int i=0;i<result.Length;i++){
   float a=Math.Abs(result[i]);
   if(float.IsNaN(a)||float.IsInfinity(a))throw new InvalidDataException("输出包含非有限值");
   if(a>peak)peak=a;sum+=result[i]*result[i];if(a>=0.9999f)clipped++;
  }
  if(peak<=0.0001f)throw new InvalidDataException("输出全零，请检查模型与计算后端");
  int outRate=48000;
  if(resampleSr>=16000&&resampleSr!=48000){result=resampleInference084(result,48000,resampleSr);outRate=resampleSr;}
  cancel.ThrowIfCancellationRequested();
  if(!writeInferenceWav084(output,result,outRate))throw new InvalidDataException("无法写入输出 WAV");
  double peakDb=20*Math.Log10(peak);double rmsDb=10*Math.Log10(sum/Math.Max(1,n));
  return string.Format(CultureInfo.InvariantCulture,"完成 · {0:0.000} 秒 · 峰值 {1:0.00} dB · RMS {2:0.00} dB · {3:0} ms · F0 {4} · 输出 {5} Hz{6}",n/48000.0,peakDb,rmsDb,sw.ElapsedMilliseconds,pitchNames[Math.Max(0,Math.Min(pitchNames.Length-1,actual))]+(actual!=m.k[21]?"（权重不可用，已回退）":""),outRate,clipped>0?" · 削波 "+clipped:"");
 }
 string ValidateInferenceRequest014(out string model,out string input,out string output){
  model=modelDir;input=conf.inferInput;output=inferenceOutputPath();
  if(string.IsNullOrEmpty(model)||!Directory.Exists(model)||!File.Exists(Path.Combine(model,"voice.onnx"))||!File.Exists(Path.Combine(model,"content.onnx")))return "请选择模型目录（需含 voice.onnx 和 content.onnx）";
  if(string.IsNullOrWhiteSpace(input)||!File.Exists(input))return "请选择输入音频";
  if(string.IsNullOrWhiteSpace(output))return "请选择输出位置";
  if(!output.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))output+=".wav";
  try{
   output=Path.GetFullPath(output);string dir=Path.GetDirectoryName(output);if(!Directory.Exists(dir))Directory.CreateDirectory(dir);
   if(!localFolder(dir))return "请选择本地输出目录";
  }catch{return "输出路径无效";}
  try{if(string.Equals(Path.GetFullPath(input),output,StringComparison.OrdinalIgnoreCase))return "输出不能覆盖输入文件";}catch{}
  return "";
 }
 void CancelInference014(){
  try{if(inferenceCts014!=null)inferenceCts014.Cancel();}catch{}
 }
 async void startInference(){
  if(inferenceBusy||inferenceBatchBusy)return;
  string block=TaskBlockingReason014(true,"音频变声");if(block!=""){error=block;render();return;}
  string model,input,output;string verr=ValidateInferenceRequest014(out model,out input,out output);
  if(verr!=""){error=verr;render();return;}
  conf.inferOutput=output;
  Mix baseMix=PrepareInferenceMix014(model,conf.inferSpeakerId,InferActiveMix014());
  int resample=conf.inferResample;
  inferenceBusy=true;inferenceStatus="运行中…";inferenceDetail="";inferenceError="";stopInferencePlayback();error="";
  inferenceCts014=new CancellationTokenSource();
  var cts=inferenceCts014;
  var task=BeginTask014("音频变声 · "+Path.GetFileName(input),"推理",true,()=>CancelInference014(),()=>startInference(),"模型 "+model+"\n输入 "+input+"\n输出 "+output+"\nF0 "+inferenceF0Name()+"\n参数模式 "+(conf.inferShareParams014?"共享实时参数":"独立离线副本"));
  inferenceTask014=task;MarkTaskRunning014(task);
  save();render();
  string detail=null,err=null;bool ok=false,cancelled=false;
  try{detail=await Task.Run(new Func<string>(()=>runInferenceCore084(model,input,output,baseMix,resample,cts.Token)));ok=true;}
  catch(OperationCanceledException){cancelled=true;err="已取消";}
  catch(Exception ex){err=ex==null?"未知错误":ex.Message;}
  inferenceBusy=false;
  if(ReferenceEquals(inferenceCts014,cts)){try{cts.Dispose();}catch{}inferenceCts014=null;}
  inferenceStatus=ok?"成功":cancelled?"已取消":"失败";
  inferenceDetail=ok?detail:"";
  inferenceError=ok?"":(cancelled?"推理已取消":"模型推理失败："+(err??"未知错误"));
  error=inferenceError;
  AppendTaskLog014(task,ok?detail:inferenceError);
  FinishTask014(task,ok?"成功":cancelled?"已取消":"失败",ok?output:null);
  if(ReferenceEquals(inferenceTask014,task))inferenceTask014=null;
  try{File.AppendAllText(Path.Combine(home,"events.log"),DateTime.Now.ToString("o")+" inference "+(ok?"ok":cancelled?"cancelled":"fail")+" model="+model+" input="+input+" output="+output+" f0="+inferenceF0Name()+(ok?"":" error="+inferenceError)+Environment.NewLine);}catch{}
  save();render();
 }

 // ---- batch inference queue -------------------------------------------
 void RefreshInferBatchUi014(){try{if(inferBatchRefresh014!=null)inferBatchRefresh014();}catch{}}
 void AddInferBatchFiles014(IEnumerable<string> paths){
  if(inferenceBusy||inferenceBatchBusy)return;
  LoadInferBatchFromConfig014();int added=0,skipped=0;
  foreach(string f in paths??new string[0]){
   if(string.IsNullOrWhiteSpace(f)||!File.Exists(f)){skipped++;continue;}
   string full=Path.GetFullPath(f);string ext=Path.GetExtension(full).ToLowerInvariant();if(ext!=".wav"&&ext!=".mp3"&&ext!=".flac"&&ext!=".m4a"&&ext!=".aac"&&ext!=".ogg"){skipped++;continue;}
   if(inferBatchItems014.Any(x=>string.Equals(x.input,full,StringComparison.OrdinalIgnoreCase))){skipped++;continue;}
   inferBatchItems014.Add(new InferBatchItem014{input=full,status="等待"});added++;
  }
  RecomputeInferBatchOutputs014();SaveInferBatchFiles014();
  inferenceDetail="已加入 "+added+" 个批量文件"+(skipped>0?"，跳过 "+skipped+" 个无效或重复项":"");
  RefreshInferBatchUi014();
 }
 void AddInferBatchFolder014(string dir){
  if(inferenceBusy||inferenceBatchBusy)return;
  if(string.IsNullOrWhiteSpace(dir)||!Directory.Exists(dir)){error="请选择存在音频的本地目录";render();return;}
  string[] exts={".wav",".mp3",".flac",".m4a",".aac",".ogg"};
  var files=Directory.EnumerateFiles(dir,"*",SearchOption.TopDirectoryOnly).Where(f=>Array.IndexOf(exts,Path.GetExtension(f).ToLowerInvariant())>=0).OrderBy(f=>f).ToArray();
  AddInferBatchFiles014(files);
 }
 void RemoveInferBatchItem014(InferBatchItem014 item){
  if(item==null||item.IsActive||inferenceBatchBusy)return;
  inferBatchItems014.Remove(item);RecomputeInferBatchOutputs014();SaveInferBatchFiles014();RefreshInferBatchUi014();
 }
 void ClearInferBatch014(){
  if(inferenceBatchBusy||inferenceBusy)return;
  inferBatchItems014.Clear();conf.inferBatchFiles014=new List<string>();save();RefreshInferBatchUi014();
 }
 void CancelInferBatchItem014(InferBatchItem014 item){
  if(item==null)return;
  if(item.status=="等待"){item.status="已取消";item.error="用户取消";item.elapsedMs=0;AppendTaskLog014(inferenceBatchTask014,"取消等待项 "+Path.GetFileName(item.input));RefreshInferBatchUi014();return;}
  if(item==inferBatchCurrent014){try{if(inferBatchItemCts014!=null)inferBatchItemCts014.Cancel();}catch{}AppendTaskLog014(inferenceBatchTask014,"取消正在运行项 "+Path.GetFileName(item.input));}
 }
 void CancelInferBatch014(){
  try{if(inferBatchCts014!=null)inferBatchCts014.Cancel();}catch{}
  foreach(var it in inferBatchItems014.Where(x=>x.status=="等待").ToArray()){it.status="已取消";it.error="全部取消";it.elapsedMs=0;}
  try{if(inferBatchItemCts014!=null)inferBatchItemCts014.Cancel();}catch{}
  AppendTaskLog014(inferenceBatchTask014,"用户请求取消全部批量任务");
  RefreshInferBatchUi014();
 }
 void RetryInferBatchItem014(InferBatchItem014 item){
  if(inferenceBusy||inferenceBatchBusy||item==null)return;
  if(item.status=="成功"||item.status=="运行")return;
  item.status="等待";item.error="";item.elapsedMs=0;RecomputeInferBatchOutputs014();
  RunInferBatchJobs014(new List<InferBatchItem014>{item},true);
 }
 void RetryInferBatch014(){
  if(inferenceBusy||inferenceBatchBusy)return;
  var failed=inferBatchItems014.Where(x=>x.status=="失败"||x.status=="已取消").ToList();
  if(failed.Count==0){error="没有失败或已取消的批量项目可重试";render();return;}
  foreach(var it in failed){it.status="等待";it.error="";it.elapsedMs=0;}
  RecomputeInferBatchOutputs014();
  RunInferBatchJobs014(failed,true);
 }
 void StartInferenceBatch014(){
  if(inferenceBusy||inferenceBatchBusy)return;
  LoadInferBatchFromConfig014();RecomputeInferBatchOutputs014();
  var waiting=inferBatchItems014.Where(x=>x.status=="等待").ToList();
  if(waiting.Count==0){error="批量队列没有等待中的项目，请先添加音频或重试失败项";render();return;}
  RunInferBatchJobs014(waiting,false);
 }
 async void RunInferBatchJobs014(List<InferBatchItem014> jobs,bool retryMode){
  if(inferenceBusy||inferenceBatchBusy||jobs==null||jobs.Count==0)return;
  string block=TaskBlockingReason014(true,"批量推理");if(block!=""){error=block;render();return;}
  string model=modelDir;
  if(string.IsNullOrEmpty(model)||!Directory.Exists(model)||!File.Exists(Path.Combine(model,"voice.onnx"))||!File.Exists(Path.Combine(model,"content.onnx"))){error="请选择模型目录（需含 voice.onnx 和 content.onnx）";render();return;}
  if(string.IsNullOrWhiteSpace(conf.inferBatchOut014)){error="请选择批量输出目录";render();return;}
  string outDir=conf.inferBatchOut014.Trim();
  try{if(!Directory.Exists(outDir))Directory.CreateDirectory(outDir);if(!localFolder(outDir)){error="批量输出目录必须是本地可写目录";render();return;}}catch(Exception ex){error="批量输出目录无效："+ex.Message;render();return;}
  string modelName=new DirectoryInfo(model).Name;int speakerId=conf.inferSpeakerId;if(speakerId<0)speakerId=speakers(model).speakerId;
  Mix baseMix=PrepareInferenceMix014(model,speakerId,InferActiveMix014());
  int resample=conf.inferResample;string rule=conf.inferNameRule014;
  // Recompute fresh output names for all selected jobs to reflect the current rule.
  foreach(var it in jobs){
   if(it.status=="成功"||it.status=="运行")continue;
   string p=InferBatchOutputFor014(it.input,outDir,rule,modelName,inferBatchItems014.IndexOf(it));
   if(!string.IsNullOrEmpty(p))p=UniqueOutput014(p,inferBatchItems014,it);
   it.output=p;
  }
  inferenceBusy=true;inferenceBatchBusy=true;inferenceStatus="运行中…";inferenceDetail="批量推理准备中";inferenceError="";error="";
  inferBatchCts014=new CancellationTokenSource();var allCts=inferBatchCts014;
  var task=BeginTask014("批量推理 · "+jobs.Count+" 项","推理",true,()=>CancelInferBatch014(),()=>RetryInferBatch014(),"模型 "+model+"\n输出目录 "+outDir+"\n命名规则 "+rule+"\n参数模式 "+(conf.inferShareParams014?"共享实时参数":"独立离线副本"));
  inferenceBatchTask014=task;inferenceTask014=task;MarkTaskRunning014(task);
  save();if(page==7)render();
  int success=0,failed=0,cancelled=0;string lastOutput=null;var totalSw=Stopwatch.StartNew();
  foreach(var item in jobs.ToArray()){
   if(item.status!="等待")continue;
   if(allCts.IsCancellationRequested){item.status="已取消";item.error="全部取消";RefreshInferBatchUi014();continue;}
   item.status="运行";item.error="";var itemSw=Stopwatch.StartNew();inferBatchCurrent014=item;
   using(var itemCts=CancellationTokenSource.CreateLinkedTokenSource(allCts.Token)){
    inferBatchItemCts014=itemCts;
    AppendTaskLog014(task,"开始 "+Path.GetFileName(item.input));
    inferenceDetail="正在处理 "+Path.GetFileName(item.input)+" ("+(inferBatchItems014.IndexOf(item)+1)+"/"+inferBatchItems014.Count+")";
    RefreshInferBatchUi014();
    try{
     if(string.IsNullOrWhiteSpace(item.output))throw new InvalidDataException("输出路径为空，请检查输出目录、命名规则与模型");
     if(string.Equals(Path.GetFullPath(item.input),Path.GetFullPath(item.output),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("输出不能覆盖输入文件");
     string detail=await Task.Run(new Func<string>(()=>runInferenceCore084(model,item.input,item.output,baseMix,resample,itemCts.Token)));
     item.status="成功";item.error="";success++;lastOutput=item.output;AppendTaskLog014(task,"成功 "+Path.GetFileName(item.input)+" · "+detail);
    }catch(OperationCanceledException){item.status="已取消";item.error="用户取消";cancelled++;AppendTaskLog014(task,"已取消 "+Path.GetFileName(item.input));}
    catch(Exception ex){item.status="失败";item.error=ex==null?"未知错误":ex.Message;failed++;AppendTaskLog014(task,"失败 "+Path.GetFileName(item.input)+" · "+item.error);}
    finally{
     itemSw.Stop();item.elapsedMs=itemSw.ElapsedMilliseconds;inferBatchItemCts014=null;inferBatchCurrent014=null;
     inferBatchCurrent014=null;RefreshInferBatchUi014();
    }
   }
  }
  totalSw.Stop();bool allCancelled=allCts.IsCancellationRequested;try{allCts.Dispose();}catch{}inferBatchCts014=null;inferenceBusy=false;inferenceBatchBusy=false;
  // Waiting items cancelled from the UI never enter the loop above; recount
  // from the real item states so the summary cannot report "已取消 0".
  success=jobs.Count(x=>x.status=="成功");failed=jobs.Count(x=>x.status=="失败");cancelled=jobs.Count(x=>x.status=="已取消");
  string summary="批量结束：成功 "+success+" · 失败 "+failed+" · 已取消 "+cancelled+" · 总耗时 "+totalSw.Elapsed.TotalSeconds.ToString("0.0")+" s";
  inferenceStatus=failed>0?"失败":(success==0&&cancelled>0)?"已取消":"成功";
  inferenceDetail=summary;inferenceError=failed>0||cancelled>0?summary:"";
  error=failed>0||cancelled>0?summary:"";
  string ts=allCancelled?"已取消":(failed>0?"失败":(cancelled>0?"已取消":(success>0?"成功":"已取消")));
  AppendTaskLog014(task,summary);
  FinishTask014(task,ts,success>0?lastOutput:null,summary);
  if(ReferenceEquals(inferenceBatchTask014,task))inferenceBatchTask014=null;
  if(ReferenceEquals(inferenceTask014,task))inferenceTask014=null;
  try{File.AppendAllText(Path.Combine(home,"events.log"),DateTime.Now.ToString("o")+" inference-batch "+ts+" success="+success+" failed="+failed+" cancelled="+cancelled+" model="+model+" total_ms="+totalSw.ElapsedMilliseconds+Environment.NewLine);}catch{}
  save();RefreshInferBatchUi014();if(page==7)render();else updateWorkspace014();
 }
}
