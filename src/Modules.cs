using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Diagnostics;
using F=System.Windows.FrameworkElement;
partial class MainWindow {
 TextBlock moduleState,moduleRoute;
 Button moduleSend;
 bool isRvc{get{return aiMode;}}
 void updateModule(){
  if(moduleState==null)return;
  moduleState.Text=engineInfo()+(running&&aiMode&&metrics[6]>=0?" · 曾欠载":"");updateReaders();
  if(moduleRoute!=null)moduleRoute.Text=routeText();
  if(moduleSend!=null)moduleSend.IsEnabled=running&&hasSend()&&(!aiMode||phase==3)&&!externalRvcActive;
 }
 F wrapNote(string message,string key="sub"){
  var t=T(message,14,key);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;return t;
 }
 F liveControls(){
  moduleState=T("",15,"primary",true);moduleRoute=T("",14,"sub");
  var run=btn(running?"停止 "+kind:needScan?"重新检测":"启动 "+kind,delegate{if(!running&&!needScan)selectEngine(true);toggle();},"main");run.IsEnabled=!externalRvcActive;
  moduleSend=btn(sendMuted?"开启外发":"关闭外发",sendSwitch,"accent");
  return box(row("* 10 154 8 118 8 118 8 130 8 116",stack(moduleState,moduleRoute),null,run,null,moduleSend,null,listenButton(),null,btn("送麦检查",()=>go(1)),null,btn("调音台",()=>go(4))),"card",12);
 }
 IEnumerable<string> sharedModelNames(){
  try{return Directory.Exists(modelsRoot)?Directory.GetDirectories(modelsRoot).Where(x=>{string n=Path.GetFileName(x);return !n.StartsWith("_")&&!n.StartsWith(".")&&File.Exists(Path.Combine(x,"voice.onnx"))&&File.Exists(Path.Combine(x,"content.onnx"));}).Select(Path.GetFileName).OrderBy(x=>x):Enumerable.Empty<string>();}catch{return Enumerable.Empty<string>();}
 }
 void selectSharedModel(string name){
  if(running||externalRvcActive)return;
  string dir=Path.Combine(modelsRoot,name??"");
  if(!localFolder(dir)||missing(dir,rvcModels)!=""){error="模型目录缺少 voice.onnx 或 content.onnx";return;}
  conf.modelDir=conf.ai.dir=dir;tryBindModelIndex(dir,conf.ai);conf.aiName=string.IsNullOrEmpty(name)?"默认音色":name;syncMix();save();error="";render();
 }
 void chooseModel(){
  using(var picker=new System.Windows.Forms.FolderBrowserDialog{SelectedPath=modelsRoot,Description="RVC v2 模型目录 · 含 voice.onnx 和 content.onnx"}){
   if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
   if(!localFolder(picker.SelectedPath)||(error=missing(picker.SelectedPath,rvcModels))!=""){error="请选择本地兼容目录，需 content.onnx 和 voice.onnx";return;}
   conf.modelDir=conf.ai.dir=picker.SelectedPath;tryBindModelIndex(picker.SelectedPath,conf.ai);conf.aiName=new DirectoryInfo(picker.SelectedPath).Name;error="";save();render();
  }
 }
 void pickIndexFor(Mix target){
  int dim=modelFeatureDim084(target==null?modelDir:target.dir);long stride=(long)dim*4;
  var d=new Microsoft.Win32.OpenFileDialog{Filter="ContentVec "+dim+" 维 float32 索引|*.f32"};
  if(d.ShowDialog()!=true)return;
  if(!localFolder(Path.GetDirectoryName(d.FileName))){error="请选择本地索引";return;}
  var n=new FileInfo(d.FileName).Length;
  if(n<=0||n%stride!=0||n>4096*stride){error="索引需 1–4096 个 "+dim+" 维向量";return;}
  target.index=d.FileName;save();render();
 }
 F rvcFiles(){
  var m=conf.ai;var models=sharedModelNames().ToList();string current=Directory.Exists(modelDir)?new DirectoryInfo(modelDir).Name:conf.aiName;
  if(models.Count==0)models.Add(current);
  var pick=combo(models,models.Contains(current)?current:models[0],selectSharedModel);pick.IsEnabled=!running&&!externalRvcActive;
  var path=T(modelDir,14,"sub");path.ToolTip=modelDir;
  string indexText;
  if(string.IsNullOrEmpty(m.index))indexText="未附带索引";
  else{try{indexText="已自动挂载索引 ("+(new FileInfo(m.index).Length/((long)modelFeatureDim084(modelDir)*4))+" 行) · "+m.index;}catch{indexText="索引路径不可用";}}
  var ix=T(indexText,14,"sub");ix.ToolTip=ix.Text;
  var choose=stack(row("96 * 8 126 8 84",T("共享模型"),pick,null,btn("导入模型目录",chooseModel),null,btn("刷新",()=>{error="";render();})),
   gap(5),row("96 * 8 126 8 84",T("模型目录"),path,null,btn("打开共享目录",()=>{try{Directory.CreateDirectory(modelsRoot);Process.Start("explorer.exe",modelsRoot);}catch{}}),null,btn("模型推理",()=>go(7),"accent")),
   gap(5),row("96 * 8 126 8 84",T("检索索引"),ix,null,btn("选择索引",()=>pickIndexFor(m)),null,btn("移除",()=>{m.index="";save();render();})));
  choose.IsEnabled=!running&&!externalRvcActive;
  return box(stack(row("160 *",title("模型与索引"),T("RVC v1/v2 · 32/40/48 kHz · F0/无 F0 · 共享目录 models/rvc/",14,"sub")),gap(8),choose,gap(5),speakerPicker(false)),"card",14);
 }
  F rvcControls(){
  var m=conf.ai;var k=m.k;
  Action touch=()=>{if(isRvc)syncMix();};
  Func<int,string,int,int,string,F> param=(i,s,l,h,u)=>dial(s,k[i],l,h,new Mix().k[i],u,x=>{k[i]=x;touch();},false,i==19||i==20||i==23||i==25);
  var protect=dial("清辅音保护",k[26]/100f,0,0.5f,0.5f,"",x=>{k[26]=(float)Math.Round(Math.Max(0f,Math.Min(50f,x*100f)));touch();},false,false);protect.ToolTip="0.50=旁路；数值越低对气声/s/sh/f 等清辅音保护越强";
  string rmvpe=Path.Combine(modelDir,"rmvpe.onnx");string fcpe=Path.Combine(modelDir,"fcpe.onnx");string baseDir=Path.Combine(modelsRoot,"_base");
  bool hasR=File.Exists(rmvpe)||File.Exists(Path.Combine(baseDir,"rmvpe.onnx"));
  bool hasF=File.Exists(fcpe)||File.Exists(Path.Combine(baseDir,"fcpe.onnx"));
  var rm=btn("RMVPE",()=>{k[21]=2;touch();render();},k[21]==2?"selected":"");rm.IsEnabled=hasR;rm.ToolTip=hasR?"RMVPE 权重存在，切换后请重启变声":"缺 _base/rmvpe.onnx（将回退 PM）";
  var fc=btn("FCPE",()=>{k[21]=3;touch();render();},k[21]==3?"selected":"");fc.IsEnabled=hasF;fc.ToolTip=hasF?"FCPE 权重存在，切换后请重启变声":"缺 _base/fcpe.onnx（将回退 PM）";
  var algoNote=T((k[21]==2&&!hasR)||(k[21]==3&&!hasF)?"所选算法缺权重，将安全回退 PM":"切换神经音高算法后请重新启动变声，实际算法见实时电平",13,"sub");
  F radius=string.IsNullOrEmpty(m.index)?pad(T("检索半径   ·   选取索引后可调",14,"sub"),0,6,0,6):dial("检索半径",k[27],0,1000,0,"",x=>{k[27]=x;touch();},false,true);
  var left=box(stack(title("常规设置"),line(),
    dial("静音门限",m.gate,-80,-20,-54,"dB",x=>{m.gate=x;touch();}),
    dial("音高偏移",m.pitch,-24,24,4,"半音",x=>{m.pitch=x;touch();}),
    param(14,"共振峰后处理",-8,8,"半音"),
    string.IsNullOrEmpty(m.index)?pad(T("检索比例   ·   选取索引后可调",14,"sub"),0,6,0,6):param(22,"检索比例",0,100,"%"),
    radius,protect,param(15,"响度跟随",0,100,"%"),param(2,"音量增益",-18,12,"dB"),gap(8),
    row("114 8 * 8 * 8 * 8 *",T("音高算法"),btn("PM",()=>{k[21]=0;touch();render();},k[21]==0?"selected":""),null,btn("YIN",()=>{k[21]=1;touch();render();},k[21]==1?"selected":""),null,rm,null,fc),row("* 8 *",btn("Harvest",()=>{k[21]=4;if(running&&isRvc){stop();toggle();}else touch();render();},k[21]==4?"selected":""),null,btn("CREPE",()=>{k[21]=5;if(running&&isRvc){stop();toggle();}else touch();render();},k[21]==5?"selected":"")),algoNote));
  var modes=new[]{"自动选择","CPU","DirectML · GPU"};var sizes=new[]{"自动","70 ms","90 ms","110 ms","140 ms"};
  var chunk=combo(sizes,m.chunk==0?sizes[0]:m.chunk+" ms",x=>{m.chunk=x==sizes[0]?0:int.Parse(x.Split(' ')[0]);save();});chunk.IsEnabled=k[18]!=1;
  var reload=stack(row("114 * 8 82 *",T("推理后端"),combo(modes,modes[(int)k[18]],x=>{k[18]=Array.IndexOf(modes,x);save();render();}),null,T("GPU 分块"),chunk),
   param(19,"CPU 线程",1,12,"个"),param(23,"输出预填充",2,10,"块"),param(25,"额外缓冲",0,200,"ms"));reload.IsEnabled=!running;
  var right=box(stack(title("性能设置"),line(),reload,T("以上下次启动生效 · CPU 分块固定 140 ms",14,"sub"),line(),
   dial("交叉淡化",m.blend,10,20,20,"ms",x=>{m.blend=x;touch();},false,true),param(20,"有效上下文",250,605,"ms"),
   wrapNote("ONNX 输入窗为 605 ms，超出所选范围的历史帧补零。RVC 模型索引与单次推理请在「模型推理」页完成。")));
  return stack(row("* 12 *",left,null,right),gap(10),box(row("* 18 *",noiseFor(m,16,"输入降噪"),null,noiseFor(m,17,"输出降噪")),"card",12));
 }
 F rvcPage(){
  var ex=btn(board.exclusive?"外发优先独占":"外发共享",()=>{board.exclusive=!board.exclusive;save();render();});
  var cap=btn(board.micExclusive?"麦克风独占":"麦克风共享",()=>{board.micExclusive=!board.micExclusive;save();render();});ex.IsEnabled=cap.IsEnabled=!running&&!externalRvcActive;
  var dev=box(stack(row("* 132 8 145",title("音频设备"),cap,null,ex),line(),wrapNote("WASAPI · 48 kHz 固定混音，设备格式自动转换。更改下次启动生效。麦克风独占失败时不自动切换。"),gap(),btn("监听与发布设备",()=>go(1))));
  return stack(box(row("* 8 *",title("RVC 调参"),btn("返回实时变声",()=>go(0),"accent"),null,btn("模型推理",()=>go(7),"main"))),gap(),rvcFiles(),gap(10),row("* 12 *",deviceBox(false),null,dev),gap(10),rvcControls(),gap(),processors(false),gap(10),liveControls());
 }
}
