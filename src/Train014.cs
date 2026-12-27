using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;

// 0.1.4-alpha.5: training project/workflow/dataset/monitor wrapper. The
// existing trainPage/startTraining/stopTraining/rvc_train_worker.py remain
// the authoritative execution path; no fake progress or simulated metrics.
class TrainProject014 {
 public string name="",dataset="",exp="",mode="single",version="v2",sr="40k",status="未开始";
 public bool useF0=true;public int epochs=20;public long modified;
}
partial class Config {
 public List<TrainProject014> trainProjects014=new List<TrainProject014>();
 public string trainCurrentProject014="",trainDatasetCache014="";
 public bool trainAdvanced014=true,trainLogPause014=false;
 public int trainLogFilter014=0;
}
partial class MainWindow {
 Action trainMonitorRefresh014;
 string trainProjectRoot014{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TimbreFacet",BuildInfo.Version,"TrainingProjects");}}
 void SaveProject014(string name){
  name=(name??"").Trim();if(name==""){error="项目名称不能为空";return;}
  var p=conf.trainProjects014.FirstOrDefault(x=>string.Equals(x.name,name,StringComparison.OrdinalIgnoreCase));
  if(p==null){p=new TrainProject014{name=name};conf.trainProjects014.Add(p);}
  p.dataset=conf.trainDataset;p.exp=conf.trainExp;p.mode=conf.trainMode;p.version=conf.trainVersion;p.sr=conf.trainSr;p.useF0=conf.trainUseF0;p.epochs=conf.trainEpochs;p.modified=DateTime.UtcNow.Ticks;p.status=trainBusy?"运行中":(string.IsNullOrEmpty(trainStage)?"已保存":trainStage);
  conf.trainCurrentProject014=name;try{Directory.CreateDirectory(trainProjectRoot014);File.WriteAllText(Path.Combine(trainProjectRoot014,name+".json"),json.Serialize(p),new UTF8Encoding(false));}catch(Exception ex){error="保存项目文件失败: "+ex.Message;}save();
 }
 void NewProject014(){
  string n=askName014("新建训练项目","新训练项目");if(string.IsNullOrEmpty(n))return;
  conf.trainDataset="";conf.trainExp=n;conf.trainMode="single";conf.trainVersion="v2";conf.trainSr="40k";conf.trainUseF0=true;conf.trainEpochs=20;conf.trainBatch=4;conf.trainResume=true;SaveProject014(n);error="已新建训练项目: "+n;render();
 }
 void OpenProject014(string name){var p=conf.trainProjects014.FirstOrDefault(x=>x.name==name);if(p==null){error="训练项目不存在";return;}conf.trainCurrentProject014=name;conf.trainDataset=p.dataset;conf.trainExp=p.exp;conf.trainMode=p.mode;conf.trainVersion=p.version;conf.trainSr=p.sr;conf.trainUseF0=p.useF0;conf.trainEpochs=p.epochs;save();error="已打开项目: "+name;render();}
 void DuplicateProject014(){string n=askName014("复制项目配置",conf.trainCurrentProject014+" 副本");if(string.IsNullOrEmpty(n))return;SaveProject014(n);error="已复制项目配置: "+n;render();}
 void ExportProject014(){if(conf.trainProjects014.Count==0){error="没有可导出的训练项目";return;}var d=new Microsoft.Win32.SaveFileDialog{FileName="TimbreFacet-training-projects.json",Filter="训练配置|*.json"};if(d.ShowDialog()!=true)return;File.WriteAllText(d.FileName,json.Serialize(conf.trainProjects014),new UTF8Encoding(false));error="训练配置已导出";render();}
 void ImportProject014(){var d=new Microsoft.Win32.OpenFileDialog{Filter="训练配置|*.json"};if(d.ShowDialog()!=true)return;try{var items=json.Deserialize<List<TrainProject014>>(File.ReadAllText(d.FileName));foreach(var p in items){if(p==null||string.IsNullOrEmpty(p.name))continue;conf.trainProjects014.RemoveAll(x=>string.Equals(x.name,p.name,StringComparison.OrdinalIgnoreCase));conf.trainProjects014.Add(p);}save();error="已导入 "+items.Count+" 个训练项目";render();}catch(Exception ex){error="训练配置导入失败: "+ex.Message;render();}}
 void SetTrainResume014(bool resume){conf.trainResume=resume;save();render();}

 class DatasetSummary014{public int files,valid,corrupt,duplicates,speakers;public double total,validDur;public string rates="—",formats="—",channels="—";public bool silentSuspect;}
 DatasetSummary014 ScanDataset014(string dir,string mode){
  var s=new DatasetSummary014();if(string.IsNullOrEmpty(dir)||!Directory.Exists(dir))return s;
  var seen=new HashSet<string>();var speakers=new HashSet<string>();
  try{
   foreach(string f in Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories).Take(10000)){
    s.files++;string ext=Path.GetExtension(f).ToLowerInvariant();string rel=f.Substring(dir.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);if(rel.StartsWith(".")||rel.Contains("\\."))continue;
    s.formats=Add014(s.formats,ext);if(mode=="multi"){string first=rel.Split(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)[0];if(first!=rel)speakers.Add(first);}
    string key=new FileInfo(f).Length+"|"+Path.GetFileName(f).ToLowerInvariant();if(!seen.Add(key))s.duplicates++;
    if(ext==".wav"){try{using(var br=new BinaryReader(File.OpenRead(f))){string riff=new string(br.ReadChars(4));if(riff!="RIFF"){s.corrupt++;continue;}br.ReadInt32();br.ReadChars(8);br.ReadInt32();short fmt=br.ReadInt16();if(fmt!=1){s.corrupt++;continue;}short ch=br.ReadInt16();int rate=br.ReadInt32();br.ReadInt32();br.ReadInt16();short bits=br.ReadInt16();long dataSize=0;bool found=false;while(br.BaseStream.Position+8<=br.BaseStream.Length){string id=new string(br.ReadChars(4));int sz=br.ReadInt32();if(id=="data"){dataSize=sz;found=true;break;}br.BaseStream.Seek(sz+(sz&1),SeekOrigin.Current);}double dur=found&&rate>0&&ch>0?(double)dataSize/(rate*ch*Math.Max(1,bits/8)):0;s.total+=dur;if(dur>0.05){s.valid++;s.validDur+=dur;}else s.corrupt++;s.rates=Add014(s.rates,rate+":Hz");s.channels=Add014(s.channels,ch+"ch");}}catch{s.corrupt++;}}else{s.valid++;s.rates=Add014(s.rates,"非WAV");}
   }
  }catch(Exception ex){error="数据集扫描失败: "+ex.Message;}
  s.speakers=mode=="multi"?speakers.Count:1;if(s.valid==0&&s.files>0)s.silentSuspect=true;return s;
 }
 static string Add014(string cur,string v){if(cur=="—")return v;if((","+cur+",").Contains(","+v+","))return cur;return cur+", "+v;}
 F trainMonitor014(){
  var stage=T("",14,"primary",true);var epoch=T("",14);var time=T("",13,"sub");var lossText=T("",12,"sub");var lossChart=new TrainLossView014();
  trainMonitorRefresh014=delegate{
   if(!trainBusy)trainStart014=DateTime.MinValue;else if(trainStart014==DateTime.MinValue)trainStart014=DateTime.UtcNow;
   stage.Text="当前阶段: "+(string.IsNullOrEmpty(trainStage)?"等待开始":trainStage)+"  |  "+(trainBusy?"运行中":trainEpoch>0?"已结束":"未开始");
   epoch.Text="Epoch "+trainEpoch+" / "+Math.Max(1,conf.trainEpochs)+"  ·  "+trainEpochPercent+"%  ·  Step/真实日志 "+(trainLog??"").Length;
   var elapsed=trainStart014==DateTime.MinValue?TimeSpan.Zero:DateTime.UtcNow-trainStart014;time.Text="已运行 "+elapsed.ToString(@"hh\:mm\:ss");
   if(trainEpoch>0&&elapsed.TotalSeconds>5){double per=elapsed.TotalSeconds/trainEpoch;time.Text+="  ·  每轮均值 "+per.ToString("0.0")+" s  ·  预计剩余 "+TimeSpan.FromSeconds(per*Math.Max(0,conf.trainEpochs-trainEpoch)).ToString(@"hh\:mm\:ss");}else{time.Text+="  ·  预计剩余: 暂不可用（样本不足）";}
   using(var p=Process.GetCurrentProcess())time.Text+="  ·  内存 "+Math.Round(p.WorkingSet64/1048576.0)+" MB  ·  CPU "+Math.Round(p.TotalProcessorTime.TotalSeconds,1)+" s累计";
   time.Text+="  ·  GPU/显存: 不可用（本机未提供此遥测接口）";
   lossChart.UpdateLines(trainLog??"");lossText.Text="Loss 曲线（来自 worker 实际日志；不同损失分色）: "+lossChart.Summary();
  };
  lossChart.Height=120;var canvas=box(stack(title("训练监控（真实数据）"),gap(6),stage,epoch,time,lossText,lossChart),"card",12);
  return canvas;
 }
 DateTime trainStart014=DateTime.MinValue;
 F trainWorkbench014(){
  string ds=conf.trainDataset??"";var summary=trainBusy?new DatasetSummary014():ScanDataset014(ds,conf.trainMode);
  string current=string.IsNullOrEmpty(conf.trainCurrentProject014)?"未保存项目":conf.trainCurrentProject014;
  var projCombo=combo(conf.trainProjects014.Select(x=>x.name).DefaultIfEmpty("").ToArray(),conf.trainProjects014.Any(x=>x.name==conf.trainCurrentProject014)?conf.trainCurrentProject014:(conf.trainProjects014.Count>0?conf.trainProjects014[0].name:""),s=>{if(!string.IsNullOrEmpty(s))OpenProject014(s);});
  var top=box(stack(title("训练项目管理"),gap(8),row("* 8 * 8 * 8 * 8 * 8 *",projCombo,null,btn("新建项目",NewProject014,"accent"),null,btn("保存项目",delegate{if(string.IsNullOrEmpty(conf.trainCurrentProject014))NewProject014();else SaveProject014(conf.trainCurrentProject014);}),null,btn("复制配置",DuplicateProject014),null,btn("导出配置",ExportProject014),null,btn("导入配置",ImportProject014)),
   gap(6),row("* 8 * 8 * 8 * 8 *",btn("继续训练",delegate{SetTrainResume014(true);},"accent"),null,btn("从头训练",delegate{SetTrainResume014(false);}),null,btn("开始训练",trainBusy?(Action)null:(Action)startTraining,"main"),null,btn("取消训练",trainBusy?(Action)stopTraining:null),null,btn("打开项目目录",delegate{try{Directory.CreateDirectory(trainProjectRoot014);Process.Start("explorer.exe","\""+trainProjectRoot014+"\"");}catch{}})),
   gap(6),wrapNote("当前项目: "+current+"  ·  实验名: "+(string.IsNullOrEmpty(conf.trainExp)?"未填写":conf.trainExp)+"  ·  续训方式: "+(conf.trainResume?"继续训练":"从头训练")+"  ·  项目配置另存于文档目录 TrainingProjects；不会修改原始数据集。")),"card",12);
  var projRows=new StackPanel();
  foreach(var p in conf.trainProjects014.OrderByDescending(x=>x.modified).Take(6)){var q=p;projRows.Children.Add(btn(row("* 80 70 70 110",T(DisplayName014Train(q.name),13,"ink",true),T(q.version+" / "+q.sr,12,"sub"),T(q.epochs+" 轮",12,"sub"),T(q.status,12,"sub"),T(new DateTime(q.modified).ToString("MM-dd HH:mm"),12,"sub")),delegate{OpenProject014(q.name);},q.name==conf.trainCurrentProject014?"selected":"plain"));}
  if(projRows.Children.Count==0)projRows.Children.Add(wrapNote("暂无训练项目；点击「新建项目」创建。项目列表显示名称、版本/采样率、训练轮数、状态、最后修改时间。"));
  var projects=box(stack(title("项目列表"),gap(4),projRows),"card",12);
  F steps=FStep014("创建项目",!string.IsNullOrEmpty(conf.trainCurrentProject014)||!string.IsNullOrEmpty(conf.trainExp),trainBusy&&string.IsNullOrEmpty(trainStage));
  F steps2=FStep014("导入数据集",!string.IsNullOrEmpty(ds)&&Directory.Exists(ds),trainBusy&&(trainStage??"").Contains("预"));
  F steps3=FStep014("数据集预检",summary.files>0&&summary.corrupt==0,false);
  F steps4=FStep014("音频预处理",Contains014(trainStage,"预处理")||Contains014(trainLog,"preprocess"),StringContains014(trainStage,"preprocess")||StringContains014(trainStage,"预处理")); 
  F steps5=FStep014("F0 与特征提取",Contains014(trainStage,"特征")||Contains014(trainLog,"extract"),StringContains014(trainStage,"extract")||StringContains014(trainStage,"特征")); 
  F steps6=FStep014("训练模型",Contains014(trainStage,"训练")&&!trainBusy||trainEpoch>0,trainBusy&&((trainStage??"").Contains("训练")||(trainStage??"").Contains("epoch")));
  F steps7=FStep014("构建索引",Contains014(trainLog,"index")||Contains014(trainStage,"索引"),trainBusy&&((trainStage??"").Contains("索引")||(trainStage??"").Contains("index")));
  F steps8=FStep014("导出及试听",Contains014(trainLog,"导出")||Contains014(trainLog,"export"),trainBusy&&((trainStage??"").Contains("导出")||(trainStage??"").Contains("export")));
  var flow=box(stack(title("分阶段训练流程（状态来自实际 worker/日志；未开始/运行中/已完成/失败/已取消）"),gap(4),row("* 8 * 8 * 8 *",steps,null,steps2,null,steps3,null,steps4),gap(4),row("* 8 * 8 * 8 *",steps5,null,steps6,null,steps7,null,steps8),gap(6),btn("查看当前产物/打开实验目录",(Action)openTrainingFolder)),"card",12);
  var stats=box(stack(title("数据集页面（只读扫描，不修改原始数据）"),gap(5),T(ds==""?"未选择数据集目录":ds,12,"sub"),
   row("* 8 * 8 *",T("文件 "+summary.files+"  ·  有效 "+summary.valid+"  ·  损坏 "+summary.corrupt,13),null,T("总时长 "+summary.total.ToString("0.0")+" s  ·  有效时长 "+summary.validDur.ToString("0.0")+" s",13),null,T("说话人 "+summary.speakers+"  ·  重复可疑 "+summary.duplicates,13)),
   row("* 8 *",T("采样率 "+summary.rates+"  ·  格式 "+summary.formats+"  ·  声道 "+summary.channels,12,"sub"),null,T(summary.silentSuspect?"静音/无效可疑文件":conf.trainMode=="multi"?"多说话人：保留目录命名与手工清单":"单说话人",12,summary.silentSuspect?"bad":"sub")),
   wrapNote("多说话人目录规则：子文件夹命名 名称_ID_重复次数（ID 0–109，重复次数正整数）；手工清单保留在下方原训练页。静音检测为轻量可疑提示，不替代上游预处理。")),"card",12);
  var logControl=box(stack(title("训练日志工具"),gap(6),row("* 8 * 8 * 8 * 8 *",btn(conf.trainLogPause014?"继续自动滚动":"暂停滚动",delegate{conf.trainLogPause014=!conf.trainLogPause014;save();render();}),null,btn("复制全部日志",delegate{try{Clipboard.SetText(trainLog??"");error="日志已复制";}catch(Exception ex){error=ex.Message;}render();}),null,btn("导出日志",delegate{var d=new Microsoft.Win32.SaveFileDialog{FileName="TimbreFacet-training.log",Filter="日志|*.log;*.txt"};if(d.ShowDialog()==true)File.WriteAllText(d.FileName,trainLog??"",new UTF8Encoding(false));}),null,btn("仅错误/警告",delegate{conf.trainLogFilter014=conf.trainLogFilter014==0?1:0;if(trainLogBox!=null){trainLogBox.Text=conf.trainLogFilter014==1?FilterLog014(trainLog??""):(trainLog??"");}save();render();}),null,btn("显示完整日志",delegate{conf.trainLogFilter014=0;if(trainLogBox!=null)trainLogBox.Text=trainLog??"";save();render();}))),"card",12);
  var monitor=trainMonitor014();
  var existing=trainPage();
  return stack(top,gap(),projects,gap(),flow,gap(),stats,gap(),monitor,gap(),logControl,gap(),existing);
 }
 static string DisplayName014Train(string s){return s??"";}
 static bool Contains014(string s,string v){return !string.IsNullOrEmpty(s)&&s.IndexOf(v,StringComparison.OrdinalIgnoreCase)>=0;}
 static bool StringContains014(string s,string v){return Contains014(s,v);}
 static string FilterLog014(string s){return string.Join("\r\n",(s??"").Split('\n').Where(x=>x.IndexOf("error",StringComparison.OrdinalIgnoreCase)>=0||x.IndexOf("fail",StringComparison.OrdinalIgnoreCase)>=0||x.IndexOf("失败",StringComparison.OrdinalIgnoreCase)>=0||x.IndexOf("警告",StringComparison.OrdinalIgnoreCase)>=0||x.IndexOf("warning",StringComparison.OrdinalIgnoreCase)>=0).ToArray());}
 F FStep014(string name,bool done,bool running){string st=running?"运行中":done?"已完成":"未开始";return btn(name+"\n"+st,null,st=="已完成"?"selected":"plain");}
}
class TrainLossView014:FrameworkElement {
 readonly List<float> disc=new List<float>(),gen=new List<float>(),fm=new List<float>(),mel=new List<float>();
 public void UpdateLines(string log){
  disc.Clear();gen.Clear();fm.Clear();mel.Clear();if(string.IsNullOrEmpty(log))return;
  foreach(Match m in Regex.Matches(log,@"loss_([a-z]+)\s*[:=]\s*([-0-9.eE]+)")){float v;if(!float.TryParse(m.Groups[2].Value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v))continue;string k=m.Groups[1].Value.ToLowerInvariant();if(k=="disc"||k=="d")disc.Add(v);else if(k=="gen"||k=="g")gen.Add(v);else if(k=="fm")fm.Add(v);else if(k=="mel")mel.Add(v);if(disc.Count>600)disc.RemoveAt(0);if(gen.Count>600)gen.RemoveAt(0);if(fm.Count>600)fm.RemoveAt(0);if(mel.Count>600)mel.RemoveAt(0);}
  InvalidateVisual();
 }
 public string Summary(){return "loss_disc="+disc.Count+" 点  loss_gen="+gen.Count+" 点  loss_fm="+fm.Count+" 点  loss_mel="+mel.Count+" 点";}
 protected override void OnRender(DrawingContext dc){double w=ActualWidth>0?ActualWidth:600,h=ActualHeight>0?ActualHeight:120;dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(16,21,34)),null,new Rect(0,0,w,h));if(disc.Count==0&&gen.Count==0&&fm.Count==0&&mel.Count==0){return;}var all=disc.Concat(gen).Concat(fm).Concat(mel).ToArray();float lo=all.Min(),hi=all.Max();if(hi-lo<1e-6)hi=lo+1;Action<List<float>,Brush> draw=delegate(List<float> a,Brush b){if(a.Count<2)return;var pen=new Pen(b,1.3);for(int i=1;i<a.Count;i++){double x0=(i-1)*(w-8)/Math.Max(1,a.Count-1)+4,x1=i*(w-8)/Math.Max(1,a.Count-1)+4;double y0=h-6-(a[i-1]-lo)/(hi-lo)*(h-16),y1=h-6-(a[i]-lo)/(hi-lo)*(h-16);dc.DrawLine(pen,new Point(x0,y0),new Point(x1,y1));}};draw(disc,Brushes.DeepSkyBlue);draw(gen,Brushes.OrangeRed);draw(fm,Brushes.MediumSeaGreen);draw(mel,Brushes.Goldenrod);}
}
