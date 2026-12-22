using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Runtime.InteropServices;
using F=System.Windows.FrameworkElement;
partial class MainWindow {
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int configureV2(float[] p,int count,float[] id,string index);
 readonly string rootDir=AppDomain.CurrentDomain.BaseDirectory;
 bool expanded,solo;
 int tab;
 TextBlock runtimeLabel;
 string kind{get{return aiMode?"RVC":"DSP";}}
 bool validId(Mix m){return m!=null&&m.id!=null&&m.id.Length==256&&m.id.All(x=>Math.Abs(x)<10000)&&m.id.Any(x=>x!=0);}
 bool restart(Mix other){return new[]{18,19,23,24,25}.Any(i=>mix.k[i]!=other.k[i]);}
 string engineInfo(){
  if(externalRvcActive)return "RVC 原窗独立管理";
  if(!aiMode)return "基础调音（免模型旁路） · "+(running?((metrics[2]).ToString("0.00")+" ms 内部"):"未启动");
  if(!running)return kind+" · 未启动";
  if(aiMode&&phase<3)return kind+" · 预热中，静音";
  return kind+(aiMode?gpuActive()!=0?" · GPU ":" · CPU ":" · ")+(aiMode?workerMs:metrics[2]).ToString("0.00")+" ms 内部";
 }
 F dial(string caption,float value,double min,double max,float reset,string unit,Action<float> write,bool small=false,bool whole=false){
  double step=whole?1:(max-min<=1?.01:.1);
  var s=new Slider{Minimum=min,Maximum=max,Value=value,SmallChange=step,LargeChange=whole?5:step*10,TickFrequency=step,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
  var t=new TextBox{Text=value.ToString("0.##"),Height=29,FontSize=14,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Background=color("field"),Foreground=color("ink"),BorderBrush=color("line"),CaretBrush=color("primary")};
  bindNumber084(t,s,"0.##",caption+" "+unit);
  s.ValueChanged+=delegate{write((float)s.Value);};
  s.MouseDoubleClick+=delegate{s.Value=reset;};
  var resetBtn=btn("↺",()=>{s.Value=reset;});resetBtn.MinHeight=28;resetBtn.Height=28;resetBtn.Padding=new Thickness(0);
  resetBtn.ToolTip="恢复 "+reset+" "+unit;t.ToolTip=min+" ～ "+max+" "+unit;
  F input=styleInput084(s,caption,reset);
  return row(small?"68 * 5 48 4 26":"114 * 10 62 54 31",T(caption,small?14:15),input,null,t,small?null:pad(T(unit,13,"sub"),5),resetBtn);
 }
 F knob(string name,int lo,int hi,int i,string unit,bool small=false,bool whole=false){
  var k=mix.k;return dial(name,k[i],lo,hi,new Mix().k[i],unit,x=>{k[i]=x;syncMix();},small,whole);
 }
 F flag(string text,int i){
  bool on=mix.k[i]!=0;
  return btn(text+(on?"  ✓":"  关"),()=>{mix.k[i]=on?0:1;syncMix();render();},on?"selected":"");
 }
 void validatePreset(Preset p){
  if(p==null||(p.schemaVersion!=1&&p.schemaVersion!=2)||!new[]{"DSP","RVC"}.Contains(p.engine))throw new Exception("预设版本或引擎不支持");
  migrateMix(p.mix);
  validateMix(p.mix);
  if(p.engine=="DSP"&&(p.values==null||p.values.Length!=7||!p.values.Select((x,i)=>x>=new[]{-12,-8,0,0,0,-18,0}[i]&&x<=new[]{12,8,100,1,1,18,1}[i]).All(x=>x)))throw new Exception("DSP 参数错误");
 }
 void validateMix(Mix m){
  if(m==null||m.k==null)throw new Exception("参数或音色特征格式错误");
  migrateMix(m);
  normalizeMix(m);
  if(m.k.Length!=29||(m.id!=null&&!validId(m)))throw new Exception("参数或音色特征格式错误");
  int[] lo={0,0,-18,0,-12,-12,-12,0,-80,0,-48,1,0,-18,-8,0,-80,-80,0,1,250,0,0,2,1,0,0,0,0};
  int[] hi={1,1,12,1,12,12,12,1,-15,1,-3,12,1,0,8,100,0,0,2,12,605,5,100,10,3,200,50,1000,65536};
  for(int i=0;i<29;i++)if(!(m.k[i]>=lo[i]&&m.k[i]<=hi[i]))throw new Exception("参数越界");
  foreach(int i in new[]{0,1,3,7,9,12,18,19,20,21,23,24,25,26,27,28})if(m.k[i]!=Math.Round(m.k[i]))throw new Exception("整数参数无效");
 }
 static void migrateMix(Mix m){
  if(m==null||m.k==null)return;
  if(m.k.Length==26){var a=new float[29];Array.Copy(m.k,a,26);a[26]=50;a[27]=0;a[28]=0;m.k=a;}
 }
 void normalizeMix(Mix m){
  if(m==null||m.k==null||m.k.Length<29)return;
  bool changed=false;
  foreach(int i in new[]{21,26,27,28}){
   float r=(float)Math.Round(m.k[i]);
   if(Math.Abs(m.k[i]-r)<=1e-3f&&m.k[i]!=r){m.k[i]=r;changed=true;}
  }
  if(m.k[26]<0)m.k[26]=0;else if(m.k[26]>50)m.k[26]=50;
  if(m.k[27]<0)m.k[27]=0;else if(m.k[27]>1000)m.k[27]=1000;
  if(m.k[28]<0)m.k[28]=0;else if(m.k[28]>65536)m.k[28]=0;
  if(changed){try{note("normalizeMix: rounded k[21/26/27/28] tolerance 1e-3");}catch{}}
 }
 Preset portablePreset(bool include){
  var p=new Preset{schemaVersion=2,engine=aiMode?"RVC":"DSP",modelId=aiMode?(string.IsNullOrEmpty(conf.modelDir)?"@SHARED":conf.modelDir):"DSP-48k",
   mic=mic==null?conf.current.mic??"":mic.id,head=head==null?conf.current.head??"":head.id,output=dest==null?conf.current.output??"":dest.id,
   mix=cloneMix(mix),values=aiMode?null:(float[])val.Clone()};
  if(aiMode){p.mix.dir=conf.modelDir;p.mix.index=mix.index;}
  return p;
 }
 F noise(int i,string name){return noiseFor(mix,i,name);}
 F noiseFor(Mix m,int i,string name){
  var k=m.k;bool on=k[i]!=0;
  return row("146 14 *",btn(name+(on?" ✓":" 关"),()=>{k[i]=on?0:-48;syncMix();render();},on?"selected":""),null,
   on?dial("衰减阈值",k[i],-80,-15,-48,"dB",x=>{k[i]=x;syncMix();}):T("低电平扩展 · 已旁路",14,"sub"));
 }
 F processors(bool showNoise=true){
  return row("* 14 *",
   box(stack(row("* 118",title("变声后 · 三段 EQ"),flag("均衡器",3)),line(),knob("低频",-12,12,4,"dB"),knob("中频",-12,12,5,"dB"),knob("高频",-12,12,6,"dB"),gap(),showNoise?noise(16,"输入降噪"):null,gap(),showNoise?noise(17,"输出降噪"):null)),null,
   box(stack(title("动态处理 · 变声后"),line(),row("* 8 * 8 *",flag("噪声门",7),null,flag("压缩",9),null,flag("限幅",12)),gap(),knob("门限",-80,-15,8,"dB"),knob("压缩阈值",-48,-3,10,"dB"),knob("压缩比",1,12,11,"×"),knob("限幅上限",-18,0,13,"dB"))));
 }
}
