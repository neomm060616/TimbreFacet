using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;
using V=System.Windows.VerticalAlignment;

// 0.1.4-alpha.2: realtime studio home (three modes), parameter safety, and
// preset management. Every control writes the same Mix/Config objects used by
// the native engine; there are no simulated meters or fake progress values.
partial class Config {
 public List<string> favoriteVoices014=new List<string>();
 public List<int> lockedParams014=new List<int>();
 public Mix abMix014=null;
 public string abName014="";
 public Dictionary<string,string> presetModels014=new Dictionary<string,string>();
}

partial class MainWindow : Window {
 readonly Stack<string> undo014=new Stack<string>();
 readonly Stack<string> redo014=new Stack<string>();
 bool studioKeys014;
 Mix historyMix014;
 string historyContext014;
 void checkHistoryContext014(){
  var current=mix;
  string scope=(aiMode?"RVC":"DSP")+"|"+current.dir+"|"+current.speakerId+"|"+current.index;
  if(ReferenceEquals(historyMix014,current)&&historyContext014==scope)return;
  historyMix014=current;historyContext014=scope;
  undo014.Clear();redo014.Clear();
 }
 readonly List<Action> studioUpdates014=new List<Action>();

 void installStudio014(){
  if(studioKeys014)return;studioKeys014=true;
  PreviewKeyDown+=delegate(object s,KeyEventArgs e){
   if(e.Handled||page!=0||Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase||Keyboard.FocusedElement is PasswordBox)return;
   if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.Z){Undo014();e.Handled=true;return;}
   if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.Y){Redo014();e.Handled=true;return;}
  };
 }
 void CopyMix014(Mix dst,Mix src){
  if(dst==null||src==null)return;
  dst.input=src.input;dst.send=src.send;dst.ear=src.ear;dst.pitch=src.pitch;dst.gate=src.gate;dst.chunk=src.chunk;dst.blend=src.blend;
  dst.dir=src.dir??"";dst.index=src.index??"";dst.speakerId=src.speakerId;dst.speakerModel=src.speakerModel??"";
  dst.id=src.id==null?null:(float[])src.id.Clone();dst.k=src.k==null?new Mix().k:(float[])src.k.Clone();
 }
 void PushUndo014(){
  checkHistoryContext014();
  string now=json.Serialize(mix);
  if(undo014.Count==0||undo014.Peek()!=now)undo014.Push(now);
  while(undo014.Count>60){var a=undo014.ToArray();undo014.Clear();for(int i=a.Length-2;i>=0;i--)undo014.Push(a[i]);}
  redo014.Clear();
 }
 void Restore014(string state){
  try{var m=json.Deserialize<Mix>(state);CopyMix014(mix,m);syncMix();save();render();}catch(Exception e){error="撤销/重做失败: "+e.Message;render();}
 }
 void Undo014(){
  checkHistoryContext014();
  if(undo014.Count==0){error="没有可撤销的参数变更";return;}
  string now=json.Serialize(mix);redo014.Push(now);Restore014(undo014.Pop());error="";
 }
 void Redo014(){
  checkHistoryContext014();
  if(redo014.Count==0){error="没有可重做的参数变更";return;}
  string now=json.Serialize(mix);undo014.Push(now);Restore014(redo014.Pop());error="";
 }
 bool IsLocked014(int i){return conf.lockedParams014.Contains(i);}
 F lock014(int i){
  bool on=IsLocked014(i);
  var glyph=icon(on?"param.lock":"param.unlock",on?"primary":"sub");glyph.Width=glyph.Height=15;
  var b=btn(glyph,delegate{if(on)conf.lockedParams014.Remove(i);else conf.lockedParams014.Add(i);save();render();},on?"selected":"plain");
  b.MinHeight=26;b.Height=26;b.Padding=new Thickness(2);b.Width=28;b.ToolTip=on?"已锁定：参数修改不会写入引擎，点击解锁":"点击锁定参数";
  System.Windows.Automation.AutomationProperties.SetName(b,"锁定 "+i);return b;
 }
 F param014(int i,string caption,double lo,double hi,string unit,bool whole=false,bool small=true){
  F ctl=dial(caption,mix.k[i],lo,hi,new Mix().k[i],unit,delegate(float x){
   if(IsLocked014(i))return;
   PushUndo014();mix.k[i]=x;if(aiMode)syncMix();else apply();
  },small,whole);
  ctl.IsEnabled=!IsLocked014(i);
  return row("* 6 28",ctl,null,lock014(i));
 }
 F value014(string caption,float current,double lo,double hi,string unit,Action<float> write,bool whole=false){
  return dial(caption,current,lo,hi,0,unit,delegate(float x){PushUndo014();write(x);},false,whole);
 }

 // ---- three realtime display modes -------------------------------------
 F studioCard014(string caption,string value,string sub){
  var card=box(stack(T(caption,12,"sub"),gap(4),T(value,15,"ink",true),gap(2),T(sub,12,"sub")),"card",12);
  card.ToolTip=caption+" · "+value+" · "+sub;return card;
 }
 F studioControlBar014(){
  var run=btn(running?"停止变声":"开始变声",delegate{if(!running&&!needScan)selectEngine(true);toggle();},"main");run.Height=46;run.MinWidth=132;
  var mute=btn(muted?"解除静音":"全局静音",delegate{muted=!muted;if(muted)lockSend("");apply();render();},muted?"selected":"");mute.IsEnabled=running;
  var listen=listenButton();
  var recBtn=btn(rec?"停止录音":"开始录音",recordToggle,rec?"selected":"");recBtn.IsEnabled=running;
  var send=btn(sendMuted?"开启外发":"关闭外发",sendSwitch,sendMuted?"selected":"");send.IsEnabled=running&&hasSend()&&!externalRvcActive;
  var estop=btn(emergency?"解除急停":"外发急停",delegate{emergencyAction(emergency);},"danger");
  return box(row("132 8 * 8 * 8 * 8 * 8 *",run,null,mute,null,listen,null,recBtn,null,send,null,estop),"card",10);
 }
 F studioStandard014(){
  installStudio014();studioUpdates014.Clear();checkHistoryContext014();
  string devIn=mic==null?"未选择":mic.name;
  string devOut=dest==null?"未选择":dest.name;
  string compute=running?(aiMode?(gpuActive()!=0?"DirectML GPU":"CPU"):"CPU / DSP"):"不可用（引擎未启动）";
  var header=box(row("* 8 * 8 * 8 *",
   studioCard014("音频输入设备",devIn,"当前麦克风"),
   null,studioCard014("音频输出设备",devOut,viaMixer?"Voicemeeter 路由":routed?"虚拟输出 / 监听":"本机输出"),
   null,studioCard014("当前计算设备",compute,"由实际引擎状态读取"),
   null,studioCard014("引擎状态",kind+" · "+(missingEngine()!=""?"模型缺失":running?"运行中":"待启动"),"停止后更换模型/设备")),"card",8);
  // Current voice card (real model/library state, speaker index binding).
  var modelName=aiMode?conf.aiName:conf.selected;
  var cover=new Border{Height=112,CornerRadius=new CornerRadius(10),Background=color("tint"),Child=pad(T(string.IsNullOrEmpty(modelName)?"TF":modelName.Substring(0,1).ToUpperInvariant(),44,"primary",true),0,18,0,0)};
  var fav=btn(conf.favoriteVoices014.Contains(modelName)?"★ 已收藏":"☆ 收藏",delegate{
   if(conf.favoriteVoices014.Contains(modelName))conf.favoriteVoices014.Remove(modelName);else conf.favoriteVoices014.Add(modelName);
   save();render();},conf.favoriteVoices014.Contains(modelName)?"selected":"");
  var names=sharedModelNames().ToList();
  Action<int> step=delegate(int d){if(names.Count==0){error="共享模型库没有可用音色";render();return;}int at=names.IndexOf(modelName);if(at<0)at=0;selectSharedModel(names[(at+d+names.Count)%names.Count]);};
  var compare=btn(raw?"结束原声对比":"按住对比原声",delegate{});compare.IsEnabled=listening;
  compare.PreviewMouseLeftButtonDown+=delegate{raw=true;apply();};
  compare.PreviewMouseLeftButtonUp+=delegate{raw=false;apply();};
  compare.LostMouseCapture+=delegate{raw=false;apply();};
  F left=box(stack(title("当前音色"),gap(10),cover,gap(10),T(modelName,22,"ink",true),gap(4),T(aiMode?"RVC · "+kind:"DSP 直通",13,"sub"),gap(8),speakerPicker(false),gap(8),
    row("* 8 *",btn("上一个",delegate{step(-1);}),null,btn("下一个",delegate{step(1);})),
    row("* 6 *",fav,null,btn("打开音色库",()=>go(6),"accent")),gap(6),compare,gap(4),T("当前模型目录  "+modelDir,12,"sub")),"card",14);
  // Quick parameters and presets (all writes go through real Mix/Config).
  string currentVoice=aiMode?conf.aiName:conf.selected;
  var voiceNames=conf.voices.Keys.OrderBy(x=>x).ToList();if(!voiceNames.Contains("默认音色"))voiceNames.Insert(0,"默认音色");
  var presetCombo=combo(voiceNames,voiceNames.Contains(currentVoice)?currentVoice:"默认音色",delegate(string s){if(aiMode)voice(s);else choose(s);});
  var quick=stack(
   title("常用调节参数"),gap(8),
   param014(2,"输出音量",-18,12,"dB"),
   value014("音高偏移",mix.pitch,-24,24,"半音",delegate(float x){mix.pitch=x;syncMix();},true),
   value014("输入音量",mix.input,-24,12,"dB",delegate(float x){mix.input=x;syncMix();}),
   value014("共振峰",mix.k[14],-8,8,"半音",delegate(float x){mix.k[14]=x;syncMix();}),
   noiseFor(mix,16,"输入降噪"),
   gap(6),T("常用效果预设（按模型记录）",13,"sub"),gap(4),
   row("* 8 100",presetCombo,null,btn("恢复默认",delegate{if(aiMode)voice("默认音色");else choose("自然男声");},"accent")),
   gap(6),new WrapPanel{Children={btn("另存预设",savePresetDialog014),btn("重命名",renamePreset014),btn("复制",duplicatePreset014),btn("删除",deletePreset014),btn("导入",importPreset014),btn("导出",exportPreset014),btn("A/B 存",saveAB014),btn("A/B 切换",swapAB014),btn("撤销",Undo014),btn("重做",Redo014)}},
   gap(4),T(conf.abMix014==null?"A/B 未保存":"A/B 已保存 · 模型 "+conf.abName014,12,"sub"));
  F right=box(quick,"card",14);
  // Real level meters and real processing time; do not invent latency/GPU%.
  levels=new Border[2];perc=new TextBlock[2];
  latency=T("未测量",15);perf=T("",13,"sub");clock=T("",16,"sub");
  var meters=box(stack(title("音频可视化 · 输入 / 输出电平"),gap(10),meter(0),gap(8),meter(1),line(),
   row("* 130",label("metrics.latency","当前处理耗时（单块内部）"),latency),perf,
   T("处理耗时不是端到端延迟；端到端延迟需按实际设备链路测量。",12,"sub"),gap(8),analysisPanel014()),"card",14);
  var body=stack(header,gap(12),row("* 8 *",left,null,right),gap(12),meters,gap(12),studioControlBar014());
  return body;
 }
 F studioSimple014(){
  installStudio014();checkHistoryContext014();
  string devIn=mic==null?"未选择":mic.name;string devOut=dest==null?"未选择":dest.name;
  var modelList=sharedModelNames().ToList();if(modelList.Count==0)modelList.Add(conf.aiName);
  var model=combo(modelList,modelList.Contains(conf.aiName)?conf.aiName:modelList[0],delegate(string s){selectSharedModel(s);});
  return stack(box(row("* 8 * 8 *",studioCard014("输入",devIn,"麦克风"),null,studioCard014("输出",devOut,"监听 / 虚拟输出"),null,studioCard014("引擎",kind,running?"运行中":"待启动")),"card",10),gap(12),
   box(stack(title("简洁模式"),gap(10),row("88 8 * 8 100",T("当前音色",14,"sub"),null,model,null,btn("音色库",()=>go(6),"accent")),gap(10),
    value014("音高偏移",mix.pitch,-24,24,"半音",delegate(float x){mix.pitch=x;syncMix();},true),gap(8),
    T("展开高级设置可调共振峰、检索、保护和算法。",13,"sub")),"card",14),gap(12),studioControlBar014());
 }
 F studioExpert014(){
  var standard=studioStandard014();
  return stack(standard,gap(12),box(stack(title("专家参数 · 高级调音与后端"),gap(8),rvcControls(),gap(10),processors(false)),"card",14));
 }

 // ---- preset CRUD / import / export / A-B -----------------------------
 string askName014(string titleText,string initial){
  string result=null;var w=new Window{Owner=this,Title=titleText,Width=420,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=color("card"),Foreground=color("ink"),ResizeMode=ResizeMode.NoResize,Resources=Resources};
  var n=new TextBox{Text=initial,FontSize=17,Height=38,MaxLength=40,Margin=new Thickness(0,10,0,12)};
  n.LostFocus+=delegate{n.SelectAll();};
  var ok=btn("确定",delegate{result=(n.Text??"").Trim();if(result=="") {return;}w.DialogResult=true;w.Close();},"main");ok.IsDefault=true;
  var cancel=btn("取消",delegate{w.Close();});cancel.IsCancel=true;
  w.Content=pad(stack(T(titleText),n,row("* 8 *",cancel,null,ok)),22);w.ShowDialog();return result;
 }
 void savePreset014(string name){
  if(string.IsNullOrEmpty(name)||name=="默认音色"){error="预设名称无效";return;}
  if(conf.voices.ContainsKey(name)&&name!=conf.aiName&&!confirm014("覆盖同名预设 "+name+"？","保存预设"))return;
  conf.voices[name]=cloneMix(conf.ai);conf.aiName=name;conf.presetModels014[name]=modelDir;save();error="";render();
 }
 void savePresetDialog014(){
  string n=askName014("保存预设","我的预设");if(n!=null)savePreset014(n);
 }
 void renamePreset014(){
  string old=conf.aiName;if(old=="默认音色"||!conf.voices.ContainsKey(old)){error="请选择已保存的自定义预设";render();return;}
  string n=askName014("重命名预设",old);if(n==null||n==old)return;if(n=="默认音色"||conf.voices.ContainsKey(n)){error="预设名称已存在或无效";render();return;}
  conf.voices[n]=conf.voices[old];conf.voices.Remove(old);
  if(conf.presetModels014.ContainsKey(old)){conf.presetModels014[n]=conf.presetModels014[old];conf.presetModels014.Remove(old);}
  if(conf.abName014==old)conf.abName014=n;conf.aiName=n;save();error="";render();
 }
 void duplicatePreset014(){
  string baseName=conf.aiName=="默认音色"?"我的预设":conf.aiName;string n=baseName;int i=2;
  while(conf.voices.ContainsKey(n)){n=baseName+" 副本"+(i==2?"":i.ToString());i++;}
  conf.voices[n]=cloneMix(conf.ai);conf.presetModels014[n]=modelDir;conf.aiName=n;save();error="";render();
 }
 void deletePreset014(){
  string n=conf.aiName;if(n=="默认音色"||!conf.voices.ContainsKey(n)){error="默认预设不可删除";render();return;}
  if(!confirm014("删除预设 "+n+"？","删除预设"))return;
  conf.voices.Remove(n);conf.presetModels014.Remove(n);conf.favoriteVoices014.Remove(n);conf.aiName="默认音色";voice("默认音色");error="";save();render();
 }
 void exportPreset014(){
  if(aiMode&&!conf.voices.ContainsKey(conf.aiName)){error="请先另存自定义预设再导出";render();return;}
  var d=new Microsoft.Win32.SaveFileDialog{FileName=conf.aiName+".tfpreset.json",Filter="TimbreFacet 预设|*.tfpreset.json;*.json"};
  if(d.ShowDialog()!=true)return;
  var payload=new Dictionary<string,object>{{"schemaVersion",2},{"name",conf.aiName},{"model",modelDir},{"mix",cloneMix(conf.ai)}};
  File.WriteAllText(d.FileName,json.Serialize(payload),new System.Text.UTF8Encoding(false));
  error="预设已导出: "+Path.GetFileName(d.FileName);render();
 }
 void importPreset014(){
  var d=new Microsoft.Win32.OpenFileDialog{Filter="TimbreFacet 预设|*.tfpreset.json;*.json"};
  if(d.ShowDialog()!=true)return;
  try{
   var data=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(d.FileName));
   string n=Convert.ToString(data["name"]);if(string.IsNullOrEmpty(n))n=Path.GetFileNameWithoutExtension(d.FileName);
   var m=json.Deserialize<Mix>(json.Serialize(data["mix"]));validateMix(m);
   if(conf.voices.ContainsKey(n)&&!confirm014("覆盖同名预设 "+n+"？","导入预设"))return;
   conf.voices[n]=m;if(data.ContainsKey("model"))conf.presetModels014[n]=Convert.ToString(data["model"]);save();error="已导入预设: "+n;render();
  }catch(Exception ex){error="预设导入失败: "+ex.Message;render();}
 }
 void saveAB014(){conf.abMix014=cloneMix(conf.ai);conf.abName014=conf.aiName;save();error="已保存 A/B 对比基准";render();}
 void swapAB014(){
  if(conf.abMix014==null){error="请先保存 A/B 对比基准";render();return;}
  if(running&&(restart(conf.abMix014)||conf.abMix014.dir!=conf.modelDir||conf.abMix014.index!=mix.index)){error="A/B 参数包含需要重启引擎/模型的变更，请先停止变声";render();return;}
  var current=cloneMix(mix);CopyMix014(mix,conf.abMix014);conf.abMix014=current;syncMix();save();error="已切换到 A/B 另一组参数";render();
 }
}
