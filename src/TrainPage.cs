using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;
using Forms=System.Windows.Forms;

partial class MainWindow {
 TextBox trainInput084(string text,Action<string> apply,bool enabled=true){
  var tb=new TextBox{Text=text??"",Height=30,FontSize=14,Background=color("field"),Foreground=color("ink"),BorderBrush=color("line"),CaretBrush=color("primary"),VerticalContentAlignment=VerticalAlignment.Center};
  tb.IsEnabled=enabled;
  tb.TextChanged+=delegate{apply(tb.Text);};
  return tb;
 }
 void chooseTrainDataset(){
  if(trainBusy)return;
  using(var d=new Forms.FolderBrowserDialog{Description=conf.trainMode=="multi"?"选择多说话人根目录（子文件夹：名称_ID_重复次数）":"选择训练数据集目录（干净单人语音）",SelectedPath=Directory.Exists(conf.trainDataset)?conf.trainDataset:conf.path}){
   if(d.ShowDialog()!=Forms.DialogResult.OK)return;
   if(!localFolder(d.SelectedPath)){error="请选择本地数据集目录";return;}
   conf.trainDataset=d.SelectedPath;save();error="";render();
  }
 }
 F trainPage(){
  bool multi=conf.trainMode=="multi";
  bool allowedSr=(conf.trainVersion=="v1")?(conf.trainSr=="40k"||conf.trainSr=="48k"):(conf.trainSr=="32k"||conf.trainSr=="40k"||conf.trainSr=="48k");
  if(!allowedSr)conf.trainSr="40k";
  if(conf.trainVersion=="v1"&&conf.trainSr=="32k")conf.trainSr="40k";
  string ds=string.IsNullOrWhiteSpace(conf.trainDataset)?"未选择数据集目录":conf.trainDataset;
  var datasetText=T(ds,14,"sub");datasetText.ToolTip=conf.trainDataset;datasetText.TextWrapping=TextWrapping.Wrap;datasetText.TextTrimming=TextTrimming.CharacterEllipsis;
  var datasetCard=box(stack(title("训练数据集"),gap(),row("* 8 120",datasetText,null,btn("选择数据集目录",trainBusy?(Action)null:(Action)chooseTrainDataset,"accent")),gap(),
   wrapNote(multi?"多说话人：选择根目录，直接子文件夹必须命名为 名称_ID_重复次数（ID 0–109，重复次数为正整数，同一 ID 名称一致）；或改用手工清单。":"单说话人：建议 10–30 分钟干净、单人、低底噪语音；训练数据、模型与日志全部保存在本机。")),"card",14);

  var expBox=trainInput084(conf.trainExp,x=>{conf.trainExp=x;},!trainBusy);
  var modePick=combo(new[]{"单说话人","多说话人"},multi?"多说话人":"单说话人",x=>{conf.trainMode=x=="多说话人"?"multi":"single";save();render();});modePick.IsEnabled=!trainBusy;
  string[] srChoices=conf.trainVersion=="v1"?new[]{"40k","48k"}:new[]{"40k","48k","32k"};
  string curSr=Array.IndexOf(srChoices,conf.trainSr)>=0?conf.trainSr:srChoices[0];conf.trainSr=curSr;
  var srPick=combo(srChoices,curSr,x=>{conf.trainSr=x;save();render();});srPick.IsEnabled=!trainBusy;
  var verPick=combo(new[]{"v2","v1"},conf.trainVersion=="v1"?"v1":"v2",x=>{conf.trainVersion=x;if(x=="v1"&&conf.trainSr=="32k")conf.trainSr="40k";save();render();});verPick.IsEnabled=!trainBusy;
  var f0Pick=combo(new[]{"开启","关闭"},conf.trainUseF0?"开启":"关闭",x=>{conf.trainUseF0=x=="开启";save();render();});f0Pick.IsEnabled=!trainBusy;
  var f0AlgoPick=combo(new[]{"RMVPE","PM"},string.Equals(conf.trainF0,"pm",StringComparison.OrdinalIgnoreCase)?"PM":"RMVPE",x=>{conf.trainF0=x=="PM"?"pm":"rmvpe";save();render();});f0AlgoPick.IsEnabled=!trainBusy&&conf.trainUseF0;
  var modeCard=box(stack(title("实验与模型配置"),line(),
   row("104 8 *",T("实验名"),null,expBox),gap(6),
   row("104 8 140 8 104 8 *",T("训练集类型"),null,modePick,null,T("采样率"),null,srPick),gap(6),
   row("104 8 140 8 104 8 *",T("版本"),null,verPick,null,T("音高指导"),null,f0Pick),gap(6),
   row("104 8 140",T("音高算法"),null,f0AlgoPick),gap(4),
   wrapNote(conf.trainUseF0?"训练 F0 算法（上游训练页只提供 PM / RMVPE）":"if_f0=0：跳过 F0 提取，使用无 F0 特征列表，仅语音场景推荐"),
   multi?null:dial("说话人 ID",conf.trainSpkId,0,109,0,"",x=>{conf.trainSpkId=Math.Max(0,Math.Min(109,(int)Math.Round(x)));save();},false,true)),"card",14);

  var rowsBox=new TextBox{Text=conf.trainMultiRows??"",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=84,FontSize=12,Background=color("field"),Foreground=color("ink"),BorderBrush=color("line"),IsEnabled=!trainBusy};
  rowsBox.TextChanged+=delegate{conf.trainMultiRows=rowsBox.Text;};
  var manifestCard=multi?box(stack(title("多说话人清单"),gap(),
   row("160 *",T("使用已有清单（不重新扫描目录）"),combo(new[]{"否（按根目录重建）","是（使用已有清单）"},conf.trainMultiUseManifest?"是（使用已有清单）":"否（按根目录重建）",x=>{conf.trainMultiUseManifest=x.StartsWith("是");save();render();})),
   gap(6),row("104 8 * 8 *",T("清单行"),null,btn("按编辑行生成清单",trainBusy?(Action)null:(Action)buildMultispeakerManifestFromRows084,"accent"),null,btn("打开/编辑清单",(Action)openMultispeakerManifest084)),
   gap(4),T("每行：音频文件夹路径|说话人名称|说话人ID(0-109)|重复次数（上游 build_manifest_from_rows 字段，路径必须是文件夹）",12,"sub"),rowsBox,gap(6),
   row("* 8 140 8 *",btn("按目录生成清单",trainBusy?(Action)null:(Action)buildMultispeakerManifest084,"accent"),null,wrapNote("或：根目录直接子文件夹命名 名称_ID_重复次数"),null,wrapNote("清单：webui/rvc_webui/logs/<实验名>/multispeaker_manifest.json"))),"card",14):null;

  var paramsCard=box(stack(title("训练参数"),line(),
   dial("总轮数",conf.trainEpochs,1,1200,20,"",x=>{conf.trainEpochs=Math.Max(1,(int)Math.Round(x));save();},false,true),
   dial("批大小",conf.trainBatch,1,40,4,"",x=>{conf.trainBatch=Math.Max(1,(int)Math.Round(x));save();},false,true),
   dial("保存间隔",conf.trainSaveEvery,1,50,10,"轮",x=>{conf.trainSaveEvery=Math.Max(1,(int)Math.Round(x));save();},false,true),
   row("104 8 *",T("保存最新 (-l)"),null,combo(new[]{"是","否"},conf.trainSaveLatest?"是":"否",x=>{conf.trainSaveLatest=x=="是";save();})),
   row("104 8 *",T("缓存 GPU (-c)"),null,combo(new[]{"是","否"},conf.trainCacheGpu?"是":"否",x=>{conf.trainCacheGpu=x=="是";save();})),
   row("104 8 *",T("每轮存小模型 (-sw)"),null,combo(new[]{"是","否"},conf.trainSaveWeights?"是":"否",x=>{conf.trainSaveWeights=x=="是";save();})),
   gap(6),wrapNote("训练用 GPU（-g，如 0 或 0-1）、特征提取 GPU（hubert）与 RMVPE GPU（0 或 0-0-1，留空/非 GPU 走 CPU）"),gap(4),
   row("104 8 *",T("训练 GPU"),null,trainInput084(conf.trainGpus,v=>{conf.trainGpus=v;})),gap(4),
   row("104 8 *",T("特征 GPU"),null,trainInput084(conf.trainFeatureGpus,v=>{conf.trainFeatureGpus=v;})),gap(4),
   row("104 8 *",T("RMVPE GPU"),null,trainInput084(conf.trainRmvpeGpus,v=>{conf.trainRmvpeGpus=v;})),
   gap(6),dial("预处理并行",conf.trainNp,1,64,4,"",x=>{conf.trainNp=Math.Max(1,(int)Math.Round(x));save();},false,true),
   dial("切片时长 per",(float)conf.trainPer,1,10,3.7f,"秒",x=>{conf.trainPer=Math.Round(x,2);save();},false,false)),"card",14);

  string autoG=autoTrainPretrained084(true,conf.trainSr,conf.trainVersion,conf.trainUseF0);
  string autoD=autoTrainPretrained084(false,conf.trainSr,conf.trainVersion,conf.trainUseF0);
  var pretrainedCard=box(stack(title("预训练底模（留空=自动）"),gap(),
   row("104 8 *",T("生成器 G"),null,trainInput084(conf.trainPreG,v=>{conf.trainPreG=v;})),gap(4),
   wrapNote("自动："+(string.IsNullOrEmpty(autoG)?"未找到（不使用底模）":autoG)),gap(6),
   row("104 8 *",T("判别器 D"),null,trainInput084(conf.trainPreD,v=>{conf.trainPreD=v;})),gap(4),
   wrapNote("自动："+(string.IsNullOrEmpty(autoD)?"未找到（不使用底模）":autoD))),"card",14);

  var indexModePick=combo(new[]{"auto","single","multi"},Array.IndexOf(new[]{"auto","single","multi"},conf.trainIndexMode)>=0?conf.trainIndexMode:"auto",x=>{conf.trainIndexMode=x;save();});indexModePick.IsEnabled=!trainBusy;
  var indexPick=combo(new[]{"开启","关闭"},conf.trainIndex?"开启":"关闭",x=>{conf.trainIndex=x=="开启";save();render();});indexPick.IsEnabled=!trainBusy;
  var exportPick=combo(new[]{"开启","关闭"},conf.trainExport?"开启":"关闭",x=>{conf.trainExport=x=="开启";save();render();});exportPick.IsEnabled=!trainBusy;
  var resumeBox=row("104 8 * 8 *",T("续训方式"),null,btn("继续训练（自动检测 checkpoint）",trainBusy?(Action)null:(Action)delegate{conf.trainResume=true;save();render();},conf.trainResume?"selected":""),null,btn("从头训练（备份旧实验再开始）",trainBusy?(Action)null:(Action)delegate{conf.trainResume=false;save();render();},conf.trainResume?"":"selected"));
  var exportCard=box(stack(title("索引与导出"),gap(),resumeBox,gap(6),
   row("104 8 *",T("建索引"),null,indexPick),
   dial("索引 CPU",conf.trainIndexCpu,1,64,4,"",x=>{conf.trainIndexCpu=Math.Max(1,(int)Math.Round(x));save();},false,true),
   row("104 8 *",T("索引模式"),null,indexModePick),
   gap(6),
   row("104 8 *",T("导出 ONNX"),null,exportPick),
   dial("导出说话人（-1=自动）",conf.trainExportSpeaker,-1,109,-1,"",x=>{conf.trainExportSpeaker=(int)Math.Round(x);save();},false,true),
   wrapNote("-1=自动：单说话人导出所选 speaker ID，多说话人主目录导出最小 speaker ID，并为其余 speaker 额外生成 <实验名>_s<ID> 模型目录；v1/v2、32k/40k/48k、F0/无 F0 均支持自动导出（v1 需本机上游 HuBERT 源码生成 256 维 content.onnx）"),
   gap(4),wrapNote("继续训练：同实验目录保留，上游 train.py 自动加载最新 checkpoint；从头训练：先备份 logs/<实验名> 与 models/rvc 下同名输出，避免误载与覆盖。")),"card",14);

  string state="";
  trainStateText=T("",15,"primary",true);
  setTrainStateUi();
  var start=btn(trainBusy?"训练中…":"开始训练",trainBusy?(Action)null:(Action)startTraining,"main");
  var cancel=btn("取消训练",trainBusy?(Action)stopTraining:null,"accent");
  var open=btn("打开实验目录",(Action)openTrainingFolder);
  var logBtn=btn("打开训练日志",(Action)openTrainingLogFile);
  var actionCard=box(stack(row("* 8 128 8 100 8 104 8 110",trainStateText,null,start,null,cancel,null,open,null,logBtn)),"card",14);
  trainLogBox=new TextBox{Text=trainLog??"",IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=240,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=color("field"),Foreground=color("sub"),BorderBrush=color("line"),FontSize=12};
  var logCard=box(stack(title("训练日志"),gap(),trainLogBox),"card",14);
  var form=stack(datasetCard,gap(),modeCard,gap(),manifestCard,gap(),paramsCard,gap(),pretrainedCard,gap(),exportCard);
  form.IsEnabled=!trainBusy;
  return stack(form,gap(),actionCard,gap(),logCard);
 }
}
