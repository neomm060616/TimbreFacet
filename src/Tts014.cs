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
using System.Windows.Media;
using System.Windows.Automation;
using System.Speech.Synthesis;
using F=System.Windows.FrameworkElement;

// 0.1.4-alpha.6: real SAPI text-to-speech page. Every WAV is produced by
// TimbreFacet.exe --tts (the existing System.Speech.SpeechSynthesizer worker).
// Optional post-processing calls the same native RVC offline engine used by
// the inference page; no AI cloning or invented emotion controls.
class SpeechVoice014 {
 public string key="",display="",lang="",name="";
 public override string ToString(){return display;}
}
partial class MainWindow {
 bool ttsBusy014=false;
 CancellationTokenSource ttsCts014=null;
 Process ttsProcess014=null;
 TaskItem014 ttsTask014=null;
 string ttsStatusMessage014="就绪：选择本机语音、输入文本后生成 WAV";
 AudioPlayer014 ttsPlayer014;
 ListBox ttsHistoryList014;
 TextBox ttsOutputBox014;
 TextBlock ttsCountLabel014,ttsStatusLabel014,ttsSegmentInfo014,ttsRvcOutText014;
 Action ttsRefresh014;

 List<SpeechVoice014> EnumerateSpeechVoices014(out string error){
  error="";var list=new List<SpeechVoice014>();
  try{
   using(var s=new SpeechSynthesizer()){
    foreach(var v in s.GetInstalledVoices()){
     if(!v.Enabled)continue;var i=v.VoiceInfo;if(i==null)continue;string lang=i.Culture==null?"":i.Culture.Name;
     string langName=lang.StartsWith("zh",StringComparison.OrdinalIgnoreCase)?"中文":lang.StartsWith("en",StringComparison.OrdinalIgnoreCase)?"English":lang;
     list.Add(new SpeechVoice014{key=lang+" "+i.Name,display=langName+" · "+i.Name,lang=lang,name=i.Name});
    }
   }
  }catch(Exception ex){error=ex.Message;}
  return list;
 }
 static List<string> SplitTtsText014(string text,string mode){
  var list=new List<string>();if(string.IsNullOrWhiteSpace(text))return list;
  if(mode=="lines"){
   foreach(string line in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n')){string t=line.Trim();if(t.Length>0)list.Add(t);}
  }else if(mode=="punctuation"){
   var sb=new StringBuilder();string marks="。！？!?；;，,";
   foreach(char c in text){
    if(c=='\r')continue;
    if(c=='\n'){string t=sb.ToString().Trim();if(t.Length>0)list.Add(t);sb.Length=0;continue;}
    sb.Append(c);
    if(marks.IndexOf(c)>=0){string t=sb.ToString().Trim();if(t.Length>0)list.Add(t);sb.Length=0;}
   }
   string rest=sb.ToString().Trim();if(rest.Length>0)list.Add(rest);
  }else{
   string t=text.Trim();if(t.Length>0)list.Add(t);
  }
  return list;
 }
 static string TrimMessage014(string text,int max){text=(text??"").Trim();if(text.Length>max)text=text.Substring(text.Length-max);return text;}
 // TXT import: UTF-16 BOM, UTF-8 (strict) then the system ANSI code page (GBK on zh-CN).
 static string ReadTextAuto014(string path){
  byte[] b=File.ReadAllBytes(path);
  if(b.Length>=3&&b[0]==0xEF&&b[1]==0xBB&&b[2]==0xBF)return Encoding.UTF8.GetString(b,3,b.Length-3);
  if(b.Length>=2&&b[0]==0xFF&&b[1]==0xFE)return Encoding.Unicode.GetString(b,2,b.Length-2);
  if(b.Length>=2&&b[0]==0xFE&&b[1]==0xFF)return Encoding.BigEndianUnicode.GetString(b,2,b.Length-2);
  try{return new UTF8Encoding(false,true).GetString(b);}catch{return Encoding.Default.GetString(b);}
 }
 void UpdateTtsHistoryUi014(){
  if(ttsHistoryList014==null)return;var list=(conf.ttsHistory014??new List<string>()).Where(x=>!string.IsNullOrEmpty(x)).Take(20).ToList();ttsHistoryList014.ItemsSource=null;ttsHistoryList014.ItemsSource=list;
 }
 string TtsRvcOutput014(){
  string output=conf.ttsOutput014??"";if(string.IsNullOrWhiteSpace(output))return "";
  string dir=Path.GetDirectoryName(output),name=Path.GetFileNameWithoutExtension(output);if(string.IsNullOrEmpty(dir))return output+"_rvc.wav";return Path.Combine(dir,name+"_rvc.wav");
 }
 void ReportTtsStatus014(string message){
  ttsStatusMessage014=message??"";
  try{if(Dispatcher.CheckAccess()){if(ttsRefresh014!=null)ttsRefresh014();}else Dispatcher.BeginInvoke(new Action(delegate{if(ttsRefresh014!=null)ttsRefresh014();}));}catch{}
 }
 void CancelTtsOperation014(){
  try{if(ttsCts014!=null)ttsCts014.Cancel();}catch{}
  try{if(ttsProcess014!=null&&!ttsProcess014.HasExited)ttsProcess014.Kill();}catch{}
 }
 string RunSpeechWorker014(string text,string voice,int rate,int pitch,int volume,string output,CancellationToken token){
  token.ThrowIfCancellationRequested();
  if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("合成文本为空");
  string dir=Path.GetDirectoryName(Path.GetFullPath(output));if(!Directory.Exists(dir))Directory.CreateDirectory(dir);
  var data=new Dictionary<string,string>{{"voice",voice},{"text",text},{"rate",rate.ToString()},{"pitch",pitch.ToString()},{"volume",volume.ToString()},{"output",output}};
  string bytesText=json.Serialize(data);
  var psi=new ProcessStartInfo(Path.Combine(rootDir,"TimbreFacet.exe"),"--tts"){WorkingDirectory=rootDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  var proc=new Process{StartInfo=psi};ttsProcess014=proc;
  try{
   proc.Start();using(var job=bindOffline084(proc)){
    var so=proc.StandardOutput.ReadToEndAsync();var se=proc.StandardError.ReadToEndAsync();
    byte[] bytes=Encoding.UTF8.GetBytes(bytesText);proc.StandardInput.BaseStream.Write(bytes,0,bytes.Length);proc.StandardInput.Close();
    while(!proc.WaitForExit(100)){
     if(token.IsCancellationRequested){try{if(!proc.HasExited)proc.Kill();}catch{}throw new OperationCanceledException(token);}
    }
    string stdout="",stderr="";try{stdout=so.Result;}catch{}try{stderr=se.Result;}catch{}
    if(token.IsCancellationRequested)throw new OperationCanceledException(token);
    if(proc.ExitCode!=0)throw new InvalidDataException("SAPI 合成失败（退出码 "+proc.ExitCode+"）："+TrimMessage014((stdout+" "+stderr).Trim(),600));
    if(!File.Exists(output))throw new InvalidDataException("SAPI 未生成输出 WAV："+TrimMessage014(stdout,300));
    var wav=WavInfo014.Load(output);if(wav.IsSilent)throw new InvalidDataException("SAPI 生成了静音 WAV，请检查系统语音包/音频设备");
    return stdout.Trim();
   }
  }finally{
   if(ReferenceEquals(ttsProcess014,proc))ttsProcess014=null;
   try{proc.Dispose();}catch{}
  }
 }
 static void MergeWavs014(List<string> parts,string output){
  if(parts==null||parts.Count==0)throw new InvalidDataException("没有可合并的分段 WAV");
  var infos=parts.Select(WavInfo014.Load).ToList();var first=infos[0];
  for(int i=1;i<infos.Count;i++){var b=infos[i];if(b.sampleRate!=first.sampleRate||b.channels!=first.channels||b.bitsPerSample!=first.bitsPerSample||b.formatTag!=first.formatTag||b.blockAlign!=first.blockAlign)throw new InvalidDataException("分段 WAV 格式不一致，无法合并");}
  string tmp=output+".tmp-"+Guid.NewGuid().ToString("N");string dir=Path.GetDirectoryName(output);if(!Directory.Exists(dir))Directory.CreateDirectory(dir);
  try{
   using(var fs=new FileStream(tmp,FileMode.Create,FileAccess.Write))
   using(var bw=new BinaryWriter(fs)){
    byte[] fmt=first.fmtChunk??new byte[16];long dataLen=infos.Sum(x=>x.dataSize);byte[] padFmt=new byte[(fmt.Length&1)];
    long riffLen=4+(8+fmt.Length+padFmt.Length)+(8+dataLen+(dataLen&1));
    bw.Write(Encoding.ASCII.GetBytes("RIFF"));bw.Write((uint)riffLen);bw.Write(Encoding.ASCII.GetBytes("WAVE"));
    bw.Write(Encoding.ASCII.GetBytes("fmt "));bw.Write((uint)fmt.Length);bw.Write(fmt);if(padFmt.Length>0)bw.Write(padFmt);
    bw.Write(Encoding.ASCII.GetBytes("data"));bw.Write((uint)dataLen);
    byte[] buf=new byte[131072];
    foreach(var info in infos){
     using(var src=new FileStream(info.path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
      src.Position=info.dataOffset;long left=info.dataSize;while(left>0){int want=(int)Math.Min(buf.Length,left);int n=src.Read(buf,0,want);if(n<=0)throw new EndOfStreamException("分段 WAV 数据不完整");bw.Write(buf,0,n);left-=n;}
     }
    }
    if((dataLen&1)!=0)bw.Write((byte)0);
   }
   if(File.Exists(output))File.Delete(output);File.Move(tmp,output);
  }catch{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}throw;}
 }
 string SynthesizeTtsCore014(string text,string voice,int rate,int pitch,int volume,string mode,string output,bool keepSegments,CancellationToken token,Action<string> report){
  var segments=SplitTtsText014(text,mode);if(segments.Count==0)throw new InvalidDataException("请输入要合成的文本");
  if(segments.Count>400)throw new InvalidDataException("分段超过 400 段，请缩短文本或改用整段/按行");
  var sw=Stopwatch.StartNew();string temp=Path.Combine(Path.GetTempPath(),"TimbreFacet-TTS-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
  try{
   var files=new List<string>();
   for(int i=0;i<segments.Count;i++){
    token.ThrowIfCancellationRequested();
    string finalSeg=segments.Count==1?output:Path.Combine(temp,"seg_"+i.ToString("000")+".wav");
    report("正在合成第 "+(i+1)+"/"+segments.Count+" 段…");
    RunSpeechWorker014(segments[i],voice,rate,pitch,volume,finalSeg,token);
    files.Add(finalSeg);
   }
   if(segments.Count>1){
    report("正在合并 "+segments.Count+" 段 WAV…");MergeWavs014(files,output);
    if(keepSegments){string baseName=Path.GetFileNameWithoutExtension(output);string dir=Path.GetDirectoryName(output);for(int i=0;i<files.Count;i++){string dest=Path.Combine(dir,baseName+"_seg"+(i+1).ToString("000")+".wav");File.Copy(files[i],dest,true);}}
   }else if(keepSegments){/* 整段只有一段时输出本身即为分段结果 */}
   sw.Stop();
   return "完成 · "+segments.Count+" 段 · "+text.Length+" 字符 · "+sw.Elapsed.TotalSeconds.ToString("0.00")+" s · 输出 "+output;
  }finally{try{if(Directory.Exists(temp))Directory.Delete(temp,true);}catch{}}
 }
 async void StartTtsGeneration014(){
  if(ttsBusy014)return;
  string block=TaskBlockingReason014(false,"TTS 合成");if(block!=""){error=block;render();return;}
  string voice=conf.ttsVoice014;if(string.IsNullOrWhiteSpace(voice)){ttsStatusMessage014="请选择本机语音";if(ttsRefresh014!=null)ttsRefresh014();error=ttsStatusMessage014;render();return;}
  string text=conf.ttsText014??"";if(string.IsNullOrWhiteSpace(text)){ttsStatusMessage014="请输入要合成的文本";if(ttsRefresh014!=null)ttsRefresh014();error=ttsStatusMessage014;render();return;}
  string output=conf.ttsOutput014;if(string.IsNullOrWhiteSpace(output)){ttsStatusMessage014="请选择输出 WAV 路径";error=ttsStatusMessage014;if(ttsRefresh014!=null)ttsRefresh014();return;}
  if(!output.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))output+=".wav";
  try{output=Path.GetFullPath(output);string dir=Path.GetDirectoryName(output);if(!Directory.Exists(dir))Directory.CreateDirectory(dir);if(!localFolder(dir))throw new InvalidDataException("输出目录不是本地目录");}catch(Exception ex){ttsStatusMessage014="输出路径无效："+ex.Message;if(ttsRefresh014!=null)ttsRefresh014();return;}
  conf.ttsOutput014=output;int rate=Math.Max(-10,Math.Min(10,conf.ttsRate014)),pitch=Math.Max(-10,Math.Min(10,conf.ttsPitch014)),vol=Math.Max(0,Math.Min(100,conf.ttsVolume014));string mode=conf.ttsMode014??"single";bool keep=conf.ttsKeepSegments014;
  int segCount=SplitTtsText014(text,mode).Count;
  ttsBusy014=true;ttsStatusMessage014="准备 SAPI 合成…";error="";ttsCts014=new CancellationTokenSource();var cts=ttsCts014;
  var task=BeginTask014("TTS 合成 · "+segCount+" 段","TTS",false,()=>CancelTtsOperation014(),()=>StartTtsGeneration014(),"语音 "+voice+"\n文本 "+text.Length+" 字符\n分段 "+segCount+" 段\n输出 "+output+"\n保留分段 "+(keep?"是":"否"));
  ttsTask014=task;MarkTaskRunning014(task);
  if(ttsRefresh014!=null)ttsRefresh014();
  try{
   Action<string> report=delegate(string msg){AppendTaskLog014(task,msg);ReportTtsStatus014(msg);};
   string detail=await Task.Run(new Func<string>(()=>SynthesizeTtsCore014(text,voice,rate,pitch,vol,mode,output,keep,cts.Token,report)));
   if(ReferenceEquals(ttsCts014,cts)){try{cts.Dispose();}catch{}ttsCts014=null;}
   ttsBusy014=false;conf.ttsLastOutput014=output;
   if(conf.ttsHistory014==null)conf.ttsHistory014=new List<string>();conf.ttsHistory014.Remove(output);conf.ttsHistory014.Insert(0,output);if(conf.ttsHistory014.Count>20)conf.ttsHistory014.RemoveRange(20,conf.ttsHistory014.Count-20);
   ttsStatusMessage014=detail;AppendTaskLog014(task,detail);FinishTask014(task,"成功",output);
   if(ttsOutputBox014!=null)ttsOutputBox014.Text=output;
   if(ttsPlayer014!=null)ttsPlayer014.LoadFile(output,0);
   UpdateTtsHistoryUi014();if(ttsRefresh014!=null)ttsRefresh014();
   save();
  }catch(OperationCanceledException){
   if(ReferenceEquals(ttsCts014,cts)){try{cts.Dispose();}catch{}ttsCts014=null;}
   ttsBusy014=false;ttsStatusMessage014="已取消 TTS 合成";error=ttsStatusMessage014;AppendTaskLog014(task,ttsStatusMessage014);FinishTask014(task,"已取消",null);if(ttsRefresh014!=null)ttsRefresh014();save();
  }catch(Exception ex){
   if(ReferenceEquals(ttsCts014,cts)){try{cts.Dispose();}catch{}ttsCts014=null;}
   ttsBusy014=false;ttsStatusMessage014="TTS 合成失败："+(ex.Message??"未知错误");error=ttsStatusMessage014;AppendTaskLog014(task,ttsStatusMessage014);FinishTask014(task,"失败",null);if(ttsRefresh014!=null)ttsRefresh014();save();
  }finally{try{if(ReferenceEquals(ttsTask014,task))ttsTask014=null;}catch{}}
 }
 async void StartTtsRvc014(){
  if(ttsBusy014)return;
  string block=TaskBlockingReason014(true,"TTS → RVC");if(block!=""){error=block;render();return;}
  string voice=conf.ttsVoice014;string text=conf.ttsText014??"";
  if(string.IsNullOrWhiteSpace(voice)||string.IsNullOrWhiteSpace(text)){ttsStatusMessage014="请选择语音并输入文本";if(ttsRefresh014!=null)ttsRefresh014();return;}
  string modelName=conf.ttsRvcModel014;string model=Path.Combine(modelsRoot,modelName??"");
  if(string.IsNullOrWhiteSpace(modelName)||!Directory.Exists(model)||missing(model,rvcModels)!=""){ttsStatusMessage014="请选择完整的 RVC 音色库模型（含 voice.onnx 与 content.onnx）";error=ttsStatusMessage014;if(ttsRefresh014!=null)ttsRefresh014();return;}
  var sp=speakers(model);int sid=conf.ttsRvcSpeaker014;if(sid<0||sid>=sp.speakerCount){ttsStatusMessage014="请选择有效的 Speaker（当前模型 "+sp.speakerCount+" 个）";error=ttsStatusMessage014;if(ttsRefresh014!=null)ttsRefresh014();return;}
  string output=conf.ttsOutput014;if(string.IsNullOrWhiteSpace(output)||!output.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)){ttsStatusMessage014="请先设置以 .wav 结尾的输出文件";if(ttsRefresh014!=null)ttsRefresh014();return;}
  string rvcOut=TtsRvcOutput014();string dir=Path.GetDirectoryName(Path.GetFullPath(output));try{if(!Directory.Exists(dir))Directory.CreateDirectory(dir);if(!localFolder(dir))throw new InvalidDataException("输出目录不是本地目录");}catch(Exception ex){ttsStatusMessage014="输出路径无效："+ex.Message;if(ttsRefresh014!=null)ttsRefresh014();return;}
  Mix baseMix=PrepareInferenceMix014(model,sid,InferActiveMix014());int resample=conf.inferResample;int rate=Math.Max(-10,Math.Min(10,conf.ttsRate014)),pitch=Math.Max(-10,Math.Min(10,conf.ttsPitch014)),vol=Math.Max(0,Math.Min(100,conf.ttsVolume014));
  ttsBusy014=true;ttsStatusMessage014="准备 TTS → RVC…";error="";ttsCts014=new CancellationTokenSource();var cts=ttsCts014;
  var task=BeginTask014("TTS → RVC · "+Path.GetFileName(output),"TTS→RVC",true,()=>CancelTtsOperation014(),()=>StartTtsRvc014(),"语音 "+voice+"\n文本 "+text.Length+" 字符\n音色库模型 "+model+"\nSpeaker "+sid+"\nSAPI 中间 WAV + RVC 原生结果 "+rvcOut+"\n参数模式 "+(conf.inferShareParams014?"共享实时参数":"独立离线副本"));
  ttsTask014=task;MarkTaskRunning014(task);if(ttsRefresh014!=null)ttsRefresh014();
  string sapiTemp=Path.Combine(dir,".sapi_"+Guid.NewGuid().ToString("N")+".wav");
  try{
   Action<string> report=delegate(string msg){AppendTaskLog014(task,msg);ReportTtsStatus014(msg);};
   string detail=await Task.Run(new Func<string>(delegate{
    report("步骤 1/2：SAPI 合成语音…");
    RunSpeechWorker014(text,voice,rate,pitch,vol,sapiTemp,cts.Token);
    cts.Token.ThrowIfCancellationRequested();
    report("步骤 2/2：RVC 原生离线推理（Speaker "+sid+"）…");
    string rvcDetail=runInferenceCore084(model,sapiTemp,rvcOut,baseMix,resample,cts.Token);
    return "SAPI 已合成中间语音；RVC "+rvcDetail;
   }));
   if(ReferenceEquals(ttsCts014,cts)){try{cts.Dispose();}catch{}ttsCts014=null;}
   ttsBusy014=false;conf.ttsLastOutput014=rvcOut;
   if(conf.ttsHistory014==null)conf.ttsHistory014=new List<string>();conf.ttsHistory014.Remove(rvcOut);conf.ttsHistory014.Insert(0,rvcOut);if(conf.ttsHistory014.Count>20)conf.ttsHistory014.RemoveRange(20,conf.ttsHistory014.Count-20);
   ttsStatusMessage014="TTS→RVC 完成："+detail;AppendTaskLog014(task,ttsStatusMessage014);FinishTask014(task,"成功",rvcOut);
   if(ttsPlayer014!=null)ttsPlayer014.LoadFile(rvcOut,0);
   UpdateTtsHistoryUi014();if(ttsRefresh014!=null)ttsRefresh014();save();
  }catch(OperationCanceledException){
   if(ReferenceEquals(ttsCts014,cts)){try{cts.Dispose();}catch{}ttsCts014=null;}
   ttsBusy014=false;ttsStatusMessage014="已取消 TTS → RVC 工作流";error=ttsStatusMessage014;AppendTaskLog014(task,ttsStatusMessage014);FinishTask014(task,"已取消",null);if(ttsRefresh014!=null)ttsRefresh014();save();
  }catch(Exception ex){
   if(ReferenceEquals(ttsCts014,cts)){try{cts.Dispose();}catch{}ttsCts014=null;}
   ttsBusy014=false;ttsStatusMessage014="TTS → RVC 失败："+(ex.Message??"未知错误");error=ttsStatusMessage014;AppendTaskLog014(task,ttsStatusMessage014);FinishTask014(task,"失败",null);if(ttsRefresh014!=null)ttsRefresh014();save();
  }finally{
   try{if(File.Exists(sapiTemp))File.Delete(sapiTemp);}catch{}
   if(ReferenceEquals(ttsTask014,task))ttsTask014=null;
  }
 }
 F ttsPage014(){
  RetireCreatorPlayers014();
  string voiceError;var voices=EnumerateSpeechVoices014(out voiceError);
  if(conf.ttsHistory014==null)conf.ttsHistory014=new List<string>();
  if(string.IsNullOrWhiteSpace(conf.ttsOutput014))conf.ttsOutput014=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"TimbreFacet-TTS","speech-"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".wav");
  if(voices.Count==0){
   ttsStatusMessage014="未检测到可用的 Windows SAPI 语音"+(string.IsNullOrEmpty(voiceError)?"":"："+voiceError);
   return box(stack(title("文本转语音（Windows SAPI）"),gap(),wrapNote("未检测到可用的系统语音。请安装 Windows 语音包（中文/English）后重新检测；当前无法进行真实 SAPI 合成。","bad"),gap(),btn("重新检测",delegate{ttsRefresh014=null;toolPages014.Remove(9);render();})),"card",14);
  }
  if(string.IsNullOrWhiteSpace(conf.ttsVoice014)||!voices.Any(v=>v.key==conf.ttsVoice014))conf.ttsVoice014=voices[0].key;
  if(conf.ttsRate014<-10)conf.ttsRate014=-10;if(conf.ttsRate014>10)conf.ttsRate014=10;if(conf.ttsPitch014<-10)conf.ttsPitch014=-10;if(conf.ttsPitch014>10)conf.ttsPitch014=10;if(conf.ttsVolume014<0)conf.ttsVolume014=0;if(conf.ttsVolume014>100)conf.ttsVolume014=100;
  string voiceError2;var voicesLive=EnumerateSpeechVoices014(out voiceError2);

  // Left: language filter + voice list.
  var filter=(ComboBox)combo(new[]{"全部语言","中文","English"}, "全部语言", delegate(string s){});
  var voiceList=new ListBox{MinHeight=260,MaxHeight=320,FontSize=13};
  System.Windows.Automation.AutomationProperties.SetName(voiceList,"TTS 语音列表");
  var voiceInfo=T("",12,"sub");voiceInfo.TextWrapping=TextWrapping.Wrap;
  Action applyFilter=null;
  Action refreshVoices=delegate{
   string f=Convert.ToString(filter.SelectedItem)??"全部语言";
   var shown=voicesLive.Where(v=>f=="全部语言"||(f=="中文"?v.lang.StartsWith("zh",StringComparison.OrdinalIgnoreCase):v.lang.StartsWith("en",StringComparison.OrdinalIgnoreCase))).ToList();
   voiceList.ItemsSource=null;voiceList.ItemsSource=shown;
   var sel=shown.FirstOrDefault(v=>v.key==conf.ttsVoice014);if(sel==null&&shown.Count>0){sel=shown[0];conf.ttsVoice014=sel.key;save();}
   voiceList.SelectedItem=sel;voiceInfo.Text="检测到 "+voicesLive.Count+" 个已启用语音；当前语言筛选显示 "+shown.Count+" 个。列表来自 System.Speech 真实已安装语音。";
  };
  filter.SelectionChanged+=delegate{if(filter.SelectedItem!=null)refreshVoices();};
  voiceList.SelectionChanged+=delegate{var v=voiceList.SelectedItem as SpeechVoice014;if(v!=null){conf.ttsVoice014=v.key;save();}};
  AutomationProperties.SetName(filter,"TTS 语言筛选");
  var leftCard=box(stack(title("本机语音与语言"),gap(5),filter,gap(4),voiceList,gap(4),voiceInfo,gap(5),btn("重新检测系统语音",delegate{ttsRefresh014=null;toolPages014.Remove(9);render();})),"card",12);

  // Middle: multi-line text editor.
  var textBox=new TextBox{Text=conf.ttsText014??"",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=300,MaxHeight=380,FontSize=15,VerticalContentAlignment=VerticalAlignment.Top};
  System.Windows.Automation.AutomationProperties.SetName(textBox,"TTS 合成文本");
  var count=T("",12,"sub");ttsCountLabel014=count;
  Action updateCount=delegate{int lines=(textBox.Text??"").Replace("\r\n","\n").Replace('\r','\n').Split('\n').Length;count.Text=(textBox.Text??"").Length+" 字符  ·  "+lines+" 行";};
  Action updateSeg=null;
  textBox.TextChanged+=delegate{conf.ttsText014=textBox.Text;updateCount();if(updateSeg!=null)updateSeg();save();};
  AutomationProperties.SetName(textBox,"TTS 合成文本");
  var importTxt=btn("导入 TXT",delegate{
   var d=new Microsoft.Win32.OpenFileDialog{Title="导入文本文件",Filter="文本文件|*.txt;*.md;*.csv|所有文件|*.*",CheckFileExists=true};
   if(d.ShowDialog()!=true)return;
   try{textBox.Text=ReadTextAuto014(d.FileName);ttsStatusMessage014="已导入文本："+Path.GetFileName(d.FileName);if(ttsRefresh014!=null)ttsRefresh014();}catch(Exception ex){ttsStatusMessage014="TXT 导入失败："+ex.Message;if(ttsRefresh014!=null)ttsRefresh014();}
  });
  var clear=btn("清空",delegate{textBox.Text="";textBox.Focus();});
  var middleCard=box(stack(title("合成文本"),gap(5),textBox,gap(4),row("* 8 96 8 78 8 *",count,null,importTxt,null,clear),gap(4),wrapNote("TXT 导入自动识别 UTF-8/UTF-16 BOM，非法 UTF-8 时按系统 ANSI 编码（中文 Windows 为 GBK）读取；文本只保存在本机偏好配置中，不会上传。")),"card",12);

  // Right: SAPI settings + output + segmentation mode.
  Func<string,int,double,double,string,Action<int>,F> ttsControl=delegate(string caption,int value,double min,double max,string unit,Action<int> write){
   var s=new Slider{Minimum=min,Maximum=max,Value=value,SmallChange=1,LargeChange=5,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center};
   System.Windows.Automation.AutomationProperties.SetName(s,caption);
   var shown=T(value.ToString(),14,"ink",true);shown.TextAlignment=TextAlignment.Center;shown.HorizontalAlignment=HorizontalAlignment.Stretch;
   s.ValueChanged+=delegate{int v=(int)Math.Round(s.Value);shown.Text=v.ToString();write(v);};
   return row("54 * 5 44 4 26",T(caption,14),s,null,shown,null,T(unit,12,"sub"));
  };
  var rateDial=ttsControl("语速",conf.ttsRate014,-10,10,"",delegate(int x){conf.ttsRate014=Math.Max(-10,Math.Min(10,x));save();});
  var pitchDial=ttsControl("音高",conf.ttsPitch014,-10,10,"半音",delegate(int x){conf.ttsPitch014=Math.Max(-10,Math.Min(10,x));save();});
  var volDial=ttsControl("音量",conf.ttsVolume014,0,100,"%",delegate(int x){conf.ttsVolume014=Math.Max(0,Math.Min(100,x));save();});
  var outputBox=new TextBox{Text=conf.ttsOutput014??"",MinHeight=30,FontSize=13};System.Windows.Automation.AutomationProperties.SetName(outputBox,"TTS 输出文件");ttsOutputBox014=outputBox;
  outputBox.TextChanged+=delegate{conf.ttsOutput014=outputBox.Text;save();if(ttsRvcOutText014!=null)ttsRvcOutText014.Text="RVC 结果路径："+TtsRvcOutput014();};
  var chooseOut=btn("选择输出位置",delegate{
   var d=new Microsoft.Win32.SaveFileDialog{Title="选择 TTS 输出 WAV",Filter="WAV 音频|*.wav",DefaultExt=".wav",FileName=Path.GetFileName(conf.ttsOutput014??"speech.wav")};
   if(d.ShowDialog()!=true)return;outputBox.Text=d.FileName.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)?d.FileName:d.FileName+".wav";
  });
  var modeItems=new[]{"整段合成","按行分段","按标点分段"};int modeIdx=conf.ttsMode014=="lines"?1:conf.ttsMode014=="punctuation"?2:0;
  var segInfo=T("",12,"sub");segInfo.TextWrapping=TextWrapping.Wrap;ttsSegmentInfo014=segInfo;
  updateSeg=delegate{string m=conf.ttsMode014??"single";int n=SplitTtsText014(conf.ttsText014??"",m).Count;segInfo.Text="分段模式："+modeItems[modeIdx]+" · 当前文本将分为 "+n+" 段（最多 400 段）；分段逐段调用真实 SAPI 后合并为一个 WAV。";};
  var modePick=combo(modeItems,modeItems[modeIdx],s=>{int idx=Array.IndexOf(modeItems,s);modeIdx=idx<0?0:idx;conf.ttsMode014=idx==1?"lines":idx==2?"punctuation":"single";save();updateSeg();});System.Windows.Automation.AutomationProperties.SetName(modePick,"TTS 分段模式");
  var keepBox=new CheckBox{Content="保留分段 WAV（按段导出）",IsChecked=conf.ttsKeepSegments014,MinHeight=28,FontSize=13};keepBox.Click+=delegate{conf.ttsKeepSegments014=keepBox.IsChecked==true;save();};
  var rightCard=box(stack(title("合成参数与输出"),gap(3),rateDial,gap(2),pitchDial,gap(2),volDial,gap(5),T("输出 WAV 文件",13,"sub"),gap(2),row("* 8 112",outputBox,null,chooseOut),gap(3),T("分段方式",13,"sub"),gap(2),modePick,gap(3),keepBox,gap(3),segInfo,gap(3),wrapNote("语速：SAPI Rate -10…10；音高：SSML prosody ±10 半音；音量：0…100。合成均由本机 System.Speech 完成。")),"card",12);

  // Render options must be built before adding the shared row because the grid consumes live controls.

  // Player/result + history + optional RVC workflow.
  AudioPlayer014 player=null;
  try{player=new AudioPlayer014("TTS 结果播放器");RegisterCreatorPlayer014(player);ttsPlayer014=player;if(!string.IsNullOrWhiteSpace(conf.ttsLastOutput014)&&File.Exists(conf.ttsLastOutput014))player.LoadFile(conf.ttsLastOutput014,0);}catch{}
  var status=T("",14,"sub");status.TextWrapping=TextWrapping.Wrap;status.TextTrimming=TextTrimming.None;ttsStatusLabel014=status;
  var start=btn("生成 WAV",delegate{StartTtsGeneration014();},"main");
  var cancel=btn("取消生成",delegate{CancelTtsOperation014();});
  var sendInfer=btn("送入音频变声",delegate{
   string f=conf.ttsLastOutput014;if(string.IsNullOrWhiteSpace(f)||!File.Exists(f)){ttsStatusMessage014="还没有可发送的 TTS 结果";if(ttsRefresh014!=null)ttsRefresh014();return;}
   conf.inferInput=f;conf.inferOutput="";save();error="已送入音频变声页（独立/共享参数模式保持当前设置）";go(7);
  },"accent");
  var export=btn("导出结果",delegate{
   string f=conf.ttsLastOutput014;if(string.IsNullOrWhiteSpace(f)||!File.Exists(f)){ttsStatusMessage014="还没有可导出的结果 WAV";if(ttsRefresh014!=null)ttsRefresh014();return;}
   var d=new Microsoft.Win32.SaveFileDialog{Title="导出 TTS 结果",Filter="WAV 音频|*.wav",DefaultExt=".wav",FileName=Path.GetFileName(f)};if(d.ShowDialog()!=true)return;
   string target=d.FileName.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)?d.FileName:d.FileName+".wav";try{File.Copy(f,target,true);ttsStatusMessage014="已导出 WAV："+target;}catch(Exception ex){ttsStatusMessage014="导出失败："+ex.Message;}if(ttsRefresh014!=null)ttsRefresh014();
  });
  var openOut=btn("打开输出目录",delegate{try{string d=Path.GetDirectoryName(conf.ttsLastOutput014??conf.ttsOutput014??"");if(!string.IsNullOrEmpty(d)&&Directory.Exists(d))Process.Start("explorer.exe","\""+d+"\"");else {ttsStatusMessage014="输出目录尚未生成";if(ttsRefresh014!=null)ttsRefresh014();}}catch(Exception ex){ttsStatusMessage014=ex.Message;if(ttsRefresh014!=null)ttsRefresh014();}});
  var actionCard=box(stack(status,gap(5),new WrapPanel{Children={start,cancel,sendInfer,export,openOut}}),"card",12);

  var historyList=new ListBox{MinHeight=70,MaxHeight=110,FontSize=12};System.Windows.Automation.AutomationProperties.SetName(historyList,"TTS 历史结果");ttsHistoryList014=historyList;
  historyList.SelectionChanged+=delegate{var f=historyList.SelectedItem as string;if(string.IsNullOrWhiteSpace(f)||!File.Exists(f))return;conf.ttsLastOutput014=f;save();if(player!=null)player.LoadFile(f,0);if(outputBox!=null)outputBox.Text=f;ttsStatusMessage014="已载入历史结果："+f;if(ttsRefresh014!=null)ttsRefresh014();};
  var historyCard=box(stack(title("历史结果（本机路径；点击即试听）"),gap(4),historyList,gap(3),wrapNote("最近 20 条结果路径保存在本机偏好配置。导出会复制文件，不删除历史。")),"card",12);

  // Optional real workflow: SAPI WAV -> existing native RVC offline inference.
  var rvcModels=sharedModelNames().ToList();if(!string.IsNullOrEmpty(conf.ttsRvcModel014)&&!rvcModels.Contains(conf.ttsRvcModel014))conf.ttsRvcModel014="";
  if(string.IsNullOrEmpty(conf.ttsRvcModel014)&&rvcModels.Count>0)conf.ttsRvcModel014=rvcModels[0];
  var modelPick=new ComboBox{FontSize=13,MinHeight=34};AutomationProperties.SetName(modelPick,"TTS RVC 模型");
  var speakerPick=new ComboBox{FontSize=13,MinHeight=34};AutomationProperties.SetName(speakerPick,"TTS RVC Speaker");
  var rvcOutText=T("",12,"sub");rvcOutText.TextWrapping=TextWrapping.Wrap;rvcOutText.ToolTip=rvcOutText.Text;ttsRvcOutText014=rvcOutText;
  var rvcSummary=T("",12,"sub");rvcSummary.TextWrapping=TextWrapping.Wrap;
  Action refreshSpeakers=null;
  Action refreshRvcOut=delegate{string o=TtsRvcOutput014();rvcOutText.Text="RVC 结果路径："+(string.IsNullOrEmpty(o)?"（待设置输出文件）":o);rvcOutText.ToolTip=rvcOutText.Text;};
  refreshSpeakers=delegate{
   var list=new List<string>();string dir=Path.Combine(modelsRoot,conf.ttsRvcModel014??"");
   if(!string.IsNullOrWhiteSpace(conf.ttsRvcModel014)&&Directory.Exists(dir)){var sp=speakers(dir);conf.ttsRvcSpeaker014=Math.Max(0,Math.Min(sp.speakerCount-1,conf.ttsRvcSpeaker014));var names=new Dictionary<int,string>();foreach(var si in sp.speakerInfo??new SpName[0])if(si!=null)names[si.id]=si.name??"";for(int i=0;i<sp.speakerCount;i++){string nm;list.Add(i+(names.TryGetValue(i,out nm)&&!string.IsNullOrEmpty(nm)?" · "+nm:""));}}
   speakerPick.ItemsSource=null;speakerPick.ItemsSource=list;if(list.Count>0)speakerPick.SelectedIndex=conf.ttsRvcSpeaker014;speakerPick.IsEnabled=list.Count>0&&!ttsBusy014;
   rvcSummary.Text=rvcModels.Count==0?"未找到完整音色库模型（models/rvc 下需要同时含 voice.onnx 与 content.onnx）。可先到「音色库」导入模型。":list.Count>0?"已选模型："+conf.ttsRvcModel014+" · Speaker "+conf.ttsRvcSpeaker014+"（"+list.Count+" 个）。":"当前模型没有可用 Speaker。";
  };
  if(rvcModels.Count==0){modelPick.ItemsSource=new[]{"未找到完整音色库模型"};modelPick.SelectedIndex=0;modelPick.IsEnabled=false;}
  else{modelPick.ItemsSource=rvcModels;modelPick.SelectedItem=rvcModels.Contains(conf.ttsRvcModel014)?conf.ttsRvcModel014:rvcModels[0];modelPick.IsEnabled=true;}
  modelPick.SelectionChanged+=delegate{var s=modelPick.SelectedItem as string;if(string.IsNullOrWhiteSpace(s)||s=="未找到完整音色库模型"){return;}conf.ttsRvcModel014=s;conf.ttsRvcSpeaker014=speakers(Path.Combine(modelsRoot,s)).speakerId;save();refreshSpeakers();};
  speakerPick.SelectionChanged+=delegate{if(speakerPick.SelectedIndex>=0){conf.ttsRvcSpeaker014=speakerPick.SelectedIndex;save();if(rvcSummary!=null){rvcSummary.Text="已选模型："+conf.ttsRvcModel014+" · Speaker "+conf.ttsRvcSpeaker014+"。";}}};
  refreshSpeakers();refreshRvcOut();
  var rvcBtn=btn("SAPI 合成 → RVC 推理",delegate{StartTtsRvc014();},"accent");
  var refreshRvcBtn=btn("刷新音色库列表",delegate{StopCreatorAudio014();ttsRefresh014=null;toolPages014.Remove(9);render();});
  var rvcCard=box(stack(title("可选真实工作流：文本 → SAPI WAV → 现有 RVC 离线推理"),gap(4),
   wrapNote("选择完整音色库模型与 Speaker 后，先调用本机 SAPI 生成真实 WAV，再调用现有 InferenceHost/Offline084 原生推理引擎生成结果；不使用 WebUI，不提供 AI 音色复刻或虚构情感控制。离线参数使用上方推理页的独立/共享设置。"),
   gap(4),row("116 * 8 116 *",T("RVC 音色库模型"),modelPick,null,T("Speaker"),speakerPick),gap(4),rvcSummary,gap(3),rvcOutText,gap(4),new WrapPanel{Children={rvcBtn,refreshRvcBtn}},gap(4),wrapNote("若没有完整模型（需 voice.onnx 与 content.onnx），按钮将提示并在任务日志记录真实原因，不会伪造结果。")),"card",12);

  // Wire live UI updates.
  Action updateUi=delegate{
   if(ttsStatusLabel014!=null){ttsStatusLabel014.Text=(ttsBusy014?"运行中 · ":"")+ttsStatusMessage014;ttsStatusLabel014.SetResourceReference(TextBlock.ForegroundProperty,ttsBusy014?"primary":(ttsStatusMessage014.Contains("失败")||ttsStatusMessage014.Contains("异常")?"bad":"sub"));}
   start.IsEnabled=!ttsBusy014;cancel.IsEnabled=ttsBusy014&&ttsCts014!=null;rvcBtn.IsEnabled=!ttsBusy014&&voicesLive.Count>0&&rvcModels.Count>0&&rvcModels.Contains(conf.ttsRvcModel014??"")&&speakerPick.Items.Count>0;
   textBox.IsEnabled=voiceList.IsEnabled=filter.IsEnabled=modePick.IsEnabled=keepBox.IsEnabled=outputBox.IsEnabled=!ttsBusy014;
   modelPick.IsEnabled=!ttsBusy014&&rvcModels.Count>0;speakerPick.IsEnabled=!ttsBusy014&&speakerPick.Items.Count>0;
   if(rvcOutText!=null)rvcOutText.Text="RVC 结果路径："+(string.IsNullOrEmpty(TtsRvcOutput014())?"（待设置输出文件）":TtsRvcOutput014());
   if(ttsOutputBox014!=null&&!ttsOutputBox014.IsKeyboardFocusWithin&&!string.Equals(ttsOutputBox014.Text,conf.ttsOutput014??"",StringComparison.Ordinal))ttsOutputBox014.Text=conf.ttsOutput014??"";
  };
  ttsRefresh014=updateUi;
  applyFilter=refreshVoices;applyFilter();
  updateCount();updateSeg();UpdateTtsHistoryUi014();updateUi();
  return stack(box(stack(title("文本转语音（Windows SAPI）"),gap(),wrapNote("仅使用本机 System.Speech / SAPI 语音包，真实逐段合成 WAV 后合并；不调用 WebUI，不伪造进度。")),"card",12),gap(10),
   row("246 12 * 12 318",leftCard,null,middleCard,null,rightCard),gap(10),actionCard,gap(8),player,gap(8),row("* 12 *",historyCard,null,rvcCard));
 }
}
