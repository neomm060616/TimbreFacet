using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Globalization;

partial class MainWindow {
 [StructLayout(LayoutKind.Explicit,Size=144)] struct TrainJobExt{[FieldOffset(16)] public uint LimitFlags;}
 [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode,EntryPoint="CreateJobObjectW")] static extern IntPtr CreateJobObjectTrain(IntPtr attr,string name);
 [DllImport("kernel32.dll",SetLastError=true,EntryPoint="SetInformationJobObject")] static extern bool SetInformationJobObjectTrain(IntPtr job,int cls,ref TrainJobExt info,uint len);
 [DllImport("kernel32.dll",SetLastError=true,EntryPoint="AssignProcessToJobObject")] static extern bool AssignProcessToJobObjectTrain(IntPtr job,IntPtr process);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool CloseHandle(IntPtr h);

 Process trainProcess;IntPtr trainJob=IntPtr.Zero;
 bool trainBusy,trainCancelRequested;
 TaskItem014 trainTask014=null;
 string trainStage="",trainError="",trainLog="",trainLoss="",trainExportNote="";
 int trainProgress=-1,trainEpoch,trainEpochPercent,trainTotalEpochs;
 TextBox trainLogBox;TextBlock trainStateText;
 static readonly Regex trainEpochLine=new Regex(@"Training epoch:\s*(\d+)\s*\[(\d+)%\]",RegexOptions.Compiled|RegexOptions.IgnoreCase);
 static readonly Regex trainEpochDone=new Regex(@"====>\s*Epoch:\s*(\d+)",RegexOptions.Compiled|RegexOptions.IgnoreCase);
 static readonly Regex trainLossLine=new Regex(@"loss_disc=([0-9.eE+\-]+).*?loss_gen=([0-9.eE+\-]+).*?loss_fm=([0-9.eE+\-]+).*?loss_mel=([0-9.eE+\-]+).*?loss_kl=([0-9.eE+\-]+)",RegexOptions.Compiled);

 string trainSource084(){
  var cands=new System.Collections.Generic.List<string>();
  string env=Environment.GetEnvironmentVariable("RVC_TRAIN_SOURCE");if(!string.IsNullOrWhiteSpace(env))cands.Add(env);
  cands.Add(Path.Combine(rootDir,"webui","rvc_webui"));
  try{
   string cur=rootDir.TrimEnd('\\');
   for(int i=0;i<5&&!string.IsNullOrEmpty(cur);i++){cands.Add(Path.Combine(cur,"webui","rvc_webui"));cur=Path.GetDirectoryName(cur);}
  }catch{}
  foreach(var d in cands){
   if(string.IsNullOrWhiteSpace(d))continue;
   try{string full=Path.GetFullPath(d);if(File.Exists(Path.Combine(full,"train","train.py"))&&File.Exists(Path.Combine(full,"configs","config.py")))return full;}catch{}
  }
  return "";
 }
 string safeTrainName084(string v){
  if(string.IsNullOrWhiteSpace(v))return "";
  var bad=Path.GetInvalidFileNameChars();var sb=new StringBuilder();
  foreach(char c in v.Trim())sb.Append(Array.IndexOf(bad,c)>=0?'_':c);
  string s=sb.ToString().Trim().Trim('.');
  if(s.Length>64)s=s.Substring(0,64);
  return s;
 }
 string autoTrainPretrained084(bool generator,string sr,string version,bool useF0){
  string source=trainSource084();if(string.IsNullOrEmpty(source))return "";
  string pathStr=version=="v1"?"":"_v2";string f0Str=useF0?"f0":"";
  string rel="assets/pretrained"+pathStr+"/"+f0Str+(generator?"G":"D")+sr+".pth";
  try{return File.Exists(Path.Combine(source,rel.Replace('/',Path.DirectorySeparatorChar)))?rel:"";}catch{return "";}
 }
 void bindTrainJob084(Process p){
  try{
   trainJob=CreateJobObjectTrain(IntPtr.Zero,null);
   if(trainJob==IntPtr.Zero)return;
   var info=new TrainJobExt{LimitFlags=0x2000};
   if(!SetInformationJobObjectTrain(trainJob,9,ref info,(uint)Marshal.SizeOf(typeof(TrainJobExt)))||!AssignProcessToJobObjectTrain(trainJob,p.Handle)){CloseHandle(trainJob);trainJob=IntPtr.Zero;}
  }catch{trainJob=IntPtr.Zero;}
 }
 void setTrainStateUi(){
  try{
   if(trainStateText!=null){
    string text=(trainBusy?"训练中 · ":"")+(string.IsNullOrEmpty(trainStage)?"等待开始":trainStage);
    if(trainProgress>=0)text+=" · "+trainProgress+"%";
    if(!string.IsNullOrEmpty(trainLoss))text+=" · "+trainLoss;
    trainStateText.Text=text;
   }
  }catch{}
 }
 void addTrainLog(string s){
  lock(trainLog){trainLog+=s+Environment.NewLine;if(trainLog.Length>120000)trainLog=trainLog.Substring(trainLog.Length-80000);}
 }
 void onTrainLine(string line){
  if(line==null)return;
  if(line.StartsWith("[[TF_STAGE]] ",StringComparison.Ordinal)){
   trainStage=line.Substring(12).Trim();trainProgress=-1;
   if(trainStage.IndexOf("开始训练",StringComparison.Ordinal)>=0){trainEpoch=0;trainEpochPercent=0;trainLoss="";}
  }else if(line.StartsWith("[[TF_ERROR]] ",StringComparison.Ordinal)){trainError=line.Substring(13).Trim();}
  else if(line.StartsWith("[[TF_PTH]] ",StringComparison.Ordinal)){trainStage="已生成模型 "+line.Substring(11).Trim();}
  else if(line.StartsWith("[[TF_EXPORT_SPEAKER]] ",StringComparison.Ordinal)){trainExportNote="导出说话人 ID "+line.Substring(22).Trim();}
  else if(line.StartsWith("[[TF_EXPORT_SKIPPED]] ",StringComparison.Ordinal)){trainExportNote=line.Substring(22).Trim();}
  else{
   var me=trainEpochLine.Match(line);
   if(me.Success){
    int.TryParse(me.Groups[1].Value,out trainEpoch);int.TryParse(me.Groups[2].Value,out trainEpochPercent);
    trainTotalEpochs=Math.Max(1,conf.trainEpochs);
    trainProgress=(int)Math.Round((((double)Math.Max(0,trainEpoch-1)+trainEpochPercent/100.0)/trainTotalEpochs)*100.0);
   }
   var md=trainEpochDone.Match(line);
   if(md.Success){
    int ep;if(int.TryParse(md.Groups[1].Value,out ep)){trainEpoch=ep;trainTotalEpochs=Math.Max(1,conf.trainEpochs);trainProgress=(int)Math.Round(100.0*ep/trainTotalEpochs);trainEpochPercent=0;}
   }
   var ml=trainLossLine.Match(line);
   if(ml.Success){trainLoss="disc "+ml.Groups[1].Value+" · gen "+ml.Groups[2].Value+" · mel "+ml.Groups[4].Value+" · kl "+ml.Groups[5].Value;}
  }
  addTrainLog(line);
  try{
   this.Dispatcher.BeginInvoke(new Action(delegate{
    if(trainLogBox!=null){trainLogBox.AppendText(line+Environment.NewLine);if(trainLogBox.Text.Length>120000)trainLogBox.Text=trainLogBox.Text.Substring(trainLogBox.Text.Length-80000);trainLogBox.ScrollToEnd();}
    setTrainStateUi();
   }));
  }catch{}
 }
 string trainPyCheck084(string py,out bool cuda,out bool hasFaiss,out bool hasOnnx,out bool hasOnnxRuntime,out bool hasTorchaudio,out bool hasNumpy,out bool hasLibrosa){
  cuda=false;hasFaiss=false;hasOnnx=false;hasOnnxRuntime=false;hasTorchaudio=false;hasNumpy=false;hasLibrosa=false;
  try{
   string code="import importlib.util as u;import torch;print('cuda='+('1' if torch.cuda.is_available() else '0'));print('transformers='+('1' if u.find_spec('transformers') else '0'));print('faiss='+('1' if u.find_spec('faiss') else '0'));print('onnx='+('1' if u.find_spec('onnx') else '0'));print('onnxruntime='+('1' if u.find_spec('onnxruntime') else '0'));print('torchaudio='+('1' if u.find_spec('torchaudio') else '0'));print('numpy='+('1' if u.find_spec('numpy') else '0'));print('librosa='+('1' if u.find_spec('librosa') else '0'))";
   var psi=new ProcessStartInfo(py,"-c \""+code+"\""){WorkingDirectory=rootDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
   using(var p=Process.Start(psi)){
    var so=p.StandardOutput.ReadToEndAsync();var se=p.StandardError.ReadToEndAsync();
    if(!p.WaitForExit(90000)){try{p.Kill();}catch{}return "Python 依赖预检超时";}
    string text=(so.Result??"")+"\n"+(se.Result??"");
    if(p.ExitCode!=0)return "Python 依赖预检失败（torch 等）: "+text.Substring(0,Math.Min(500,text.Length));
    cuda=text.IndexOf("cuda=1",StringComparison.Ordinal)>=0;
    hasFaiss=text.IndexOf("faiss=1",StringComparison.Ordinal)>=0;
    hasOnnx=text.IndexOf("onnx=1",StringComparison.Ordinal)>=0;
    hasOnnxRuntime=text.IndexOf("onnxruntime=1",StringComparison.Ordinal)>=0;
    hasTorchaudio=text.IndexOf("torchaudio=1",StringComparison.Ordinal)>=0;
    hasNumpy=text.IndexOf("numpy=1",StringComparison.Ordinal)>=0;
    hasLibrosa=text.IndexOf("librosa=1",StringComparison.Ordinal)>=0;
    if(text.IndexOf("transformers=1",StringComparison.Ordinal)<0)return "Python 环境缺少 transformers";
    if(!hasTorchaudio)return "Python 环境缺少 torchaudio";
    if(!hasNumpy)return "Python 环境缺少 numpy";
    if(!hasLibrosa)return "Python 环境缺少 librosa";
    return "";
   }
  }catch(Exception ex){return "Python 依赖预检异常："+ex.Message;}
 }
 string findExeInPath084(string exe){
  try{
   string bundled=Path.Combine(rootDir,"tools","ffmpeg",exe);if(File.Exists(bundled))return bundled;
   foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
    if(string.IsNullOrWhiteSpace(dir))continue;
    string p=Path.Combine(dir.Trim(),exe);if(File.Exists(p))return p;
   }
  }catch{}
  return "";
 }
 bool datasetNeedsFfmpeg084(string dir){
  try{
   foreach(string f in Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories)){
    string e=Path.GetExtension(f);if(!string.Equals(e,".wav",StringComparison.OrdinalIgnoreCase))return true;
   }
  }catch{}
  return false;
 }
 List<int> manifestSpeakerIds084(string manifestPath){
  var ids=new List<int>();
  try{
   string text=File.ReadAllText(manifestPath,Encoding.UTF8);
   var mm=Regex.Match(text,"\"speakers\"\\s*:\\s*\\[(.*?)\\]",RegexOptions.Singleline);
   if(mm.Success){
    foreach(Match m in Regex.Matches(mm.Groups[1].Value,"\"id\"\\s*:\\s*(\\d+)")){int v;if(int.TryParse(m.Groups[1].Value,out v))ids.Add(v);}
   }
  }catch{}
  return ids;
 }
 bool manifestNeedsFfmpeg084(string manifestPath){
  try{
   string text=File.ReadAllText(manifestPath,Encoding.UTF8);
   foreach(Match m in Regex.Matches(text,"\"path\"\\s*:\\s*\"([^\"]+)\"")){
    string p=m.Groups[1].Value.Replace("\\\\","\\");
    if(!p.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))return true;
   }
  }catch{}
  return false;
 }
 string preflightTrain084(out string notes){
  notes="";
  string exp=safeTrainName084(conf.trainExp);
  if(string.IsNullOrEmpty(exp))return "请输入实验名";
  bool multi=conf.trainMode=="multi";
  if(!multi){
   if(string.IsNullOrWhiteSpace(conf.trainDataset)||!Directory.Exists(conf.trainDataset))return "请选择存在的数据集目录";
  }else{
   string source0=trainSource084();
   if(conf.trainMultiUseManifest){
    if(string.IsNullOrEmpty(source0))return "未找到 RVC 训练源码目录";
    string mp=Path.Combine(source0,"logs",exp,"multispeaker_manifest.json");
    if(!File.Exists(mp))return "多说话人清单不存在，请先生成清单："+mp;
   }else{
    if(string.IsNullOrWhiteSpace(conf.trainDataset)||!Directory.Exists(conf.trainDataset))return "多说话人模式需要数据集根目录";
    try{if(Directory.GetDirectories(conf.trainDataset).Length==0)return "多说话人根目录下没有子文件夹（命名：名称_ID_重复次数）";}catch{return "无法读取数据集根目录";}
   }
  }
  if(conf.trainEpochs<1||conf.trainEpochs>1200||conf.trainBatch<1||conf.trainBatch>40||conf.trainSaveEvery<1||conf.trainSaveEvery>50)return "训练参数超出范围（epochs 1-1200，batch 1-40，保存间隔 1-50）";
  if(conf.trainSpkId<0||conf.trainSpkId>109)return "单说话人 ID 必须在 0-109";
  if(conf.trainNp<1||conf.trainNp>64||conf.trainPer<1||conf.trainPer>10)return "预处理并行数或切片时长超出范围";
  if(conf.trainIndexCpu<1||conf.trainIndexCpu>64)return "索引 CPU 数超出范围";
  if((conf.trainVersion=="v1"&&conf.trainSr!="40k"&&conf.trainSr!="48k")||(conf.trainVersion=="v2"&&conf.trainSr!="32k"&&conf.trainSr!="40k"&&conf.trainSr!="48k"))return "采样率与版本组合无效";
  string source=trainSource084();if(string.IsNullOrEmpty(source))return "未找到 RVC 训练源码目录（可设置 RVC_TRAIN_SOURCE）";
  string py=importPython084();if(string.IsNullOrWhiteSpace(py))return "未找到 runtime/python/python.exe 或本机 Python 训练环境（可设置 RVC_IMPORT_PYTHON / RVC_WEBUI_PYTHON）";
  if(!File.Exists(Path.Combine(rootDir,"tools","rvc_train_worker.py")))return "缺少 tools/rvc_train_worker.py";
  if(!File.Exists(Path.Combine(source,"assets","hubert_base","config.json"))||!File.Exists(Path.Combine(source,"assets","hubert_base","pytorch_model.bin")))return "缺少 HuBERT 基座（config.json / pytorch_model.bin）: "+Path.Combine(source,"assets","hubert_base");
  if(conf.trainUseF0&&conf.trainF0=="rmvpe"&&!File.Exists(Path.Combine(source,"assets","rmvpe","rmvpe.pt")))return "缺少 RMVPE 权重: "+Path.Combine(source,"assets","rmvpe","rmvpe.pt");
  string preG=string.IsNullOrWhiteSpace(conf.trainPreG)?autoTrainPretrained084(true,conf.trainSr,conf.trainVersion,conf.trainUseF0):conf.trainPreG;
  string preD=string.IsNullOrWhiteSpace(conf.trainPreD)?autoTrainPretrained084(false,conf.trainSr,conf.trainVersion,conf.trainUseF0):conf.trainPreD;
  if(!string.IsNullOrWhiteSpace(preG)&&!File.Exists(Path.Combine(source,preG.Replace('/',Path.DirectorySeparatorChar)))&&!File.Exists(preG))return "预训练生成器路径不存在: "+preG;
  if(!string.IsNullOrWhiteSpace(preD)&&!File.Exists(Path.Combine(source,preD.Replace('/',Path.DirectorySeparatorChar)))&&!File.Exists(preD))return "预训练判别器路径不存在: "+preD;
  if(string.IsNullOrWhiteSpace(preG)||string.IsNullOrWhiteSpace(preD))notes+="未找到预训练底模，将以空路径启动（上游允许不使用底模）。\r\n";
  bool cuda,hasFaiss,hasOnnx,hasOnnxRuntime,hasTorchaudio,hasNumpy,hasLibrosa;
  string err=trainPyCheck084(py,out cuda,out hasFaiss,out hasOnnx,out hasOnnxRuntime,out hasTorchaudio,out hasNumpy,out hasLibrosa);
  if(err!="")return err;
  if(!cuda)notes+="CUDA 不可用，将使用 CPU/上游自动设备（训练会很慢）。\r\n";
  if(conf.trainIndex&&!hasFaiss)return "Python 环境缺少 faiss-cpu，无法建索引";
  bool exportActive=conf.trainExport;
  if(exportActive&&(!hasOnnxRuntime||!hasOnnx))return "Python 环境缺少 onnxruntime 或 onnx，无法自动导出 ONNX";
  if(exportActive){
   if(conf.trainVersion!="v1"){
    string baseContent=Path.Combine(modelsRoot,"_base","content.onnx");
    if(!File.Exists(baseContent))return "缺少自动导出 ONNX 所需的基座: "+baseContent;
   }
   if(conf.trainExportSpeaker>=0){
    if(multi){
     string mp=Path.Combine(source,"logs",exp,"multispeaker_manifest.json");
     if(File.Exists(mp)){
      var ids=manifestSpeakerIds084(mp);
      if(!ids.Contains(conf.trainExportSpeaker))return "导出说话人 ID "+conf.trainExportSpeaker+" 不在多说话人清单中（可用："+string.Join(",",ids.ConvertAll(x=>x.ToString()).ToArray())+"）";
     }
    }else if(conf.trainExportSpeaker!=conf.trainSpkId){
     return "单说话人模型仅训练 speaker ID "+conf.trainSpkId+"，不能导出 "+conf.trainExportSpeaker;
    }
   }
  }
  string ds=conf.trainDataset;
  if(!string.IsNullOrWhiteSpace(ds)&&Directory.Exists(ds)&&datasetNeedsFfmpeg084(ds)&&string.IsNullOrEmpty(findExeInPath084("ffmpeg.exe")))return "数据集包含非 WAV 音频，需要 ffmpeg.exe 在 PATH 中";
  if(multi){
   string mp=Path.Combine(source,"logs",exp,"multispeaker_manifest.json");
   if(File.Exists(mp)&&manifestNeedsFfmpeg084(mp)&&string.IsNullOrEmpty(findExeInPath084("ffmpeg.exe")))return "多说话人清单包含非 WAV 音频，需要 ffmpeg.exe 在 PATH 中";
  }
  notes="预检通过。"+(cuda?"CUDA 可用。":"CUDA 不可用。")+"\r\n"+notes;
  return "";
 }
 async void startTraining(){
  if(trainBusy)return;
  string heavyBlock=TaskBlockingReason014(true,"模型训练");
  if(heavyBlock!=""){error=heavyBlock;render();return;}
  if(conf.trainVersion=="v1"&&conf.trainSr=="32k")conf.trainSr="40k";
  string exp=safeTrainName084(conf.trainExp);if(string.IsNullOrEmpty(exp)){error="请输入实验名";render();return;}conf.trainExp=exp;
  string notes;string pre=preflightTrain084(out notes);
  if(pre!=""){error=pre;trainStage="预检失败";trainError=pre;render();return;}
  string source=trainSource084(),py=importPython084();
  string worker=Path.Combine(rootDir,"tools","rvc_train_worker.py");
  string dataset=conf.trainMode=="multi"&&conf.trainMultiUseManifest?"":(conf.trainDataset??"");
  string preG=conf.trainPreG??"";string preD=conf.trainPreD??"";
  string f0=string.Equals(conf.trainF0,"pm",StringComparison.OrdinalIgnoreCase)?"pm":"rmvpe";
  int saveEvery=Math.Max(1,Math.Min(conf.trainSaveEvery,conf.trainEpochs));
  int spkId=Math.Max(0,Math.Min(109,conf.trainSpkId));
  trainLog="";trainStage="准备训练";trainProgress=-1;trainEpoch=0;trainEpochPercent=0;trainTotalEpochs=conf.trainEpochs;trainLoss="";trainExportNote="";trainError="";trainCancelRequested=false;trainBusy=true;error="";
  trainTask014=BeginTask014("模型训练 · "+exp,"训练",true,()=>stopTraining(),()=>startTraining(),"实验 "+exp+"\n数据模式 "+conf.trainMode+"\n版本 "+conf.trainVersion+" / "+conf.trainSr+"\nEpoch "+conf.trainEpochs+" · Batch "+conf.trainBatch+"\n生成器底模 "+(string.IsNullOrEmpty(preG)?"自动/不使用":preG)+"\n判别器底模 "+(string.IsNullOrEmpty(preD)?"自动/不使用":preD));
  MarkTaskRunning014(trainTask014);save();render();
  addTrainLog(notes);
  try{
   string args="-X utf8 -B \""+worker+"\" --source \""+source+"\" --models \""+modelsRoot+"\" --dataset \""+dataset+"\" --exp \""+exp+"\" --epochs "+conf.trainEpochs+" --batch "+conf.trainBatch+" --save-every "+saveEvery+" --mode "+conf.trainMode+" --sr "+conf.trainSr+" --version "+conf.trainVersion+" --if-f0 "+(conf.trainUseF0?1:0)+" --f0 "+f0+" --spk-id "+spkId+" --np "+conf.trainNp+" --per "+conf.trainPer.ToString("0.0##",CultureInfo.InvariantCulture)+" --pre-g \""+preG+"\" --pre-d \""+preD+"\" --save-latest "+(conf.trainSaveLatest?1:0)+" --cache-gpu "+(conf.trainCacheGpu?1:0)+" --save-weights "+(conf.trainSaveWeights?1:0)+" --gpus \""+(conf.trainGpus??"")+"\" --feature-gpus \""+(conf.trainFeatureGpus??"")+"\" --rmvpe-gpus \""+(conf.trainRmvpeGpus??"")+"\" --index "+(conf.trainIndex?1:0)+" --index-cpu "+conf.trainIndexCpu+" --index-mode "+conf.trainIndexMode+" --export "+(conf.trainExport?1:0)+" --export-speaker "+conf.trainExportSpeaker+" --resume "+(conf.trainResume?1:0)+" --multi-manifest "+(conf.trainMultiUseManifest?1:0);
   var psi=new ProcessStartInfo(py,args){WorkingDirectory=rootDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   psi.StandardOutputEncoding=Encoding.UTF8;psi.StandardErrorEncoding=Encoding.UTF8;
   psi.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
   trainProcess=new Process{StartInfo=psi,EnableRaisingEvents=true};
   trainProcess.OutputDataReceived+=(s,e)=>{if(e.Data!=null)onTrainLine(e.Data);};
   trainProcess.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)onTrainLine("[err] "+e.Data);};
   trainProcess.Start();bindTrainJob084(trainProcess);
   trainProcess.BeginOutputReadLine();trainProcess.BeginErrorReadLine();
   var p=trainProcess;
   await Task.Run(new Action(delegate{try{p.WaitForExit();}catch{}}));
  }catch(Exception ex){trainError=ex.Message;}
  trainBusy=false;
  if(trainJob!=IntPtr.Zero){try{CloseHandle(trainJob);}catch{}trainJob=IntPtr.Zero;}
  int code=-1;try{if(trainProcess!=null&&trainProcess.HasExited)code=trainProcess.ExitCode;}catch{}
  bool ok=code==0&&string.IsNullOrEmpty(trainError);
  trainStage=ok?(string.IsNullOrEmpty(trainExportNote)?"训练完成":"训练完成 · "+trainExportNote):(trainCancelRequested?"已取消":("训练失败"+(code>=0?"（退出码 "+code+"）":"")));
  if(ok){trainProgress=100;trainLoss="";}
  if(!ok)error=string.IsNullOrEmpty(trainError)?trainStage:("训练失败："+trainError);else error="";
  if(ok&&conf.trainExport){
   try{string target=Path.Combine(modelsRoot,exp);if(File.Exists(Path.Combine(target,"voice.onnx"))&&File.Exists(Path.Combine(target,"content.onnx"))&&!running){selectSharedModel(exp);error="";}}catch{}
  }
  try{if(trainProcess!=null)trainProcess.Dispose();}catch{}trainProcess=null;
  if(trainTask014!=null){
   string trainResult="";try{trainResult=Path.Combine(modelsRoot,exp);}catch{}
   AppendTaskLog014(trainTask014,trainStage+(string.IsNullOrEmpty(trainError)?"":" · "+trainError));
   FinishTask014(trainTask014,ok?"成功":trainCancelRequested?"已取消":"失败",ok&&Directory.Exists(trainResult)?trainResult:null);
   trainTask014=null;
  }
  try{File.AppendAllText(Path.Combine(home,"events.log"),DateTime.Now.ToString("o")+" training "+(ok?"ok":"fail")+" exp="+exp+" code="+code+" "+(trainError??"")+Environment.NewLine);}catch{}
  save();render();
 }
 void stopTraining(){
  if(!trainBusy)return;
  trainCancelRequested=true;trainStage="正在取消训练";
  if(trainTask014!=null)AppendTaskLog014(trainTask014,"用户请求取消训练，终止 worker 与 Job 子进程");
  try{if(trainProcess!=null&&!trainProcess.HasExited)trainProcess.Kill();}catch{}
  if(trainJob!=IntPtr.Zero){try{CloseHandle(trainJob);}catch{}trainJob=IntPtr.Zero;}
  setTrainStateUi();render();
 }
 void openTrainingFolder(){
  try{
   string source=trainSource084();string exp=safeTrainName084(conf.trainExp);
   if(string.IsNullOrEmpty(source)||string.IsNullOrEmpty(exp)){error="没有可打开的实验目录";render();return;}
   string dir=Path.Combine(source,"logs",exp);Directory.CreateDirectory(dir);Process.Start("explorer.exe","\""+dir+"\"");
  }catch(Exception ex){error="无法打开实验目录："+ex.Message;}
 }
 void openTrainingLogFile(){
  try{
   string source=trainSource084();string exp=safeTrainName084(conf.trainExp);
   if(string.IsNullOrEmpty(source)||string.IsNullOrEmpty(exp)){error="没有可打开的训练日志";render();return;}
   string file=Path.Combine(source,"logs",exp,"train.log");
   if(!File.Exists(file))file=Path.Combine(source,"logs",exp,"timbre_training_worker.log");
   if(!File.Exists(file)){error="训练日志尚未生成";render();return;}
   Process.Start("notepad.exe","\""+file+"\"");
  }catch(Exception ex){error="无法打开训练日志："+ex.Message;}
 }
 void openMultispeakerManifest084(){
  try{
   string source=trainSource084();string exp=safeTrainName084(conf.trainExp);
   if(string.IsNullOrEmpty(source)||string.IsNullOrEmpty(exp)){error="没有可打开的清单";render();return;}
   string file=Path.Combine(source,"logs",exp,"multispeaker_manifest.json");
   if(!File.Exists(file)){error="多说话人清单尚未生成";render();return;}
   Process.Start("notepad.exe","\""+file+"\"");
  }catch(Exception ex){error="无法打开清单："+ex.Message;}
 }
 async void buildMultispeakerManifest084(){ runManifestBuild084(null); }
 async void buildMultispeakerManifestFromRows084(){
  if(trainBusy)return;
  if(string.IsNullOrWhiteSpace(conf.trainMultiRows)){error="请先在清单行文本框填写：音频文件夹路径|说话人名称|ID|重复次数";render();return;}
  string exp=safeTrainName084(conf.trainExp);if(string.IsNullOrEmpty(exp)){error="请输入实验名";render();return;}
  string source=trainSource084();if(string.IsNullOrEmpty(source)){error="未找到训练源码目录";render();return;}
  string dir=Path.Combine(source,"logs",exp);Directory.CreateDirectory(dir);
  string rowsFile=Path.Combine(dir,"multispeaker_rows.txt");
  try{File.WriteAllText(rowsFile,conf.trainMultiRows,new UTF8Encoding(true));}catch(Exception ex){error="无法保存清单行文件："+ex.Message;render();return;}
  runManifestBuild084(rowsFile);
 }
 async void runManifestBuild084(string rowsFile){
  if(trainBusy)return;
  string manifoldBlock=TaskBlockingReason014(true,"训练清单生成");
  if(manifoldBlock!=""){error=manifoldBlock;render();return;}
  string exp=safeTrainName084(conf.trainExp);if(string.IsNullOrEmpty(exp)){error="请输入实验名";render();return;}
  if(string.IsNullOrEmpty(rowsFile)&&(string.IsNullOrWhiteSpace(conf.trainDataset)||!Directory.Exists(conf.trainDataset))){error="请选择多说话人根目录（子文件夹：名称_ID_重复次数）";render();return;}
  string source=trainSource084();string py=importPython084();string worker=Path.Combine(rootDir,"tools","rvc_train_worker.py");
  if(string.IsNullOrEmpty(source)||string.IsNullOrWhiteSpace(py)||!File.Exists(worker)){error="缺少训练源码、Python 环境或 worker";render();return;}
  conf.trainExp=exp;trainBusy=true;trainStage="生成多说话人清单";trainProgress=-1;trainError="";save();render();
  string err=null;string text=null;
  try{
   string extra=string.IsNullOrEmpty(rowsFile)?(" --dataset \""+conf.trainDataset+"\""):(" --rows-file \""+rowsFile+"\"");
   var psi=new ProcessStartInfo(py,"-X utf8 -B \""+worker+"\" --source \""+source+"\" --models \""+modelsRoot+"\" --exp \""+exp+"\" --build-manifest-only 1"+extra){WorkingDirectory=rootDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
   psi.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
   using(var p=Process.Start(psi)){
    var so=p.StandardOutput.ReadToEndAsync();var se=p.StandardError.ReadToEndAsync();
    if(!p.WaitForExit(120000)){try{p.Kill();}catch{}err="生成清单超时";}
    else{text=(so.Result??"")+(se.Result??"");if(p.ExitCode!=0)err="生成清单失败（退出码 "+p.ExitCode+"）: "+text.Substring(Math.Max(0,text.Length-600));}
   }
  }catch(Exception ex){err=ex.Message;}
  trainBusy=false;
  if(string.IsNullOrEmpty(err)){trainStage="多说话人清单已生成";conf.trainMultiUseManifest=true;save();addTrainLog(text??"");error="";}
  else{trainStage="清单生成失败";trainError=err;addTrainLog(text??"");addTrainLog(err);error=err;}
  render();
 }
}
