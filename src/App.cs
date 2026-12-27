using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using F=System.Windows.FrameworkElement;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
using Forms=System.Windows.Forms;
class Preset {
 public float[] values;
 public Mix mix=new Mix();
 public string mic,output,head,engine="RVC",modelId=null,featureKey=null,indexId=null;
 public int schemaVersion=1;
}
partial class Config {
 public bool dark=false;
 public int palette;
 public string resource082="";
 public bool studioLive,studioAnalysis;
 public Mix ai=new Mix();
 public string aiName="默认音色";
 public Dictionary<string,Mix> voices=new Dictionary<string,Mix>();
 public string modelDir="",publishId="",inferInput="",inferOutput="";
 public int inferResample=0;
 public string trainDataset="",trainExp="",trainF0="rmvpe";
 public string trainMode="single",trainSr="40k",trainVersion="v2";
 public int trainEpochs=20,trainBatch=4,trainSaveEvery=10;
 public int trainSpkId=0,trainNp=4,trainIndexCpu=4,trainExportSpeaker=-1;
 public bool trainUseF0=true,trainIndex=true,trainExport=true;
 public bool trainSaveLatest=false,trainCacheGpu=false,trainSaveWeights=false;
 public bool trainResume=true,trainMultiUseManifest=false;
 public double trainPer=3.7;
 public string trainGpus="0",trainFeatureGpus="0",trainRmvpeGpus="0";
 public string trainPreG="",trainPreD="",trainIndexMode="auto";
 public string trainMultiRows="";
 public string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TimbreFacet",BuildInfo.Version,Array.IndexOf(Environment.GetCommandLineArgs(),"--account")>=0?"Account":"Guest","Recordings");
 public Dictionary<string,Preset> presets=new Dictionary<string,Preset>();
 public string selected="自然男声";
 public Preset current=new Preset{values=new float[]{-3,-2,90,1,1,0,1}};
 public Dictionary<string,string> imports=new Dictionary<string,string>();
}
partial class MainWindow:Window {
 const string dll="TimbreFacetCore.dll"; string user;
 [DllImport(dll)] static extern int scan();
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int endpoint(int input,int i,StringBuilder text,int id);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int startEngine(int mic,int phone,int cable,float[] args,string runtime,string dir);
 [DllImport(dll)] static extern int gpuActive();
 [DllImport(dll)] static extern int aiStatus(out float ms,out int blocks);
 void localOnlyNoteForMenu(){}
 [DllImport(dll)] static extern int start(int mic,int phone,int cable,float[] args);
 [DllImport(dll)] static extern void halt();
 [DllImport(dll)] static extern void change(float[] args,int mute,int monitor,int raw);
 [DllImport(dll)] static extern int changeChecked(float[] args,int mute,int monitor,int raw);
 [DllImport(dll)] static extern void stats([Out]double[] metrics);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int record(string name);
 [DllImport(dll)] static extern void finish();
 static readonly bool guest=Array.IndexOf(Environment.GetCommandLineArgs(),"--account")<0;
 static string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TimbreFacet",BuildInfo.Version,guest?"Guest":"Account");
 string cfg,session,log;
 Config conf=new Config();
 JavaScriptSerializer json=new JavaScriptSerializer();
 Dictionary<string,float[]> defaults=new Dictionary<string,float[]>{
 {"自然男声",new float[]{-3,-2,90,1,1,0,1}},{"清晰通话",new float[]{2,1,75,1,1,2,1}},{"低沉旁白",new float[]{-5,-3,95,0,1,1,1}}};
 string[] titles={"实时变声","设置中心","偏好与诊断","快速工作台","专业调音台","RVC 参数","模型库","模型推理","训练与索引"};
 string[] icons={"nav.workspace","nav.settings","settings.gear","nav.workbench","nav.mixer","nav.voice","nav.library","nav.webui","nav.workbench"};
 static readonly bool iconFontReady=Fonts.SystemFontFamilies.Any(f=>string.Equals(f.Source,Icon084.FontName,StringComparison.OrdinalIgnoreCase));
 class Device {
 public int index;public string name,id;public bool cable,vm;
 public override string ToString(){return name;}
 }
 List<Device> inputs,outputs,heads,publications;
 Device publication,readback;
 Device mic,dest,head;
 bool logged,running,muted,listening,rec,advanced,raw,hasCable,needScan;
 int phase,blocks;float workerMs;
 bool switching084,readOnlyMigration;
 int page,ticks;
 string error="";
 double[] metrics=new double[24];
 TextBlock state,clock,diag,latency,warning,engine,perf;
 [DllImport(dll)] static extern void streamStats([Out]int[] stats);
 readonly int[] liveStats=new int[5];
 static readonly string[] pitchNames={"PM","YIN","RMVPE","FCPE","Harvest","CREPE"};
 Border[] levels=new Border[2];TextBlock[] perc=new TextBlock[2];
 DispatcherTimer timer=new DispatcherTimer();
 float[] val {get{return conf.current.values;}}
 float[] args {get{float[] a=(float[])val.Clone();a[2]/=100;return a;}}
 static byte[] hex(string h){return Enumerable.Range(0,h.Length/2).Select(i=>Convert.ToByte(h.Substring(i*2,2),16)).ToArray();}
 string account;
 bool verify(string username,string pw){
  byte[] bytes=new Rfc2898DeriveBytes(pw,hex(account.Substring(0,32)),600000,HashAlgorithmName.SHA256).GetBytes(32);
  int diff=0;byte[] wanted=hex(account.Substring(32));
  for(int i=0;i<32;i++)diff|=bytes[i]^wanted[i];
  return username==user&&diff==0;
 }
 string revoked084{get{return session+".revoked";}}
 bool remembered(){
  if(guest||!accountAvailable||File.Exists(revoked084))return false;
  try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(session),null,DataProtectionScope.CurrentUser))==account;}catch{return false;}
 }
 bool revokeSession084(){
  if(guest)return true;
  try{if(File.Exists(session))File.Delete(session);return !File.Exists(session);}catch{return false;}
 }
 void remember(){
  if(guest||!accountAvailable)return;
  try{File.WriteAllBytes(session,ProtectedData.Protect(Encoding.UTF8.GetBytes(account),null,DataProtectionScope.CurrentUser));}catch{}
 }
 void save(){TrySavePreferences014();}
 bool TrySavePreferences014(){
  if(!canSave){error="配置文件不可写，操作未保存";return false;}
  string temp=cfg+"."+Guid.NewGuid().ToString("N")+".tmp";
  bool created=false;
  try{
   string payload=json.Serialize(conf);
   using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;
    using(var writer=new StreamWriter(file,new System.Text.UTF8Encoding(false)))writer.Write(payload);
   }
   if(File.Exists(cfg))File.Replace(temp,cfg,null);else File.Move(temp,cfg);
   return true;
  }catch(Exception ex){
   error="配置写入失败 "+ex.Message;
   if(created)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
   return false;
  }
 }
 void note(string s){try{if(File.Exists(log)&&new FileInfo(log).Length>4000000){File.Copy(log,log+".old",true);File.Delete(log);}File.AppendAllText(log,DateTime.Now.ToString("o")+" "+s+Environment.NewLine);}catch{}}
 static Brush brush(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 Brush color(string s){var b=(Brush)Resources[s];brushKeys014[b]=s;return b;}
 void theme(){
  bool d=conf.dark;
  string[] keys={"card","ink","sub","line","primary","on","tint","side","field","warn","bad","ok"};
  string[] colors=(d?"#35264F #FAF9FF #C9BDDE #59436F #C5A8FF #21163D #4E2F6A #2A1E56 #291F43 #493849 #FF9292 #77E6D6":"#FFFFFF #172033 #748096 #E5EAF2 #3478F6 #FFFFFF #EAF1FF #FFFFFF #F5F7FB #FFF4DC #EF4444 #16B981").Split(' ');
  if(conf.palette==2)colors="#1B2333 #F1F5F9 #94A3B8 #334155 #5591FF #101522 #253A5B #141C2B #101522 #3B3020 #FF7878 #35D5A2".Split(' ');
  if(conf.palette==3)colors="#111E32 #E7F6FF #ADC2DE #324869 #00E5FF #080E1D #193954 #0C1527 #080E1D #372140 #FF92AC #49E6B4".Split(' ');
  for(int i=0;i<keys.Length;i++)setBrush014(keys[i],brush(colors[i]));
  setBrush014("hover",brush(!d?"#2563EB":conf.palette==2?"#78A8FF":"#D7C2FF"));
  Resources["radius"]=new CornerRadius(8);
  FontFamily=new FontFamily("Microsoft YaHei UI");
  if(conf.customSkin!=null){try{applySkin(conf.customSkin);return;}catch{conf.customSkin=null;error="主题验证失败，恢复内置主题";}}
  Foreground=color("ink");
  if(conf.palette==2||conf.palette==3){Background=brush(conf.palette==2?"#101522":"#080E1D");return;}
  if(d){var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
   g.GradientStops.Add(new GradientStop(Color.FromRgb(92,57,118),0));g.GradientStops.Add(new GradientStop(Color.FromRgb(78,47,106),.30));g.GradientStops.Add(new GradientStop(Color.FromRgb(42,30,86),.68));g.GradientStops.Add(new GradientStop(Color.FromRgb(29,22,77),1));Background=g;}
  else Background=brush("#F5F7FB");
 }
 TextBlock T(string text,double fs=14,string col="ink",bool bold=false){
  return new TextBlock{Text=local084(text),FontSize=fs,Foreground=color(col),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=V.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 F icon(string id,string col="ink"){
  var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(Icon084.Line014(id)),Stroke=color(col),StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.Uniform,Width=20,Height=20,VerticalAlignment=V.Center};
  return path;
 }
 StackPanel stack(params F[] items){var s=new StackPanel();foreach(var a in items)if(a!=null)s.Children.Add(a);return s;}
 Grid row(string widths,params F[] items){
  var g=new ResponsiveGrid014();int i=0;
  foreach(var w in widths.Split(' ')){
   g.ColumnDefinitions.Add(new ColumnDefinition{Width=(GridLength)new GridLengthConverter().ConvertFromString(w)});
   if(i<items.Length&&items[i]!=null){Grid.SetColumn(items[i],i);g.Children.Add(items[i]);}i++;
  }return g;
 }
 F pad(F f,double l=0,double t=0,double r=0,double b=0){f.Margin=new Thickness(l,t,r,b);return f;}
 F gap(double n=8){return new Border{Height=n};}
 Border box(F content,string bg="card",double inset=16,double radius=12,bool border=true){
  return new Border{Background=color(bg),BorderBrush=color("line"),BorderThickness=new Thickness(border?1:0),CornerRadius=new CornerRadius(radius),Padding=new Thickness(inset),Child=content};}
 Button btn(object text,Action action,string style=""){
  if(text is string)text=local084((string)text);
  var b=new Button{Content=text,Foreground=color(style=="danger"?"on":style=="main"?"on":style=="accent"||style=="selected"?"primary":"ink"),Background=color(style=="danger"?"bad":style=="main"?"primary":style=="selected"?"tint":style=="plain"?"side":"card"),BorderBrush=color(style=="danger"?"bad":style=="main"?"primary":style=="accent"?"primary":style=="plain"?"side":style=="selected"?"tint":"line"),FontSize=15,FontWeight=FontWeights.Medium};
  if(action==null)b.IsEnabled=false;else b.Click+=delegate{action();};return b;
 }
 TextBlock title(string name){return T(name,18,"ink",true);}
 F line(){return new Border{Height=1,Background=color("line"),Margin=new Thickness(0,9,0,9)};}
 F label(string id,string text,string col="ink"){return row("38 *",icon(id,col),T(text,16,col));}
 F combo<TItem>(IEnumerable<TItem> items,TItem current,Action<TItem> handler){
  var b=new ComboBox{ItemsSource=items,SelectedItem=current,FontSize=14};
  b.SelectionChanged+=delegate{if(b.SelectedItem!=null)handler((TItem)b.SelectedItem);};return b;
 }
 void login(){
  var name=new TextBox{FontSize=18,Background=Brushes.Transparent,Foreground=color("ink"),BorderThickness=new Thickness(0),CaretBrush=color("ink"),VerticalContentAlignment=V.Center,Height=34};
  var pw=new PasswordBox{FontSize=18,Background=Brushes.Transparent,Foreground=color("ink"),BorderThickness=new Thickness(0),CaretBrush=color("ink"),VerticalContentAlignment=V.Center,Height=34};
  var text=T("",15,"bad");text.Height=53;
  var go=btn("登 录",delegate{},"main");go.Height=56;go.IsDefault=true;
  go.Click+=async delegate{
   string u=name.Text,password=pw.Password;go.IsEnabled=false;text.Text="正在本机校验…";
   bool ok=false;try{ok=await Task.Run(()=>verify(u,password));}catch(ArgumentException){}catch(FormatException){}
   if(!IsVisible||!go.IsLoaded)return;pw.Clear();go.IsEnabled=true;
   if(!ok){text.Text="账号或密码错误，请重试";pw.Focus();return;}
   remember();openProfile();render();
  };
  var h=T("音棱 TimbreFacet",39,"ink",true);h.HorizontalAlignment=H.Center;
  var sub=T("本地离线模式",17,"sub");sub.HorizontalAlignment=H.Center;
  var card=box(stack(h,gap(9),sub,gap(32),title("账号"),gap(9),box(row("38 *",icon("account.user","sub"),name),"field",11),gap(28),title("密码"),gap(9),box(row("38 * 38",icon("account.lock","sub"),pw),"field",11),text,go),"card",36);
  card.Width=544;card.VerticalAlignment=V.Center;card.HorizontalAlignment=H.Center;Content=card;
 }
 string accountAction{get{return guest?(accountAvailable?"本地账号":"游客说明"):"退出登录";}}
 bool readyToSwitch084(){return accountAvailable&&logged&&canSave&&!running&&!rec&&!externalRvcActive&&takeButton==null&&!switching084;}
 void closeForSwitch084(){
  switching084=true;bool closed=false;EventHandler confirmed=delegate{closed=true;};Closed+=confirmed;
  try{Close();}finally{Closed-=confirmed;switching084=false;}
  if(!closed){if(logged)timer.Start();return;}
 try{string exe=Assembly.GetExecutingAssembly().Location;Process.Start(exe,guest?"--account --switch":"--switch");}catch{MessageBox.Show("原档案已关闭，新窗口未启动。请重新打开 "+BuildInfo.Title+"。");}
 }
 void logout(){
  if(!accountAvailable){MessageBox.Show("此构建仅提供本机游客。档案会保存在本机。");return;}
  if(!readyToSwitch084()){error="请先停止音频、录音、试录和外窗，确认档案可保存后再切换";return;}
  if(MessageBox.Show(this,"将关闭工作区并保存当前档案，重新打开窗口。继续？","切换身份",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  save();if(revokeSession084())closeForSwitch084();
 }
 List<Device> devices(int input){
  var result=new List<Device>();var sb=new StringBuilder(512);
  for(int i=0;endpoint(input,i,sb,0)!=0;i++){
   string n=sb.ToString();endpoint(input,i,sb,1);
   bool vm=n.IndexOf("Voicemeeter",StringComparison.OrdinalIgnoreCase)>=0;
   bool cable=!vm&&(n.IndexOf(input==1?"CABLE Output":"CABLE Input",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("VB-Audio Virtual Cable",StringComparison.OrdinalIgnoreCase)>=0);
   if(cable&&(n.IndexOf("16 Ch",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("16ch",StringComparison.OrdinalIgnoreCase)>=0))continue;
   result.Add(new Device{index=i,name=n,id=sb.ToString(),cable=cable,vm=vm});
  }return result;
 }
 Device pick(List<Device> list,string id){return string.IsNullOrEmpty(id)?list.FirstOrDefault():list.FirstOrDefault(x=>x.id==id);}
 void refresh(){
  if(running)return;
  leavePreview();error="";needScan=false;
  bool scanned=scan()==0;
  var i=scanned?devices(1):new List<Device>();outputs=scanned?devices(0):new List<Device>();
  inputs=i.Where(x=>!x.cable&&!x.vm).ToList();heads=outputs.Where(x=>!x.cable&&!x.vm).ToList();
  publications=i.Where(x=>x.vm||x.cable).ToList();
  readback=i.FirstOrDefault(x=>x.cable);
  hasCable=readback!=null&&outputs.Any(x=>x.cable);
  if(!hasCable)outputs.RemoveAll(x=>x.cable);
  mic=conf.current.mic==""?null:pick(inputs,conf.current.mic??inputs.Where(x=>x.name.Contains("Realtek")).Select(x=>x.id).FirstOrDefault());
  dest=conf.current.output==""?null:pick(outputs,conf.current.output??outputs.Where(x=>x.cable||!x.vm).Select(x=>x.id).FirstOrDefault());
  if(string.IsNullOrEmpty(conf.current.output)&&dest!=null&&dest.vm)dest=null;
  head=routed?(conf.current.head==""?null:pick(heads,conf.current.head)):dest;
  if(routed&&head==null&&heads.Count>0){head=heads.FirstOrDefault(x=>!x.cable&&!x.vm);if(head!=null)conf.current.head=head.id;}
  publication=publications.FirstOrDefault(x=>x.id==conf.publishId);
  if(scanned&&mic!=null&&dest!=null)sync();
  if(!scanned){needScan=true;error="无法枚举音频设备，请检查 Windows 音频服务";}
  else if(mic==null)error="未找到原麦克风，请检查连接或重新选择输入";
  else if(dest==null&&outputs.Count>0)error="原输出不可用，请重新选择设备";
  else if(routed&&head==null&&!string.IsNullOrEmpty(conf.current.head)&&heads.Count>0)error="耳返暂停，请另选物理耳机";
 }
 void sync(){if(mic!=null)conf.current.mic=mic.id;if(dest!=null)conf.current.output=dest.id;if(head!=null)conf.current.head=head.id;}
 bool viaMixer{get{return dest!=null&&dest.vm;}}
 bool routed{get{return dest!=null&&(dest.cable||dest.vm);}}
 bool apply(){if(!syncMix())return false;if(running&&changeChecked(args,muted?1:0,listening?1:0,raw?1:0)==0){error="参数队列已满，本次参数提交未生效";return false;}return true;}
 void stop(){
  stopAnalysis014(true);
  if(running){if(state!=null)state.Text="●  退出中";publish(0);fxApplying084=false;laneActive084=false;if(effectWindow084!=null)effectWindow084.Close();note("stop "+report());halt();stream084++;}
  sendMuted=true;Array.Clear(boardMeters,0,boardMeters.Length);routeMask=0;Array.Clear(endpoints,0,endpoints.Length);phase=blocks=0;workerMs=0;running=rec=listening=muted=raw=solo=false;
  Array.Clear(metrics,0,metrics.Length);if(logged)save();
 }
 void toggle(){
  if(!retrying084)retried084=false;
 if(clipBusy)return;
 error="";
  if(!running&&trainBusy){error="训练正在运行，请等待完成后再启动实时变声";render();return;}
  if(!running&&inferenceBusy){error="模型推理正在运行，请等待完成后再启动实时变声";render();return;}
  if(!running&&ActiveHeavyTask014()){error="高负载任务正在运行，请等待完成或取消后再启动实时变声";render();return;}
  if(running)stop();
  else if(needScan)refresh();
  else if(externalRvcActive)error="RVC 原窗管理设备，请先在原窗停止并关闭";
  else if(mic==null)error="请连接并选择物理麦克风";
  else if(dest==null&&outputs.Count>0&&(!string.IsNullOrEmpty(conf.current.output)||string.IsNullOrEmpty(board.b2)))error="请选择主输出或重新选择设备";
  else if(viaMixer&&publication==null){error="请在设备页指定混音面板的最终发布麦克风";page=1;}
  else if((error=missingEngine()).Length==0&&(error=validatePlan()).Length==0){
   leavePreview();sendMuted=true;if(aiMode&&conf.ai.speakerModel!=modelDir)tryBindModelIndex(modelDir,conf.ai);sync();syncMix();plan();state.Text="●  启动中";
   int h=head==null?-1:head.index,v=routed?dest.index:-1;
   if(!prepareEffect084()){render();return;}
   int result;
   try{result=aiMode?startEngine(mic.index,h,v,args,Path.Combine(rootDir,"onnxruntime.dll"),modelDir):start(mic.index,h,v,args);}catch(EntryPointNotFoundException){error="缺少原生音频接口，请重新构建 TimbreFacetCore";render();return;}
   if(result!=0){error=result==21?"VST3 启动失败，请检查插件或移除后再启动":openError(result);needScan=result==1||result==4||(result>=10&&result!=21);note("start error="+result);}
   else{running=true;stream084++;note("start "+kind+" 48000 mono-stereo "+mic+" / "+head+" / "+dest+" / "+targetMic+" "+json.Serialize(args));}
  }
  render();
 }
 void recordToggle(){
  if(!running)return;
  if(rec){finish();rec=false;stats(metrics);if(metrics[8]>0)error="录音写入失败，请检查磁盘";note("WAV frames="+metrics[7]);}
  else try{Directory.CreateDirectory(conf.path);rec=record(Path.Combine(conf.path,DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".wav"))!=0;if(!rec)error="无法创建 WAV，请检查录音目录";}catch(Exception e){error=e.Message;}
  render();
 }
 void folder(){try{Directory.CreateDirectory(conf.path);Process.Start("explorer.exe","\""+conf.path+"\"");}catch(Exception e){MessageBox.Show(e.Message);}}
 TimeSpan priorCpu=TimeSpan.Zero;DateTime priorSample=DateTime.UtcNow;
  string report(){using(var process=Process.GetCurrentProcess()){var now=DateTime.UtcNow;var cpu=process.TotalProcessorTime;double dt=(now-priorSample).TotalSeconds;if(dt<.001)dt=.001;double load=priorCpu==TimeSpan.Zero||cpu<priorCpu?0:(cpu-priorCpu).TotalSeconds/dt/Environment.ProcessorCount*100;if(load<0||double.IsNaN(load)||double.IsInfinity(load))load=0;priorCpu=cpu;priorSample=now;double bufferEst=aiMode?(workerMs+metrics[2]+Math.Max(0,mix.k[25])+(mix.chunk==0?90:mix.chunk)):metrics[2];return "engine="+(aiMode?"RVC":"DSP")+" via="+outputMode()+" sendFrames="+endpoints[1]+" earFrames="+endpoints[2]+" blocks="+blocks+" worker_ms="+workerMs.ToString("F3")+" buffer_est_ms="+bufferEst.ToString("F1")+" PTS="+metrics[3]+" callback_ms="+metrics[2].ToString("F3")+" callback_p50_p95_ms="+metrics[22]+","+metrics[23]+" fault="+metrics[4]+" wavDrops="+metrics[5]+" gapPTS="+metrics[6]+" overload="+metrics[9]+" rss="+process.WorkingSet64+" cpu_pct="+load.ToString("F2");}}
 void update(){
  if(!logged)return;
  monitor084();
  if(running){
   stats(metrics);routeMask=routeState(endpoints);
   if(aiMode)phase=aiStatus(out workerMs,out blocks);
   if(metrics[4]>0){matrixRead(boardMeters);int code=(int)metrics[4];error="已静音 · "+faultText(code);needScan=code<6||(code>=9&&code<=11);handleFailure084(code);return;}
   if(rec&&metrics[8]>0){finish();rec=false;error="录音已停止，磁盘写入错误";render();}
   if(++ticks%10==0)note(report());
  }
  state.Text=rec?"●  "+local084("录音")+" "+TimeSpan.FromSeconds(metrics[7]/48000).ToString(@"hh\:mm\:ss"):"●  "+sessionText();
  if(routeLabel!=null)routeLabel.Text=routeText();
  if(page==0&&running&&engine!=null)engine.Text=engineInfo();
  warning.Text=canSave?error:"配置文件无效，已保留原件并暂停自动保存";warning.ToolTip=warning.Text;
  if(page==0){
   for(int i=0;i<2;i++){int n=Math.Min(100,(int)(metrics[i]*100));if(levels[i]!=null&&levels[i].Parent!=null)levels[i].Width=Math.Max(0,((Border)levels[i].Parent).ActualWidth*n/100);if(perc[i]!=null)perc[i].Text=n+"%";}
   if(clock!=null)clock.Text=rec?TimeSpan.FromSeconds(metrics[7]/48000).ToString(@"hh\:mm\:ss"):"00:00";
   if(perf!=null&&aiMode&&running&&blocks>0){
    streamStats(liveStats);
    int f=Math.Max(0,Math.Min(5,liveStats[4]));
    perf.Text=(gpuActive()!=0?"DirectML":"CPU")+" · "+pitchNames[f]+(f!=mix.k[21]?"（回退，检查权重或 f0-worker.log）":"")+" · 分块 "+liveStats[0]+" ms · 排队 "+liveStats[1]+" ms\n超时块 "+liveStats[3]+" / "+blocks+" · 欠载 "+liveStats[2]+" 次";
   }
   if(latency!=null)latency.Text=running&&(!aiMode||blocks>0)?(aiMode?workerMs:metrics[2]).ToString("F2")+" ms":"未测量";
  }
  if(page==5||conf.inspector014)updateModule();
  tickMatrix();
  updateWorkspace014();
  if((page==1||page==2)&&diag!=null)diag.Text="设备占用     "+(externalRvcActive?"RVC 原窗":running?kind:"无内置会话")+"\n"+(running&&routed?"虚拟输出     "+outputMode()+"\n":"")+"欠载次数     "+(metrics[10]+metrics[16])+"\n录音丢块     "+metrics[5]+"\n队列深度     "+metrics[11]+" / "+metrics[17]+"\n时钟修正     "+metrics[13]+" / "+metrics[19]+" ppm\n内部 P50 / P95   "+metrics[22].ToString("F2")+" / "+metrics[23].ToString("F2")+" ms\n本机虚拟麦克风 P95    未测量";
 }
 static bool ownedKeysInstalled014;
 static void installOwnedKeys014(){
  if(ownedKeysInstalled014)return;
  // Owned WPF windows have their own routed input tree. Forward only the
  // emergency shortcut, without registering or intercepting a system hotkey.
  EventManager.RegisterClassHandler(typeof(Window),Keyboard.PreviewKeyDownEvent,new KeyEventHandler(delegate(object sender,KeyEventArgs e){
   if(e.Key!=Key.F12||Keyboard.Modifiers!=ModifierKeys.Control)return;
   for(var owner=((Window)sender).Owner;owner!=null;owner=owner.Owner){
    var main=owner as MainWindow;
    if(main!=null){main.workspaceKeys(sender,e);return;}
   }
  }),true);
  ownedKeysInstalled014=true;
 }
 void workspaceKeys(object sender,KeyEventArgs e){
  if(logged&&e.Key==Key.F12&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;if(!e.IsRepeat&&!emergency)emergencyAction(false);return;}
 }
}
