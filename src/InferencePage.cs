using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 F inferencePage(){
  LoadInferBatchFromConfig014();
  RetireCreatorPlayers014();
  var models=sharedModelNames().ToList();
  string current=Directory.Exists(modelDir)?new DirectoryInfo(modelDir).Name:conf.aiName;
  if(models.Count==0)models.Add(current);
  var pick=combo(models,models.Contains(current)?current:models[0],SelectInferenceModel014);
  pick.IsEnabled=!inferenceBusy&&!running&&!inferenceBatchBusy;
  AutomationProperties.SetName(pick,"推理共享模型");
  var modeToggle=btn(conf.inferShareParams014?"参数：共享实时":"参数：独立离线副本",delegate{
   if(inferenceBusy||inferenceBatchBusy)return;
   if(conf.inferShareParams014){
    conf.inferShareParams014=false;
    conf.inferMix014=cloneMix(conf.ai);
    if(string.IsNullOrEmpty(conf.inferMix014.dir))conf.inferMix014.dir=modelDir;
    conf.inferMix014.speakerModel=modelDir;conf.inferMix014.speakerId=conf.inferSpeakerId>=0?conf.inferSpeakerId:speakers(modelDir).speakerId;conf.inferMix014.k[28]=conf.inferMix014.speakerId+1;
    tryBindModelIndex(modelDir,conf.inferMix014);
    error="已切换到独立离线参数副本：从实时参数复制，不修改 conf.ai";
   }else{
    conf.inferShareParams014=true;error="已切换为共享实时参数：离线推理与实时变声将共用这一组参数";
   }
   save();render();
  },conf.inferShareParams014?"selected":"accent");
  var copyFromLive=btn("从实时复制到离线",delegate{
   if(inferenceBusy||inferenceBatchBusy)return;
   conf.inferMix014=cloneMix(conf.ai);conf.inferMix014.dir=modelDir;conf.inferMix014.speakerModel=modelDir;conf.inferMix014.speakerId=conf.inferSpeakerId>=0?conf.inferSpeakerId:speakers(modelDir).speakerId;conf.inferMix014.k[28]=conf.inferMix014.speakerId+1;tryBindModelIndex(modelDir,conf.inferMix014);conf.inferShareParams014=false;save();error="已复制实时参数到独立离线副本";render();
  });
  copyFromLive.IsEnabled=!conf.inferShareParams014&&!inferenceBusy&&!inferenceBatchBusy;
  var modelCard=box(stack(title("RVC 离线音频变声"),gap(),
   row("108 * 8 92 8 92",T("共享模型"),pick,null,btn("模型库",()=>go(6)),null,btn("刷新",()=>{error="";render();})),gap(),
   speakerPicker(true),gap(),
   row("* 8 180 8 170",wrapNote(conf.inferShareParams014?"当前为共享模式：下方参数与实时变声共用同一 Mix；修改后会同步到实时配置。":"当前为独立离线参数副本：模型仍取上方共享模型，参数修改只写入离线副本，不改 conf.ai。"),null,modeToggle,null,copyFromLive),
   gap(4),T((conf.inferShareParams014?"共享参数 · ":"独立参数副本 · ")+modelDir,13,"sub")),"card",14);

  string inputText=string.IsNullOrWhiteSpace(conf.inferInput)?"未选择输入音频":conf.inferInput;
  var input=T(inputText,14,"sub");input.ToolTip=conf.inferInput;input.TextWrapping=TextWrapping.Wrap;input.TextTrimming=TextTrimming.CharacterEllipsis;
  string outPath=inferenceOutputPath();
  var output=T(string.IsNullOrWhiteSpace(outPath)?"自动生成":outPath,14,"sub");output.ToolTip=outPath;output.TextWrapping=TextWrapping.Wrap;output.TextTrimming=TextTrimming.CharacterEllipsis;
  bool busy=inferenceBusy||inferenceBatchBusy;
  var fileCard=box(stack(title("输入与输出"),gap(),
   row("* 8 118 8 118",input,null,btn("选择输入音频",busy?(Action)null:(Action)chooseInferenceInput),null,btn("输入目录",(Action)delegate{try{if(!string.IsNullOrEmpty(conf.inferInput)&&File.Exists(conf.inferInput))Process.Start("explorer.exe","\""+Path.GetDirectoryName(conf.inferInput)+"\"");}catch{}})),
   gap(6),
   row("* 8 118 8 118",output,null,btn("选择输出位置",busy?(Action)null:(Action)chooseInferenceOutput),null,btn("输出目录",(Action)openInferenceFolder))),"card",14);

  var m=InferActiveMix014();var k=m.k;
  Action touch=()=>{if(conf.inferShareParams014&&isRvc)syncMix();save();};
  Func<int,string,int,int,string,bool,F> param=(i,s,l,h,u,whole)=>dial(s,k[i],l,h,new Mix().k[i],u,x=>{k[i]=x;touch();},false,whole);
  var protect=dial("清辅音保护",k[26]/100f,0,0.5f,0.5f,"",x=>{k[26]=(float)Math.Round(Math.Max(0f,Math.Min(50f,x*100f)));touch();},false,false);
  protect.ToolTip="0.50=旁路；数值越低对气声、s/sh/f 等清辅音保护越强";
  string rmvpe=Path.Combine(modelDir,"rmvpe.onnx");string fcpe=Path.Combine(modelDir,"fcpe.onnx");string baseDir=Path.Combine(modelsRoot,"_base");
  bool hasR=File.Exists(rmvpe)||File.Exists(Path.Combine(baseDir,"rmvpe.onnx"));
  bool hasF=File.Exists(fcpe)||File.Exists(Path.Combine(baseDir,"fcpe.onnx"));
  var rm=btn("RMVPE",()=>{k[21]=2;touch();render();},k[21]==2?"selected":"");rm.IsEnabled=!busy&&hasR;rm.ToolTip=hasR?"RMVPE 权重存在":"缺 _base/rmvpe.onnx（将回退 PM）";
  var fc=btn("FCPE",()=>{k[21]=3;touch();render();},k[21]==3?"selected":"");fc.IsEnabled=!busy&&hasF;fc.ToolTip=hasF?"FCPE 权重存在":"缺 _base/fcpe.onnx（将回退 PM）";
  var pm=btn("PM",()=>{k[21]=0;touch();render();},k[21]==0?"selected":"");pm.IsEnabled=!busy;
  var yin=btn("YIN",()=>{k[21]=1;touch();render();},k[21]==1?"selected":"");yin.IsEnabled=!busy;
  var algoNote=T((k[21]==2&&!hasR)||(k[21]==3&&!hasF)?"所选算法缺权重，将安全回退 PM":"六种 F0 算法：PM / YIN / RMVPE / FCPE / Harvest / CREPE",13,"sub");
  var resampleLabels=new[]{"不重采样（48 kHz）","16 kHz","24 kHz","32 kHz","40 kHz","44.1 kHz","48 kHz"};
  var resampleValues=new[]{0,16000,24000,32000,40000,44100,48000};
  int resampleIndex=Array.IndexOf(resampleValues,conf.inferResample);if(resampleIndex<0)resampleIndex=0;
  var resamplePick=combo(resampleLabels,resampleLabels[resampleIndex],x=>{int idx=Array.IndexOf(resampleLabels,x);conf.inferResample=idx<0?0:resampleValues[idx];save();});
  resamplePick.IsEnabled=!busy;

  // Parameter presets stored in Config.inferPresets014 (parameter values only, not model/speaker).
  if(conf.inferPresets014==null)conf.inferPresets014=new Dictionary<string,Mix>();
  var presetNames=new List<string>{"选择预设…"};presetNames.AddRange(conf.inferPresets014.Keys.OrderBy(x=>x));
  string currentPreset=presetNames.Contains(conf.inferPreset014??"")?conf.inferPreset014:"选择预设…";
  var presetPick=combo(presetNames,currentPreset,s=>{
   if(inferenceBusy||inferenceBatchBusy)return;conf.inferPreset014=(s=="选择预设…")?"":s;save();
   Mix pm2;if(!string.IsNullOrEmpty(s)&&s!="选择预设…"&&conf.inferPresets014.TryGetValue(s,out pm2)){CopyInferParams014(m,pm2);touch();error="已应用推理参数预设："+s;render();}
  });
  presetPick.IsEnabled=!busy;AutomationProperties.SetName(presetPick,"推理参数预设");
  var savePreset=btn("保存预设",delegate{
   if(busy)return;string n=askName014("保存推理参数预设","我的推理预设");if(string.IsNullOrWhiteSpace(n))return;if(n=="选择预设…"){error="预设名称无效";render();return;}
   conf.inferPresets014[n]=cloneMix(m);conf.inferPreset014=n;save();error="已保存推理参数预设："+n;render();
  });
  var deletePreset=btn("删除预设",delegate{
   if(busy)return;string n=conf.inferPreset014;if(string.IsNullOrEmpty(n)||!conf.inferPresets014.ContainsKey(n)){error="请先在预设下拉框选择一个自定义预设";render();return;}
   conf.inferPresets014.Remove(n);conf.inferPreset014="";save();error="已删除推理参数预设："+n;render();
  });
  var presetCard=box(stack(title("推理参数预设"),gap(),row("* 8 90 8 90",presetPick,null,savePreset,null,deletePreset),gap(3),wrapNote("预设只保存离线参数（音高、共振峰、检索、保护、响度、F0、重采样等），不覆盖模型、索引和 Speaker。")),"card",12);

  string idxText=string.IsNullOrEmpty(m.index)?"自动索引：未指定时按模型与 Speaker 自动匹配":(File.Exists(m.index)?m.index:"索引不存在："+m.index);
  var idxLabel=T(idxText,12,"sub");idxLabel.ToolTip=idxText;idxLabel.TextWrapping=TextWrapping.Wrap;
  var idxPick=btn("选择索引",delegate{if(busy)return;pickIndexFor(m);if(conf.inferShareParams014){syncMix();save();render();}});
  var idxClear=btn("清除索引",delegate{if(busy)return;m.index="";touch();error="已清除索引，下次推理按 Speaker 自动匹配";render();});
  var left=box(stack(title("推理参数"),line(),
   dial("音高偏移",m.pitch,-24,24,0,"半音",x=>{m.pitch=x;touch();}),
   param(14,"共振峰后处理",-8,8,"半音",false),
   param(22,"检索比例",0,100,"%",true),
   protect,
   param(15,"响度跟随",0,100,"%",true)),"card",14);
  var right=box(stack(title("检索与音高"),line(),
   param(27,"检索半径",0,1000,"",true),
   gap(6),
   row("104 8 * 8 * 8 * 8 *",T("音高算法"),null,pm,null,yin,null,rm,null,fc),
   row("* 8 *",btn("Harvest",()=>{k[21]=4;touch();render();},k[21]==4?"selected":""),null,btn("CREPE",()=>{k[21]=5;touch();render();},k[21]==5?"selected":"")),
   gap(4),algoNote,line(),
   row("104 *",T("输出采样率"),resamplePick),line(),
   T("检索索引（.f32）",13,"sub"),gap(3),idxLabel,gap(4),row("* 8 *",idxPick,null,idxClear),gap(4),
   wrapNote(conf.inferShareParams014?"当前为共享参数：音高、检索、保护等参数读写实时 Mix；索引选择写入实时 Mix，Speaker 取上方离线 Speaker 选择并在推理启动时写入快照；离线推理期间请勿启动实时引擎。":"当前为独立离线副本：下方索引、Speaker 只作用于离线副本；batch 推理也使用该副本快照。")),"card",14);

  // Dual original/result tracks with reusable native WPF players.
  F originalPlayer=null,resultPlayer=null;AudioPlayer014 op=null,rp=null;
  try{
   op=new AudioPlayer014("原声轨");RegisterCreatorPlayer014(op);
   if(!string.IsNullOrWhiteSpace(conf.inferInput)&&File.Exists(conf.inferInput))op.LoadFile(conf.inferInput,0);
   rp=new AudioPlayer014("结果轨");RegisterCreatorPlayer014(rp);
   string currentOut=inferenceOutputPath();if(!string.IsNullOrWhiteSpace(currentOut)&&File.Exists(currentOut))rp.LoadFile(currentOut,0);
   originalPlayer=op;resultPlayer=rp;
  }catch(Exception ex){originalPlayer=wrapNote("播放器初始化失败："+ex.Message,"bad");}
  Action playOriginal=delegate{try{if(rp!=null)rp.Stop();if(op!=null)op.Play();}catch{}};
  Action playResult=delegate{try{if(op!=null)op.Stop();if(rp!=null)rp.Play();}catch{}};
  Action stopBoth=delegate{try{if(op!=null)op.Stop();if(rp!=null)rp.Stop();}catch{}};
  var tracks=box(stack(title("原声 / 结果 双轨对比"),gap(4),
   row("* 8 96 8 96 8 96",T("试听切换"),null,btn("听原声",playOriginal,"selected"),null,btn("听结果",playResult,"accent"),null,btn("双轨停止",stopBoth)),
   gap(6),row("* 12 *",originalPlayer,null,resultPlayer)),"card",12);

  string statusText=inferenceBusy?(inferenceBatchBusy?"批量推理运行中…":"正在推理…"):(string.IsNullOrEmpty(inferenceDetail)?(string.IsNullOrWhiteSpace(conf.inferInput)?"选择模型与输入音频后开始":"等待开始"):inferenceDetail);
  var status=T(statusText,15,inferenceBusy?"primary":(!string.IsNullOrEmpty(inferenceDetail)?"ok":"sub"));status.TextWrapping=TextWrapping.Wrap;status.TextTrimming=TextTrimming.None;
  var start=btn(inferenceBusy?"推理中…":(inferenceBatchBusy?"批量运行中…":"开始推理"),busy?(Action)null:(Action)startInference,"main");
  var cancel=btn("取消当前推理",inferenceCts014!=null?(Action)CancelInference014:null);
  var actionCard=box(stack(row("* 8 128 8 110 8 100",status,null,start,null,cancel,null,btn("输出目录",(Action)openInferenceFolder))),"card",14);

  // Batch queue.
  var batchRows=new StackPanel();
  var batchSummary=T("",13,"sub");batchSummary.TextWrapping=TextWrapping.Wrap;
  var outBox=new TextBox{Text=conf.inferBatchOut014??"",MinHeight=30,FontSize=13};AutomationProperties.SetName(outBox,"批量输出目录");
  var ruleBox=new TextBox{Text=conf.inferNameRule014??"{name}_rvc",MinHeight=30,FontSize=13};AutomationProperties.SetName(ruleBox,"批量命名规则");
  var formatPick=combo(new[]{"WAV（PCM16）"},conf.inferBatchFormat014=="WAV"?"WAV（PCM16）":"WAV（PCM16）",x=>{conf.inferBatchFormat014="WAV";save();});
  var addFiles=btn("添加多个音频",delegate{
   var d=new Microsoft.Win32.OpenFileDialog{Title="选择批量推理音频（可多选）",Filter="音频文件|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.ogg|所有文件|*.*",Multiselect=true,CheckFileExists=true};
   if(d.ShowDialog()!=true)return;AddInferBatchFiles014(d.FileNames);render();
  },"accent");
  var addFolder=btn("添加目录音频",delegate{
   using(var d=new System.Windows.Forms.FolderBrowserDialog{Description="选择批量推理音频目录（仅顶层音频）"}){if(d.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;AddInferBatchFolder014(d.SelectedPath);render();}
  });
  var clearQueue=btn("清空队列",delegate{ClearInferBatch014();render();});
  var startBatch=btn("开始批量",delegate{StartInferenceBatch014();},"main");
  var retryFailed=btn("重试失败/取消项",delegate{RetryInferBatch014();});
  var cancelAll=btn("全部取消",delegate{CancelInferBatch014();},"danger");
  var chooseOut=btn("选择输出目录",delegate{
   using(var d=new System.Windows.Forms.FolderBrowserDialog{Description="选择批量输出目录"}){if(d.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;conf.inferBatchOut014=d.SelectedPath;save();outBox.Text=d.SelectedPath;RecomputeInferBatchOutputs014();RefreshInferBatchUi014();}
  });
  outBox.TextChanged+=delegate{if(inferenceBusy||inferenceBatchBusy)return;conf.inferBatchOut014=outBox.Text;save();RecomputeInferBatchOutputs014();RefreshInferBatchUi014();};
  ruleBox.TextChanged+=delegate{if(inferenceBusy||inferenceBatchBusy)return;conf.inferNameRule014=ruleBox.Text;save();RecomputeInferBatchOutputs014();RefreshInferBatchUi014();};
  Action rebuildBatch=null;rebuildBatch=delegate{
   batchRows.Children.Clear();int waiting=0,runningCount=0,ok=0,failed=0,cancelled=0;
   foreach(var it in inferBatchItems014){
    if(it.status=="等待")waiting++;else if(it.status=="运行")runningCount++;else if(it.status=="成功")ok++;else if(it.status=="失败")failed++;else if(it.status=="已取消")cancelled++;
    string key=it.status=="成功"?"ok":it.status=="失败"?"bad":it.status=="运行"?"primary":it.status=="已取消"?"warn":"sub";
    var nm=T(Path.GetFileName(it.input)+"  ·  "+it.status+(it.elapsedMs>0?"  ·  "+(it.elapsedMs/1000.0).ToString("0.00")+" s":""),13,key,true);nm.TextWrapping=TextWrapping.Wrap;nm.ToolTip=it.input;
    var outT=T(string.IsNullOrEmpty(it.output)?"输出：开始批量时按当前目录/命名规则生成":it.output,12,"sub");outT.TextWrapping=TextWrapping.Wrap;outT.TextTrimming=TextTrimming.CharacterEllipsis;outT.ToolTip=it.output;
    var errT=T(string.IsNullOrEmpty(it.error)?"":it.error,12,"bad");errT.TextWrapping=TextWrapping.Wrap;errT.Visibility=string.IsNullOrEmpty(it.error)?Visibility.Collapsed:Visibility.Visible;
    var btns=new System.Windows.Controls.WrapPanel();
    bool idleNow=!inferenceBusy&&!inferenceBatchBusy;
    var bc=btn("取消此项",it.status=="运行"||it.status=="等待"?(Action)delegate{CancelInferBatchItem014(it);}:null);bc.MinHeight=28;bc.Padding=new Thickness(7,2,7,2);btns.Children.Add(bc);
    var br=btn("重试",idleNow&&(it.status=="失败"||it.status=="已取消")?(Action)delegate{RetryInferBatchItem014(it);}:null);br.MinHeight=28;br.Padding=new Thickness(7,2,7,2);btns.Children.Add(br);
    var bd=btn("移除",idleNow&&it.status!="运行"?(Action)delegate{RemoveInferBatchItem014(it);rebuildBatch();}:null);bd.MinHeight=28;bd.Padding=new Thickness(7,2,7,2);btns.Children.Add(bd);
    batchRows.Children.Add(pad(box(stack(nm,outT,errT,btns),"field",8,8,false),0,0,0,5));
   }
   if(inferBatchItems014.Count==0)batchRows.Children.Add(wrapNote("队列为空。点击「添加多个音频」或「添加目录音频」建立真实批量队列；每项会调用同一 InferenceHost/Offline084 原生引擎顺序处理。"));
   batchSummary.Text="等待 "+waiting+"  ·  运行 "+runningCount+"  ·  成功 "+ok+"  ·  失败 "+failed+"  ·  已取消 "+cancelled+"  ·  共 "+inferBatchItems014.Count+" 项。每项状态、输出路径和实际耗时均来自本次实际处理。";
   bool idle=!inferenceBusy&&!inferenceBatchBusy;
   addFiles.IsEnabled=addFolder.IsEnabled=clearQueue.IsEnabled=idle;outBox.IsEnabled=ruleBox.IsEnabled=idle;chooseOut.IsEnabled=idle;formatPick.IsEnabled=idle;
   startBatch.IsEnabled=idle&&waiting>0;retryFailed.IsEnabled=idle&&(failed+cancelled)>0;cancelAll.IsEnabled=inferenceBatchBusy;
  };
  inferBatchRefresh014=rebuildBatch;
  var batchCard=box(stack(title("批量文件队列（WAV）"),gap(6),
   wrapNote("输出命名规则：{name} 原文件名 · {index} 序号 · {model} 模型目录名 · {date} 时间。输出统一为 WAV（PCM16，遵循上方输出采样率）；每项 ≤60 秒。"),
   row("* 8 112 8 112",outBox,null,chooseOut,null,btn("输出目录",(Action)delegate{try{if(!string.IsNullOrWhiteSpace(conf.inferBatchOut014)&&Directory.Exists(conf.inferBatchOut014))Process.Start("explorer.exe","\""+conf.inferBatchOut014+"\"");}catch{}})),
   gap(4),row("* 8 128 8 112",ruleBox,null,formatPick,null,btn("恢复默认命名",delegate{ruleBox.Text="{name}_rvc";})),
   gap(6),row("* 8 * 8 * 8 * 8 *",addFiles,null,addFolder,null,clearQueue,null,startBatch,null,cancelAll),
   gap(3),row("* 8 *",retryFailed,null,wrapNote("批量与单项共用同一互斥条件：实时变声运行时请先停止实时；同一时间仅允许一个高负载任务。")),
   gap(4),batchSummary,gap(3),batchRows),"card",14);
  rebuildBatch();

  var foot=box(wrapNote("推理内核：TimbreFacetCore C++ RVC ONNX 引擎（DirectML/CPU）；输出 48 kHz PCM16 WAV，≤60 秒。不依赖 RVC WebUI、Gradio、浏览器或外部程序。原声/结果试听为进程内 WPF MediaPlayer，波形来自实际样本。"),"card",12);
  return stack(modelCard,gap(),fileCard,gap(),tracks,gap(),row("* 12 *",left,null,right),gap(),presetCard,gap(),actionCard,gap(),batchCard,gap(),foot);
 }
 F modelLibraryPage(){
  var names=sharedModelNames().ToList();var rows=new List<F>();
  foreach(var name in names){
   string n=name;var dir=Path.Combine(modelsRoot,name);
   bool selected=Directory.Exists(modelDir)&&Path.GetFullPath(modelDir).TrimEnd('\\').Equals(Path.GetFullPath(dir).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
   var files=string.Join("  ",Directory.EnumerateFiles(dir).Select(Path.GetFileName).Where(x=>x.EndsWith(".onnx",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".f32",StringComparison.OrdinalIgnoreCase)));
   var btnUse=btn(selected?"当前模型":"用于实时变声",()=>selectSharedModel(name),selected?"selected":"accent");
   var btnOpen=btn("打开",()=>{try{Process.Start("explorer.exe",dir);}catch{}});
   rows.Add(box(row("* 8 140 8 142",stack(T(name,16,"ink",true),T(files,12,"sub")),null,btnUse,null,btnOpen),"card",10));
  }
  var list=new StackPanel();foreach(var r in rows)list.Children.Add(r);
  if(list.Children.Count==0)list.Children.Add(box(wrapNote("models/rvc/ 为空。把含 voice.onnx + content.onnx 的兼容模型目录放入共享目录后点击刷新。"),"field",15));
  var top=box(stack(title("共享 RVC 模型库"),row("* 8 * 8 *",btn("TTS",()=>workbench("TTS")),null,btn("模型处理",()=>workbench("模型处理")),null,btn("人声分离",()=>workbench("人声分离"))),gap(),box(T(modelsRoot,13,"sub"),"field",9),gap(),
   row("* 8 * 8 * 8 * 8 *",btn("刷新实时模型库",delegate{error="";render();},"accent"),null,
    btn("打开共享目录",delegate{try{Directory.CreateDirectory(modelsRoot);Process.Start("explorer.exe",modelsRoot);}catch{}}),null,
    btn("导入模型目录",chooseModel),null,
    btn("导入 .pth",modelImportBusy?(Action)null:(Action)importPthModel,"accent"),null,
    btn("导入 .index",modelImportBusy?(Action)null:(Action)importIndexModel)),
   gap(6),wrapNote(string.IsNullOrEmpty(modelImportStatus)?"导入 .pth 优先使用随包 Python（torch/numpy/onnxruntime）与 tools/import_voice.py；索引需要 numpy/faiss。":modelImportStatus)),"card",14);
  return stack(top,gap(),list);
 }
}
