using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 F inferencePage(){
  var models=sharedModelNames().ToList();
  string current=Directory.Exists(modelDir)?new DirectoryInfo(modelDir).Name:conf.aiName;
  if(models.Count==0)models.Add(current);
  var pick=combo(models,models.Contains(current)?current:models[0],selectSharedModel);
  pick.IsEnabled=!inferenceBusy&&!running;
  var modelCard=box(stack(title("RVC 单次推理"),gap(),row("108 * 8 92 8 92",T("共享模型"),pick,null,btn("模型库",()=>go(6)),null,btn("刷新",()=>{error="";render();})),gap(),speakerPicker(true),gap(),T(modelDir,14,"sub")),"card",14);

  string inputText=string.IsNullOrWhiteSpace(conf.inferInput)?"未选择输入音频":conf.inferInput;
  var input=T(inputText,14,"sub");input.ToolTip=conf.inferInput;input.TextWrapping=TextWrapping.Wrap;input.TextTrimming=TextTrimming.CharacterEllipsis;
  string outPath=inferenceOutputPath();
  var output=T(string.IsNullOrWhiteSpace(outPath)?"自动生成":outPath,14,"sub");output.ToolTip=outPath;output.TextWrapping=TextWrapping.Wrap;output.TextTrimming=TextTrimming.CharacterEllipsis;
  var fileCard=box(stack(title("输入与输出"),gap(),
   row("* 8 118 8 118",input,null,btn("选择输入音频",inferenceBusy?(Action)null:(Action)chooseInferenceInput),null,btn("输入目录",()=>{try{if(!string.IsNullOrEmpty(conf.inferInput)&&File.Exists(conf.inferInput))Process.Start("explorer.exe","\""+Path.GetDirectoryName(conf.inferInput)+"\"");}catch{}})),
   gap(6),
   row("* 8 118 8 118",output,null,btn("选择输出位置",inferenceBusy?(Action)null:(Action)chooseInferenceOutput),null,btn("输出目录",(Action)openInferenceFolder))),"card",14);

  var m=conf.ai;var k=m.k;
  Action touch=()=>{if(isRvc)syncMix();};
  Func<int,string,int,int,string,bool,F> param=(i,s,l,h,u,whole)=>dial(s,k[i],l,h,new Mix().k[i],u,x=>{k[i]=x;touch();save();},false,whole);
  var protect=dial("清辅音保护",k[26]/100f,0,0.5f,0.5f,"",x=>{k[26]=(float)Math.Round(Math.Max(0f,Math.Min(50f,x*100f)));touch();save();},false,false);
  protect.ToolTip="0.50=旁路；数值越低对气声、s/sh/f 等清辅音保护越强";
  string rmvpe=Path.Combine(modelDir,"rmvpe.onnx");string fcpe=Path.Combine(modelDir,"fcpe.onnx");string baseDir=Path.Combine(modelsRoot,"_base");
  bool hasR=File.Exists(rmvpe)||File.Exists(Path.Combine(baseDir,"rmvpe.onnx"));
  bool hasF=File.Exists(fcpe)||File.Exists(Path.Combine(baseDir,"fcpe.onnx"));
  var rm=btn("RMVPE",()=>{k[21]=2;touch();render();},k[21]==2?"selected":"");rm.IsEnabled=!inferenceBusy&&hasR;rm.ToolTip=hasR?"RMVPE 权重存在":"缺 _base/rmvpe.onnx（将回退 PM）";
  var fc=btn("FCPE",()=>{k[21]=3;touch();render();},k[21]==3?"selected":"");fc.IsEnabled=!inferenceBusy&&hasF;fc.ToolTip=hasF?"FCPE 权重存在":"缺 _base/fcpe.onnx（将回退 PM）";
  var pm=btn("PM",()=>{k[21]=0;touch();render();},k[21]==0?"selected":"");pm.IsEnabled=!inferenceBusy;
  var yin=btn("YIN",()=>{k[21]=1;touch();render();},k[21]==1?"selected":"");yin.IsEnabled=!inferenceBusy;
  var algoNote=T((k[21]==2&&!hasR)||(k[21]==3&&!hasF)?"所选算法缺权重，将安全回退 PM":"音高算法与实时变声共用同一设置",13,"sub");
  var resampleLabels=new[]{"不重采样（48 kHz）","16 kHz","24 kHz","32 kHz","40 kHz","44.1 kHz","48 kHz"};
  var resampleValues=new[]{0,16000,24000,32000,40000,44100,48000};
  int resampleIndex=Array.IndexOf(resampleValues,conf.inferResample);
  if(resampleIndex<0)resampleIndex=0;
  var resamplePick=combo(resampleLabels,resampleLabels[resampleIndex],x=>{int idx=Array.IndexOf(resampleLabels,x);conf.inferResample=idx<0?0:resampleValues[idx];save();});
  resamplePick.IsEnabled=!inferenceBusy;
  var left=box(stack(title("推理参数"),line(),
   dial("音高偏移",m.pitch,-24,24,0,"半音",x=>{m.pitch=x;touch();save();}),
   param(14,"共振峰后处理",-8,8,"半音",false),
   param(22,"检索比例",0,100,"%",true),
   protect,
   param(15,"响度跟随",0,100,"%",true)),"card",14);
  var right=box(stack(title("检索与音高"),line(),
   param(27,"检索半径",0,1000,"",true),
   gap(6),
   row("104 8 * 8 * 8 * 8 *",T("音高算法"),pm,null,yin,null,rm,null,fc),row("* 8 *",btn("Harvest",()=>{k[21]=4;if(running&&isRvc){stop();toggle();}else touch();render();},k[21]==4?"selected":""),null,btn("CREPE",()=>{k[21]=5;if(running&&isRvc){stop();toggle();}else touch();render();},k[21]==5?"selected":"")),gap(4),algoNote,line(),
   row("104 *",T("输出采样率"),resamplePick),gap(4),
   wrapNote("模型与参数来自主工程共享状态：切换模型、修改参数会同步到实时变声；离线推理期间请等待完成后再启动实时引擎。")),"card",14);

  string statusText=inferenceBusy?"正在推理…":(string.IsNullOrEmpty(inferenceDetail)?(string.IsNullOrWhiteSpace(conf.inferInput)?"选择模型与输入音频后开始":"等待开始"):inferenceDetail);
  var status=T(statusText,15,inferenceBusy?"primary":(!string.IsNullOrEmpty(inferenceDetail)?"ok":"sub"));status.TextWrapping=TextWrapping.Wrap;
  var start=btn(inferenceBusy?"推理中…":"开始推理",inferenceBusy?(Action)null:(Action)startInference,"main");
  bool hasResult=!inferenceBusy&&File.Exists(inferenceOutputPath());
  var play=btn("播放结果",hasResult?(Action)playInferenceResult:null);
  var stopPlay=btn("停止播放",hasResult?(Action)stopInferencePlayback:null);
  var actionCard=box(stack(row("* 8 128 8 92 8 92 8 100",status,null,start,null,play,null,stopPlay,null,btn("输出目录",(Action)openInferenceFolder))), "card",14);
  var foot=box(wrapNote("推理内核：TimbreFacetCore C++ RVC ONNX 引擎（DirectML/CPU）；输出 48 kHz PCM16 WAV，≤60 秒。不依赖 RVC WebUI、Gradio、浏览器或外部程序。"),"card",12);
  return stack(modelCard,gap(),fileCard,gap(),row("* 12 *",left,null,right),gap(),actionCard,gap(),foot);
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
