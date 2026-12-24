using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using F=System.Windows.FrameworkElement;

// 0.1.4-alpha.6: real human-voice separation page backed by tools/separate.py
// and the existing pymss engine. No simulated stems/progress are produced.
class SepModelInfo014 {
 public string label="",desc="",resource="",weightFile="",primarySuffix="",secondarySuffix="",primaryLabel="",secondaryLabel="";
}
class SepPair014 {
 public string input="",primary="",secondary="",display="",primaryLabel="",secondaryLabel="";
 public override string ToString(){return display;}
}
partial class MainWindow {
 bool sepBusy014=false,sepCancelRequested014=false;
 CancellationTokenSource sepCts014=null;
 Process sepProcess014=null;
 TaskItem014 sepTask014=null;
 Action sepRefresh014=null;
 string sepStatusMessage014="就绪：选择音频或批量目录、分离模型与输出目录后开始";
 readonly List<SepPair014> sepPairs014=new List<SepPair014>();
 int sepSelectedPair014=-1;
 AudioPlayer014 sepOrigPlayer014=null,sepPrimaryPlayer014=null,sepSecondaryPlayer014=null;
 ComboBox sepPairCombo014=null;
 TextBox sepLogBox014=null;
 bool sepPairRefreshing014=false;
 string sepCurrentInput014="",sepCurrentPrimary014="",sepCurrentSecondary014="";

 static List<SepModelInfo014> SepModels014(){
  return new List<SepModelInfo014>{
   new SepModelInfo014{label="去伴奏",weightFile="model_bs_roformer_ep_368_sdr_12.9628.ckpt",primarySuffix="vocals",secondarySuffix="instrumental",primaryLabel="人声",secondaryLabel="伴奏",desc="BS-RoFormer 368 去伴奏：分离人声与伴奏（vocals / instrumental）。",resource="权重约 610 MB；建议 ≥8 GB 可用内存，CPU 可运行，DirectML 显卡更快。"},
   new SepModelInfo014{label="去混响",weightFile="dereverb_mel_band_roformer_less_aggressive_anvuew_sdr_18.8050.ckpt",primarySuffix="noreverb",secondarySuffix="reverb",primaryLabel="干声（去混响）",secondaryLabel="混响",desc="去混响（温和）：减弱混响并保留一定空间感（noreverb / reverb）。",resource="权重约 871 MB；建议 ≥8 GB 可用内存，CPU 可运行，DirectML 显卡更快。"},
   new SepModelInfo014{label="去混响（激进）",weightFile="dereverb_mel_band_roformer_anvuew_sdr_19.1729.ckpt",primarySuffix="noreverb",secondarySuffix="reverb",primaryLabel="干声（去混响）",secondaryLabel="混响",desc="去混响（激进）：更积极地移除混响，可能影响尾音与空气感（noreverb / reverb）。",resource="权重约 871 MB；建议 ≥8 GB 可用内存，CPU 可运行，DirectML 显卡更快。"},
   new SepModelInfo014{label="去伴奏（激进）",weightFile="model_bs_roformer_ep_317_sdr_12.9755.ckpt",primarySuffix="vocals",secondarySuffix="instrumental",primaryLabel="人声",secondaryLabel="伴奏",desc="BS-RoFormer 317 去伴奏（激进配置；vocals / instrumental）。",resource="权重约 610 MB；建议 ≥8 GB 可用内存，CPU 可运行，DirectML 显卡更快。"},
   new SepModelInfo014{label="提主旋律",weightFile="model_mel_band_roformer_karaoke_aufr33_viperx_sdr_10.1956.ckpt",primarySuffix="main_vocal",secondarySuffix="off_vocal",primaryLabel="主旋律",secondaryLabel="其他声部",desc="卡拉 OK Mel-RoFormer 提取主旋律，辅轨为其他声部/和声（main_vocal / off_vocal）。",resource="权重约 871 MB；建议 ≥8 GB 可用内存，CPU 可运行，DirectML 显卡更快。"}
  };
 }
 static string[] SepAudioExt014(){return new[]{".wav",".mp3",".flac",".m4a",".aac",".ogg"};}
 static List<string> SepAudioFiles014(string dir){
  var result=new List<string>();if(string.IsNullOrWhiteSpace(dir)||!Directory.Exists(dir))return result;string[] exts=SepAudioExt014();
  try{foreach(string f in Directory.EnumerateFiles(dir,"*",SearchOption.TopDirectoryOnly)){if(Array.IndexOf(exts,Path.GetExtension(f).ToLowerInvariant())>=0)result.Add(f);}}catch{}
  result.Sort(StringComparer.OrdinalIgnoreCase);return result;
 }
 void UpdateSepPairsUi014(){
  if(sepPairCombo014==null)return;sepPairRefreshing014=true;
  try{sepPairCombo014.ItemsSource=null;sepPairCombo014.ItemsSource=sepPairs014.Select(x=>x.display).ToList();if(sepSelectedPair014>=0&&sepSelectedPair014<sepPairs014.Count)sepPairCombo014.SelectedIndex=sepSelectedPair014;else sepPairCombo014.SelectedIndex=-1;}finally{sepPairRefreshing014=false;}
 }
 void LoadSepPair014(int index){
  if(index<0||index>=sepPairs014.Count)return;sepSelectedPair014=index;var p=sepPairs014[index];sepCurrentInput014=p.input;sepCurrentPrimary014=p.primary;sepCurrentSecondary014=p.secondary;
  try{if(sepOrigPlayer014!=null&&File.Exists(p.input))sepOrigPlayer014.LoadFile(p.input,0);}catch{}
  try{if(sepPrimaryPlayer014!=null&&File.Exists(p.primary))sepPrimaryPlayer014.LoadFile(p.primary,0);}catch{}
  try{if(sepSecondaryPlayer014!=null&&File.Exists(p.secondary))sepSecondaryPlayer014.LoadFile(p.secondary,0);}catch{}
  if(sepRefresh014!=null)sepRefresh014();
 }
 void ReportSepStatus014(string message){sepStatusMessage014=message??"";try{if(Dispatcher.CheckAccess()){if(sepRefresh014!=null)sepRefresh014();}else Dispatcher.BeginInvoke(new Action(delegate{if(sepRefresh014!=null)sepRefresh014();}));}catch{}}
 void CancelSeparation014(){
  if(!sepBusy014)return;sepCancelRequested014=true;ReportSepStatus014("正在取消人声分离…");
  try{if(sepCts014!=null)sepCts014.Cancel();}catch{}
  try{if(sepProcess014!=null&&!sepProcess014.HasExited)sepProcess014.Kill();}catch{}
  AppendTaskLog014(sepTask014,"用户请求取消人声分离，已终止独立 Python 任务");
 }
 string datasetCopiesRoot014=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TimbreFacet",BuildInfo.Version,"DatasetCopies");
 CancellationTokenSource datasetCopyCts014;
 double datasetCopyFraction014;
 Task<string> CopySepSelectedToDatasetCopy014(){
  return CopyDatasetAsync014(conf.trainDataset,sepCurrentPrimary014,conf.sepCopySecondary014?sepCurrentSecondary014:null);
 }
 void CancelDatasetCopy014(){
  if(datasetCopyCts014==null)return;
  datasetCopyCts014.Cancel();ReportSepStatus014("正在取消复制并清理本次临时副本…");
 }
 async Task<string> CopyDatasetAsync014(string source,string primary,string secondary){
  if(datasetCopyCts014!=null||sepBusy014)return "当前任务仍在进行";
  string blocker=TaskBlockingReason014(true,"创建数据集副本");
  if(blocker!=""){ReportSepStatus014(blocker);return blocker;}
  if(string.IsNullOrWhiteSpace(primary)||!File.Exists(primary)||(secondary!=null&&!File.Exists(secondary))){
   const string missing="未找到选定的分离结果，请检查主轨和辅轨文件";ReportSepStatus014(missing);return missing;
  }
  string name;
  try{name=SafeFilePart014(Path.GetFileName((source??"").TrimEnd('\\','/')));}
  catch(ArgumentException e){ReportSepStatus014("训练数据集路径无效："+e.Message);return e.Message;}
  if(name.Length>40)name=name.Substring(0,40);
  string destination=Path.Combine(datasetCopiesRoot014,(name.Length==0?"dataset":name)+"_copy_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N").Substring(0,8));
  var cts=new CancellationTokenSource();datasetCopyCts014=cts;datasetCopyFraction014=0;
  var task=BeginTask014("创建训练数据集副本","数据集",true,CancelDatasetCopy014,async delegate{await CopyDatasetAsync014(source,primary,secondary);},"目标："+destination);
  MarkTaskRunning014(task);error="";ReportSepStatus014("正在检查路径、文件清单和剩余空间…");
  var clock=Stopwatch.StartNew();
  Action<long,long,string> report=delegate(long done,long total,string path){
   if(clock.ElapsedMilliseconds<100)return;clock.Restart();
   Dispatcher.BeginInvoke(new Action(delegate{
    if(datasetCopyCts014!=cts||cts.IsCancellationRequested)return;
    datasetCopyFraction014=total>0?Math.Min(1,(double)done/total):0;
    ReportSepStatus014(total<0?path:"复制并校验 · "+(datasetCopyFraction014*100).ToString("0.0")+"% · "+done+" / "+total+" 字节 · "+Path.GetFileName(path));
   }));
  };
  string message;
  try{
   int files=await Task.Run(()=>DatasetCopy014.Run(source,destination,primary,secondary,cts.Token,report,line=>AppendTaskLog014(task,line)));
   message="已创建训练数据集副本："+destination+"（已通过 SHA256 校验 "+files+" 个文件，原始数据未改动）";
   FinishTask014(task,"成功",destination,message);
  }catch(OperationCanceledException){
   message="已取消复制，未发布副本。详情请查看任务日志。";FinishTask014(task,"已取消",null,message);
  }catch(Exception ex){
   message="创建数据集副本失败："+ex.Message;error=message;FinishTask014(task,"失败",null,message);
  }finally{
   datasetCopyCts014=null;cts.Dispose();
  }
  ReportSepStatus014(message);return message;
 }
 async void StartSeparation014(){
  if(sepBusy014)return;
  string block=TaskBlockingReason014(true,"人声分离");if(block!=""){error=block;render();return;}
  var models=SepModels014();var model=models.FirstOrDefault(x=>x.label==conf.sepModel014);if(model==null){error="请选择有效的分离模型";render();return;}
  string inputFile=conf.sepInput014??"",batch=conf.sepBatch014??"",outDir=conf.sepOutput014??"";
  if(string.IsNullOrWhiteSpace(batch)&&(string.IsNullOrWhiteSpace(inputFile)||!File.Exists(inputFile))){error="请选择要分离的音频文件，或选择批量目录";render();return;}
  if(!string.IsNullOrWhiteSpace(batch)&&!Directory.Exists(batch)){error="批量目录不存在："+batch;render();return;}
  if(string.IsNullOrWhiteSpace(outDir)){error="请选择分离输出目录";render();return;}
  outDir=outDir.Trim();try{if(!Directory.Exists(outDir))Directory.CreateDirectory(outDir);if(!localFolder(outDir))throw new InvalidDataException("输出目录不是本地固定盘目录");}catch(Exception ex){error="输出目录无效："+ex.Message;render();return;}
  string py=importPython084();string script=Path.Combine(rootDir,"tools","separate.py");string weights=Path.Combine(rootDir,"assets","pymss_weights",model.weightFile);
  if(string.IsNullOrWhiteSpace(py)||!File.Exists(py)){error="未找到可用 Python（runtime/python/python.exe），无法启动人声分离";render();return;}
  if(!File.Exists(script)){error="缺少 tools/separate.py";render();return;}
  if(!File.Exists(weights)){error="缺少分离模型权重："+weights;render();return;}
  string outFormat=conf.sepFormat014??"wav";if(Array.IndexOf(new[]{"wav","flac","mp3","m4a"},outFormat)<0)outFormat="wav";
  List<string> inputs;
  if(!string.IsNullOrWhiteSpace(batch)){inputs=SepAudioFiles014(batch);if(inputs.Count==0){error="批量目录顶层没有可处理的音频文件";render();return;}}
  else inputs=new List<string>{inputFile};
  sepBusy014=true;sepCancelRequested014=false;sepStatusMessage014="准备启动 pymss 分离…";error="";sepCts014=new CancellationTokenSource();var cts=sepCts014;
  var task=BeginTask014("人声分离 · "+model.label,"人声分离",true,()=>CancelSeparation014(),()=>StartSeparation014(),"模型 "+model.label+" ("+model.weightFile+")\n格式 "+outFormat+" · 精度 "+conf.sepDtype014+"\n输入 "+(string.IsNullOrWhiteSpace(batch)?inputFile:"批量目录 "+batch)+"\n输出目录 "+outDir+"\nPython "+py+"\n脚本 "+script);
  sepTask014=task;MarkTaskRunning014(task);if(sepRefresh014!=null)sepRefresh014();
  int exit=-1;bool cancelled=false;string logText="";
  try{
   var data=new Dictionary<string,string>{{"input",inputFile},{"batch",batch},{"output",outDir},{"model",model.label},{"format",outFormat},{"dtype",conf.sepDtype014??"auto"}};
   string payload=json.Serialize(data);
   var psi=new ProcessStartInfo(py,"-X utf8 -IBu \""+script+"\""){WorkingDirectory=rootDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
   var proc=new Process{StartInfo=psi};sepProcess014=proc;proc.Start();using(var job=bindOffline084(proc)){
    DataReceivedEventHandler line=delegate(object s,DataReceivedEventArgs e){
     if(e.Data==null)return;logText+=e.Data+"\r\n";if(logText.Length>120000)logText=logText.Substring(logText.Length-90000);AppendTaskLog014(task,e.Data);
     try{Dispatcher.BeginInvoke(new Action(delegate{if(sepLogBox014!=null){sepLogBox014.AppendText(e.Data+"\r\n");sepLogBox014.ScrollToEnd();}}));}catch{}
    };
    proc.OutputDataReceived+=line;proc.ErrorDataReceived+=line;proc.BeginOutputReadLine();proc.BeginErrorReadLine();
    byte[] bytes=Encoding.UTF8.GetBytes(payload);proc.StandardInput.BaseStream.Write(bytes,0,bytes.Length);proc.StandardInput.Close();
    await Task.Run(new Action(delegate{
     while(!proc.WaitForExit(100)){
      if(cts.IsCancellationRequested){cancelled=true;try{if(!proc.HasExited)proc.Kill();}catch{}break;}
     }
     try{proc.WaitForExit();}catch{}
    }));
    if(cts.IsCancellationRequested)cancelled=true;
    try{if(proc.HasExited)exit=proc.ExitCode;}catch{}
    finally{try{proc.Dispose();}catch{}}
   }
  }catch(Exception ex){
   if(cts.IsCancellationRequested)cancelled=true;else{sepBusy014=false;sepStatusMessage014="人声分离失败："+(ex.Message??"未知错误");error=sepStatusMessage014;AppendTaskLog014(task,sepStatusMessage014);FinishTask014(task,"失败",null);if(sepRefresh014!=null)sepRefresh014();save();return;}
  }finally{
   sepProcess014=null;if(ReferenceEquals(sepCts014,cts)){try{cts.Dispose();}catch{}sepCts014=null;}
  }
  sepBusy014=false;
  if(cancelled||sepCancelRequested014){
   sepStatusMessage014="已取消人声分离";error=sepStatusMessage014;AppendTaskLog014(task,sepStatusMessage014);FinishTask014(task,"已取消",null);if(sepRefresh014!=null)sepRefresh014();save();return;
  }
  if(exit!=0){
   sepStatusMessage014="人声分离失败（退出码 "+exit+"）："+TrimMessage014(logText,400);error=sepStatusMessage014;AppendTaskLog014(task,sepStatusMessage014);FinishTask014(task,"失败",null);if(sepRefresh014!=null)sepRefresh014();save();return;
  }
  // Group outputs by input file and expected suffix from the real pymss model spec.
  var pairs=new List<SepPair014>();
  foreach(string f in inputs){
   string stem=Path.GetFileNameWithoutExtension(f);string p1=Path.Combine(outDir,stem+"_"+model.primarySuffix+"."+outFormat);string p2=Path.Combine(outDir,stem+"_"+model.secondarySuffix+"."+outFormat);
   if(File.Exists(p1)||File.Exists(p2)){pairs.Add(new SepPair014{input=f,primary=File.Exists(p1)?p1:"",secondary=File.Exists(p2)?p2:"",primaryLabel=model.primaryLabel,secondaryLabel=model.secondaryLabel,display=Path.GetFileName(f)+"  ·  "+model.primaryLabel+" / "+model.secondaryLabel});}
  }
  if(pairs.Count==0){
   sepStatusMessage014="分离进程结束但未找到预期输出文件（"+model.primarySuffix+"/"+model.secondarySuffix+"."+outFormat+"）："+TrimMessage014(logText,300);error=sepStatusMessage014;AppendTaskLog014(task,sepStatusMessage014);FinishTask014(task,"失败",null);if(sepRefresh014!=null)sepRefresh014();save();return;
  }
  sepPairs014.Clear();sepPairs014.AddRange(pairs);sepSelectedPair014=0;sepStatusMessage014="分离完成：生成 "+pairs.Count+" 组结果（"+model.primaryLabel+" / "+model.secondaryLabel+"）→ "+outDir;error="";AppendTaskLog014(task,sepStatusMessage014);FinishTask014(task,"成功",pairs[0].primary,pairs[0].primary);
  UpdateSepPairsUi014();LoadSepPair014(0);save();
  if(sepRefresh014!=null)sepRefresh014();
 }
 F separatePage014(){
  RetireCreatorPlayers014();
  var models=SepModels014();if(!models.Any(x=>x.label==conf.sepModel014))conf.sepModel014=models[0].label;
  if(string.IsNullOrWhiteSpace(conf.sepOutput014))conf.sepOutput014=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"TimbreFacet-Separated");
  string[] formats={"wav","flac","mp3","m4a"};if(Array.IndexOf(formats,conf.sepFormat014??"wav")<0)conf.sepFormat014="wav";
  string[] dtypes={"auto","fp16","fp32"};if(Array.IndexOf(dtypes,conf.sepDtype014??"auto")<0)conf.sepDtype014="auto";

  // Top import card.
  var inputBox=new TextBox{Text=conf.sepInput014??"",MinHeight=30,FontSize=13};AutomationProperties.SetName(inputBox,"分离输入音频");
  var batchBox=new TextBox{Text=conf.sepBatch014??"",MinHeight=30,FontSize=13};AutomationProperties.SetName(batchBox,"分离批量目录");
  var outBox=new TextBox{Text=conf.sepOutput014??"",MinHeight=30,FontSize=13};AutomationProperties.SetName(outBox,"分离输出目录");
  AudioPlayer014 orig=null,prim=null,sec=null;
  try{
   orig=new AudioPlayer014("原声轨");RegisterCreatorPlayer014(orig);sepOrigPlayer014=orig;
   prim=new AudioPlayer014("主输出轨（人声 / 干声 / 主旋律）");RegisterCreatorPlayer014(prim);sepPrimaryPlayer014=prim;
   sec=new AudioPlayer014("辅输出轨（伴奏 / 混响 / 其他）");RegisterCreatorPlayer014(sec);sepSecondaryPlayer014=sec;
   string origFile=!string.IsNullOrWhiteSpace(conf.sepInput014)&&File.Exists(conf.sepInput014)?conf.sepInput014:(!string.IsNullOrWhiteSpace(conf.sepBatch014)&&Directory.Exists(conf.sepBatch014)&&SepAudioFiles014(conf.sepBatch014).Count>0?SepAudioFiles014(conf.sepBatch014)[0]:"");
   if(!string.IsNullOrEmpty(origFile))orig.LoadFile(origFile,0);
   if(sepSelectedPair014>=0&&sepSelectedPair014<sepPairs014.Count)LoadSepPair014(sepSelectedPair014);
  }catch{}
  inputBox.TextChanged+=delegate{if(!sepBusy014){conf.sepInput014=inputBox.Text;save();}};
  batchBox.TextChanged+=delegate{if(!sepBusy014){conf.sepBatch014=batchBox.Text;save();}};
  outBox.TextChanged+=delegate{if(!sepBusy014){conf.sepOutput014=outBox.Text;save();}};
  var chooseInput=btn("选择音频",delegate{
   if(sepBusy014)return;var d=new Microsoft.Win32.OpenFileDialog{Title="选择要分离的音频",Filter="音频文件|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.ogg|所有文件|*.*",CheckFileExists=true};if(d.ShowDialog()!=true)return;
   inputBox.Text=d.FileName;conf.sepInput014=d.FileName;save();if(orig!=null)orig.LoadFile(d.FileName,0);
  },"accent");
  var chooseBatch=btn("选择目录",delegate{
   if(sepBusy014)return;using(var d=new System.Windows.Forms.FolderBrowserDialog{Description="选择分离批量目录（pymss 读取顶层文件）"}){if(d.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;batchBox.Text=d.SelectedPath;conf.sepBatch014=d.SelectedPath;save();var fs=SepAudioFiles014(d.SelectedPath);if(fs.Count>0&&orig!=null)orig.LoadFile(fs[0],0);}
  });
  var clearBatch=btn("清除批量",delegate{if(sepBusy014)return;batchBox.Text="";conf.sepBatch014="";save();});clearBatch.ToolTip="清除批量目录，改用单音频";
  var chooseOutDir=btn("选择输出目录",delegate{if(sepBusy014)return;using(var d=new System.Windows.Forms.FolderBrowserDialog{Description="选择人声分离输出目录",SelectedPath=Directory.Exists(conf.sepOutput014)?conf.sepOutput014:""}){if(d.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;outBox.Text=d.SelectedPath;conf.sepOutput014=d.SelectedPath;save();}});
  var openOut=btn("打开输出目录",delegate{try{string d=conf.sepOutput014;if(!string.IsNullOrWhiteSpace(d)){Directory.CreateDirectory(d);Process.Start("explorer.exe","\""+d+"\"");}}catch(Exception ex){ReportSepStatus014("无法打开目录："+ex.Message);}});
  var topCard=box(stack(title("人声分离 · 导入与输出"),gap(4),
   row("116 * 8 120 8 120",T("单音频"),inputBox,null,chooseInput,null,btn("清除单音频",delegate{if(sepBusy014)return;inputBox.Text="";conf.sepInput014="";save();})),
   gap(4),row("116 * 8 120 8 120",T("批量目录（优先）"),batchBox,null,chooseBatch,null,clearBatch),
   gap(4),row("116 * 8 120 8 120",T("输出目录"),outBox,null,chooseOutDir,null,openOut),
   gap(4),wrapNote("单音频：tools/separate.py 读取 input；填写批量目录时脚本优先处理该目录顶层的全部文件。分离任务不会修改原始音频，结果写入输出目录。")),"card",12);

  // Right: model/format/device/description/resources.
  string currentModel=conf.sepModel014;var info=models.FirstOrDefault(x=>x.label==currentModel)??models[0];
  var descText=T("",13,"sub");descText.TextWrapping=TextWrapping.Wrap;var resText=T("",12,"sub");resText.TextWrapping=TextWrapping.Wrap;
  Action refreshModelInfo=delegate{
   var inf=models.FirstOrDefault(x=>x.label==conf.sepModel014)??models[0];string w=Path.Combine(rootDir,"assets","pymss_weights",inf.weightFile);string size="未找到权重文件："+w;try{if(File.Exists(w))size="实际权重："+Path.GetFileName(w)+" · "+(new FileInfo(w).Length/1048576.0).ToString("0.0")+" MB";}catch{}
   descText.Text="说明："+inf.desc+"\n主轨后缀："+inf.primarySuffix+"（"+inf.primaryLabel+"） · 辅轨后缀："+inf.secondarySuffix+"（"+inf.secondaryLabel+"）";resText.Text=inf.resource+"\n"+size+"\n设备/精度：pymss 自动选择本机 DirectML/CPU；fp16/fp32 由脚本传给实际后端，失败会在任务日志记录真实原因。";
  };
  var modelPick=combo(models.Select(x=>x.label).ToArray(),conf.sepModel014,x=>{if(sepBusy014)return;conf.sepModel014=x;save();refreshModelInfo();});AutomationProperties.SetName(modelPick,"分离模型");
  var formatPick=combo(formats,conf.sepFormat014,x=>{if(sepBusy014)return;conf.sepFormat014=x;save();});AutomationProperties.SetName(formatPick,"分离输出格式");
  var dtypePick=combo(dtypes,conf.sepDtype014,x=>{if(sepBusy014)return;conf.sepDtype014=x;save();});AutomationProperties.SetName(dtypePick,"分离设备精度");
  refreshModelInfo();
  var rightCard=box(stack(title("模型与输出设置"),gap(4),row("96 *",T("分离模型"),modelPick),gap(3),row("96 * 8 86 *",T("格式"),formatPick,null,T("精度"),dtypePick),gap(5),descText,gap(5),resText),"card",12);

  // Middle: actual players with real waveforms and mute/solo/volume.
  var origMute=new CheckBox{Content="静音",FontSize=12,MinHeight=28};var origSolo=new CheckBox{Content="独奏",FontSize=12,MinHeight=28};
  var primMute=new CheckBox{Content="静音",FontSize=12,MinHeight=28};var primSolo=new CheckBox{Content="独奏",FontSize=12,MinHeight=28};
  var secMute=new CheckBox{Content="静音",FontSize=12,MinHeight=28};var secSolo=new CheckBox{Content="独奏",FontSize=12,MinHeight=28};
  Action applyMute=delegate{
   bool os=origSolo.IsChecked==true,ps=primSolo.IsChecked==true,ss=secSolo.IsChecked==true;bool any=os||ps||ss;
   if(orig!=null)orig.Muted=origMute.IsChecked==true||(any&&!os);if(prim!=null)prim.Muted=primMute.IsChecked==true||(any&&!ps);if(sec!=null)sec.Muted=secMute.IsChecked==true||(any&&!ss);
  };
  origMute.Click+=delegate{applyMute();};origSolo.Click+=delegate{applyMute();};primMute.Click+=delegate{applyMute();};primSolo.Click+=delegate{applyMute();};secMute.Click+=delegate{applyMute();};secSolo.Click+=delegate{applyMute();};
  var pairsCombo=new ComboBox{FontSize=13,MinHeight=34};sepPairCombo014=pairsCombo;AutomationProperties.SetName(pairsCombo,"分离结果选择");
  pairsCombo.SelectionChanged+=delegate{if(sepPairRefreshing014)return;if(pairsCombo.SelectedIndex>=0&&pairsCombo.SelectedIndex<sepPairs014.Count)LoadSepPair014(pairsCombo.SelectedIndex);};
  var pairLabel=T("",12,"sub");pairLabel.TextWrapping=TextWrapping.Wrap;
  var midCard=box(stack(title("三轨试听 · 原声 / 主输出 / 辅输出（M 静音 · S 独奏 · 音量在播放器内）"),gap(4),
   row("96 *",T("结果组"),pairsCombo),gap(3),pairLabel,gap(4),
   row("* 8 82 8 82",T("原声轨",13,"ink",true),null,origMute,null,origSolo),orig,gap(3),
   row("* 8 82 8 82",T("主输出轨",13,"ink",true),null,primMute,null,primSolo),prim,gap(3),
   row("* 8 82 8 82",T("辅输出轨",13,"ink",true),null,secMute,null,secSolo),sec,gap(3),
   wrapNote("静音/独奏只影响本页试听；导出与送入推理始终使用所选真实文件。波形和音量来自实际文件样本与 MediaPlayer。")),"card",12);
  UpdateSepPairsUi014();

  // Actions.
  var status=T("",14,"sub");status.TextWrapping=TextWrapping.Wrap;status.TextTrimming=TextTrimming.None;
  var start=btn("开始分离",delegate{StartSeparation014();},"main");
  var cancel=btn("取消分离",delegate{CancelSeparation014();});
  var exportPrimary=btn("分轨导出主轨",delegate{
   string f=sepCurrentPrimary014;if(string.IsNullOrWhiteSpace(f)||!File.Exists(f)){ReportSepStatus014("还没有可导出的主轨，请先运行分离并选择结果");return;}
   var d=new Microsoft.Win32.SaveFileDialog{Title="导出主轨",Filter="音频文件|*"+Path.GetExtension(f)+"|所有文件|*.*",FileName=Path.GetFileName(f),DefaultExt=Path.GetExtension(f)};if(d.ShowDialog()!=true)return;
   try{File.Copy(f,d.FileName,true);ReportSepStatus014("已导出主轨："+d.FileName);}catch(Exception ex){ReportSepStatus014("导出主轨失败："+ex.Message);}
  });
  var exportSecondary=btn("分轨导出辅轨",delegate{
   string f=sepCurrentSecondary014;if(string.IsNullOrWhiteSpace(f)||!File.Exists(f)){ReportSepStatus014("还没有可导出的辅轨，请先运行分离并选择结果");return;}
   var d=new Microsoft.Win32.SaveFileDialog{Title="导出辅轨",Filter="音频文件|*"+Path.GetExtension(f)+"|所有文件|*.*",FileName=Path.GetFileName(f),DefaultExt=Path.GetExtension(f)};if(d.ShowDialog()!=true)return;
   try{File.Copy(f,d.FileName,true);ReportSepStatus014("已导出辅轨："+d.FileName);}catch(Exception ex){ReportSepStatus014("导出辅轨失败："+ex.Message);}
  });
  var exportAll=btn("全部导出",delegate{
   if(sepPairs014.Count==0){ReportSepStatus014("还没有分离结果可导出");return;}
   using(var d=new System.Windows.Forms.FolderBrowserDialog{Description="选择全部导出目录"}){if(d.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;int n=0;try{string outRoot=d.SelectedPath;if(string.Equals(Path.GetFullPath(outRoot).TrimEnd('\\'),Path.GetFullPath(conf.sepOutput014??"").TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)){ReportSepStatus014("全部导出目录不能与分离输出目录相同（避免覆盖结果）");return;}foreach(var p in sepPairs014){foreach(string f in new[]{p.primary,p.secondary}){if(string.IsNullOrEmpty(f)||!File.Exists(f))continue;string target=Path.Combine(outRoot,Path.GetFileName(f));int k=2;while(File.Exists(target))target=Path.Combine(outRoot,Path.GetFileNameWithoutExtension(f)+"_"+(k++)+Path.GetExtension(f));File.Copy(f,target,false);n++;}}ReportSepStatus014("全部导出完成：复制 "+n+" 个文件到 "+outRoot);}catch(Exception ex){ReportSepStatus014("全部导出失败："+ex.Message);}}
  });
  var sendInfer=btn("送入音频变声",delegate{
   string f=sepCurrentPrimary014;if(string.IsNullOrWhiteSpace(f)||!File.Exists(f)){ReportSepStatus014("还没有选定的主轨结果可送入音频变声");return;}
   conf.inferInput=f;conf.inferOutput="";save();error="已送入音频变声页（主轨结果）："+f;go(7);
  },"accent");
  var copyBoth=new CheckBox{Content="副本同时包含辅轨",IsChecked=conf.sepCopySecondary014,FontSize=12,MinHeight=28};copyBoth.Click+=delegate{conf.sepCopySecondary014=copyBoth.IsChecked==true;save();};
  var datasetCopy=btn("复制到训练数据集副本",async delegate{await CopySepSelectedToDatasetCopy014();});
  var cancelCopy=btn("取消复制",CancelDatasetCopy014);
  var copyProgress=new ProgressBar{Minimum=0,Maximum=1,Height=6,Margin=new Thickness(0,4,0,4)};
  AutomationProperties.SetName(copyProgress,"数据集副本复制进度");
  var actionCard=box(stack(status,copyProgress,gap(5),new WrapPanel{Children={start,cancel,exportPrimary,exportSecondary,exportAll,sendInfer,copyBoth,datasetCopy,cancelCopy}},
   gap(4),wrapNote("副本保存在文档 TimbreFacet/0.1.4/DatasetCopies。复制前检查目录边界、链接和空间，校验成功后才创建可用副本。原训练数据集与路径保持不变。")),"card",12);
  var logBox=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=110,MinHeight=70,FontSize=12,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};sepLogBox014=logBox;
  var logCard=box(stack(title("人声分离任务日志（真实进程 stdout/stderr）"),gap(4),logBox),"card",12);

  Action updateUi=delegate{
   if(status!=null){status.Text=(sepBusy014?"运行中 · ":"")+sepStatusMessage014;status.SetResourceReference(TextBlock.ForegroundProperty,sepBusy014?"primary":(sepStatusMessage014.Contains("失败")?"bad":sepStatusMessage014.Contains("开始")?"sub":"sub"));}
   bool copying=datasetCopyCts014!=null;
   cancelCopy.Visibility=copyProgress.Visibility=copying?Visibility.Visible:Visibility.Collapsed;
   cancelCopy.IsEnabled=copying&&!datasetCopyCts014.IsCancellationRequested;
   copyProgress.Value=datasetCopyFraction014;
   start.IsEnabled=!sepBusy014&&!copying;cancel.IsEnabled=sepBusy014&&sepCts014!=null;
   if(pairsCombo!=null){if(sepPairs014.Count==0)pairLabel.Text="尚无分离结果；运行成功后在此选择结果组并三轨试听。";else if(sepSelectedPair014>=0&&sepSelectedPair014<sepPairs014.Count){var p=sepPairs014[sepSelectedPair014];pairLabel.Text="原声："+p.input+"\n主轨："+(string.IsNullOrEmpty(p.primary)?"未生成":p.primary)+"\n辅轨："+(string.IsNullOrEmpty(p.secondary)?"未生成":p.secondary);pairLabel.ToolTip=pairLabel.Text;}}
   if(origMute!=null)origMute.IsEnabled=orig!=null;if(orig!=null&&!string.IsNullOrEmpty(orig.FilePath))origSolo.IsEnabled=true;else if(orig!=null)origSolo.IsEnabled=false;
   chooseInput.IsEnabled=chooseBatch.IsEnabled=clearBatch.IsEnabled=chooseOutDir.IsEnabled=!sepBusy014;modelPick.IsEnabled=formatPick.IsEnabled=dtypePick.IsEnabled=!sepBusy014;inputBox.IsEnabled=batchBox.IsEnabled=outBox.IsEnabled=!sepBusy014;
   exportPrimary.IsEnabled=exportSecondary.IsEnabled=exportAll.IsEnabled=sendInfer.IsEnabled=!sepBusy014;datasetCopy.IsEnabled=copyBoth.IsEnabled=!sepBusy014&&!copying;
  };
  sepRefresh014=updateUi;updateUi();
  return stack(topCard,gap(8),row("* 12 *",midCard,null,rightCard),gap(8),actionCard,gap(8),logCard);
 }
}
