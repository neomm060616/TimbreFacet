using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using F=System.Windows.FrameworkElement;

// 0.1.4-alpha.6: reusable in-process native WPF audio player.
// Playback uses System.Windows.Media.MediaPlayer; waveform peaks are decoded
// from the real WAV samples (PCM 8/16/24/32, IEEE float 32/64, extensible WAV)
// or, for other formats, from the native decodeFile helper in TimbreFacetCore.
class WavInfo014 {
 public string path="";
 public int formatTag,channels,sampleRate,bitsPerSample,blockAlign;
 public long frames;
 public double duration;
 public long dataOffset,dataSize;
 public byte[] fmtChunk=null;
 public float[] mins=null,maxs=null;
 public double PeakAbs{get{
  double p=0;if(mins!=null&&maxs!=null)for(int i=0;i<mins.Length;i++){p=Math.Max(p,Math.Abs(mins[i]));p=Math.Max(p,Math.Abs(maxs[i]));}return p;
 }}
 public bool IsSilent{get{return PeakAbs<0.00005;}}
 static string Tag(BinaryReader br){return Encoding.ASCII.GetString(br.ReadBytes(4));}
 static float Clamp(float v){if(float.IsNaN(v)||float.IsInfinity(v))return 0;return v>1f?1f:v<-1f?-1f:v;}
 static float ReadSample(BinaryReader br,int tag,int bits){
  if(tag==3){
   if(bits==32){float v=br.ReadSingle();return Clamp(v);}
   if(bits==64){double v=br.ReadDouble();return Clamp((float)v);}
   throw new InvalidDataException("不支持的浮点 WAV 位深");
  }
  if(bits==8)return (br.ReadByte()-128)/128f;
  if(bits==16)return br.ReadInt16()/32768f;
  if(bits==24){int b0=br.ReadByte(),b1=br.ReadByte(),b2=br.ReadByte();int v=b0|(b1<<8)|(b2<<16);if((v&0x800000)!=0)v|=~0xFFFFFF;return v/8388608f;}
  if(bits==32)return br.ReadInt32()/2147483648f;
  throw new InvalidDataException("不支持的 PCM WAV 位深");
 }
 static bool ReadWave(string path,WavInfo014 info){
  try{
   using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
   using(var br=new BinaryReader(fs)){
    if(Tag(br)!="RIFF")return false;br.ReadUInt32();if(Tag(br)!="WAVE")return false;
    bool haveFmt=false,haveData=false;int tag=0,ch=0,rate=0,bits=0,align=0;long dataOff=0,dataSize=0;byte[] fmt=null;
    while(fs.Position+8<=fs.Length){
     string id=Tag(br);uint size=br.ReadUInt32();long next=fs.Position+size+(size&1);
     if(id=="fmt "){
      long start=fs.Position;int take=(int)Math.Min(size,(uint)Math.Max(0,fs.Length-start));
      byte[] raw=br.ReadBytes(take);fmt=raw;
      if(raw.Length>=16){tag=BitConverter.ToInt16(raw,0);ch=BitConverter.ToInt16(raw,2);rate=BitConverter.ToInt32(raw,4);align=BitConverter.ToInt16(raw,12);bits=BitConverter.ToInt16(raw,14);
       if(tag==0xFFFE&&raw.Length>=40){tag=BitConverter.ToInt16(raw,24);}
      }
      haveFmt=true;
     }else if(id=="data"){
      dataOff=fs.Position;dataSize=Math.Min((long)size,fs.Length-dataOff);haveData=true;break;
     }
     if(next<fs.Position)break;fs.Position=Math.Min(next,fs.Length);
    }
    if(!haveFmt||!haveData||fmt==null||ch<1||ch>8||rate<1000||rate>384000||bits<8||bits>64||align<1)return false;
    if(!((tag==1&&(bits==8||bits==16||bits==24||bits==32))||(tag==3&&(bits==32||bits==64))))return false;
    long totalFrames=dataSize/align;if(totalFrames<=0)return false;
    info.path=path;info.formatTag=tag;info.channels=ch;info.sampleRate=rate;info.bitsPerSample=bits;info.blockAlign=align;info.frames=totalFrames;info.duration=(double)totalFrames/rate;info.dataOffset=dataOff;info.dataSize=dataSize;info.fmtChunk=fmt;
    int peakCount=(int)Math.Min(1024L,totalFrames);var mn=new float[peakCount];var mx=new float[peakCount];for(int i=0;i<peakCount;i++){mn[i]=0;mx[i]=0;}
    fs.Position=dataOff;var seen=new bool[peakCount];
    for(long f=0;f<totalFrames;f++){
     float sum=0;for(int c=0;c<ch;c++)sum+=ReadSample(br,tag,bits);float v=sum/ch;
     int b=(int)((double)f*peakCount/totalFrames);if(b>=peakCount)b=peakCount-1;
     if(!seen[b]){mn[b]=v;mx[b]=v;seen[b]=true;}else{if(v<mn[b])mn[b]=v;if(v>mx[b])mx[b]=v;}
    }
    for(int i=0;i<peakCount;i++){if(!seen[i]){mn[i]=0;mx[i]=0;}}
    info.mins=mn;info.maxs=mx;return true;
   }
  }catch{return false;}
 }
 [DllImport("TimbreFacetCore.dll",EntryPoint="decodeFile",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int decodeFilePlayer(string name,[Out]float[] data,int count);
 static bool ReadDecoded(WavInfo014 info){
  try{
   const int rate=48000;int cap=60*rate+1;var data=new float[cap];int n=decodeFilePlayer(info.path,data,cap);if(n<=0)return false;
   int peakCount=Math.Min(1024,n);var mn=new float[peakCount];var mx=new float[peakCount];for(int i=0;i<peakCount;i++){mn[i]=0;mx[i]=0;}
   for(int i=0;i<n;i++){float v=data[i];if(float.IsNaN(v)||float.IsInfinity(v))v=0;if(v>1f)v=1f;if(v<-1f)v=-1f;int b=(int)((long)i*peakCount/n);if(b>=peakCount)b=peakCount-1;if(v<mn[b])mn[b]=v;if(v>mx[b])mx[b]=v;}
   info.sampleRate=rate;info.channels=1;info.bitsPerSample=32;info.formatTag=3;info.blockAlign=4;info.frames=n;info.duration=(double)n/rate;info.mins=mn;info.maxs=mx;return true;
  }catch{return false;}
 }
 public static WavInfo014 Load(string path){
  if(string.IsNullOrWhiteSpace(path)||!File.Exists(path))throw new FileNotFoundException("音频文件不存在",path);
  var info=new WavInfo014{path=path};
  if(path.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)&&ReadWave(path,info))return info;
  if(ReadDecoded(info))return info;
  throw new InvalidDataException("无法解码波形（支持 WAV/MP3/FLAC/M4A）");
 }
}

// Real waveform renderer with click-to-seek and drag-to-select range.
class Waveform014:FrameworkElement {
 float[] mins=null,maxs=null;double duration=0,position=0,selStart=0,selEnd=0;bool hasSelection=false;
 bool down=false,moved=false;double anchor=0,downX=0;
 public event Action<double> SeekRequested;
 public event Action<double,double> RangeChanged;
 public Waveform014(){Height=78;MinHeight=64;ClipToBounds=true;SnapsToDevicePixels=true;Cursor=Cursors.Hand;Focusable=false;}
 public void Clear(){mins=null;maxs=null;duration=0;position=0;hasSelection=false;InvalidateVisual();}
 public void SetWave(WavInfo014 info){
  if(info==null){mins=null;maxs=null;duration=0;position=0;InvalidateVisual();return;}
  mins=info.mins;maxs=info.maxs;duration=info.duration;InvalidateVisual();
 }
 public void SetDuration(double seconds){duration=Math.Max(0,seconds);InvalidateVisual();}
 public void SetPosition(double seconds){position=Math.Max(0,duration>0?Math.Min(seconds,duration):seconds);InvalidateVisual();}
 public void SetSelection(double start,double end,bool active){
  hasSelection=active;selStart=Math.Max(0,start);selEnd=Math.Max(0,end);if(duration>0){selStart=Math.Min(selStart,duration);selEnd=Math.Min(selEnd,duration);}InvalidateVisual();
 }
 double TimeAt(double x){double w=ActualWidth>0?ActualWidth:1;double t=Math.Max(0,Math.Min(1,x/w));return t*(duration>0?duration:1);}
 protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
  base.OnMouseLeftButtonDown(e);if(duration<=0)return;Focus();CaptureMouse();down=true;moved=false;downX=e.GetPosition(this).X;anchor=TimeAt(downX);e.Handled=true;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);if(!down||e.LeftButton!=MouseButtonState.Pressed)return;
  double x=e.GetPosition(this).X;if(!moved&&Math.Abs(x-downX)<4)return;moved=true;double cur=TimeAt(x);double s=Math.Min(anchor,cur),t=Math.Max(anchor,cur);
  hasSelection=true;selStart=s;selEnd=t;InvalidateVisual();if(RangeChanged!=null)RangeChanged(selStart,selEnd);
 }
 protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
  base.OnMouseLeftButtonUp(e);if(!down)return;down=false;ReleaseMouseCapture();double x=e.GetPosition(this).X;
  if(moved){double cur=TimeAt(x);double s=Math.Min(anchor,cur),t=Math.Max(anchor,cur);hasSelection=true;selStart=s;selEnd=t;InvalidateVisual();if(RangeChanged!=null)RangeChanged(selStart,selEnd);}
  else if(SeekRequested!=null)SeekRequested(TimeAt(x));
  e.Handled=true;
 }
 protected override void OnRender(DrawingContext dc){
  double w=ActualWidth>0?ActualWidth:1,h=ActualHeight>0?ActualHeight:78;
  var bg=new SolidColorBrush(Color.FromRgb(11,20,38));var border=new SolidColorBrush(Color.FromRgb(45,64,96));
  dc.DrawRoundedRectangle(bg,new Pen(border,1),new Rect(0.5,0.5,Math.Max(0,w-1),Math.Max(0,h-1)),6,6);
  double mid=h/2;dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(39,58,88)),1),new Point(6,mid),new Point(w-6,mid));
  if(mins==null||maxs==null||mins.Length==0||duration<=0){
   var ph=new Pen(new SolidColorBrush(Color.FromRgb(78,108,151)),1);dc.DrawLine(ph,new Point(w*0.04,mid),new Point(w*0.96,mid));return;
  }
  int px0=4,px1=Math.Max(px0+1,(int)w-4);int count=mins.Length;
  if(hasSelection&&selEnd>selStart){
   double xs=px0+(selStart/duration)*(px1-px0),xe=px0+(selEnd/duration)*(px1-px0);
   dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(70,255,200,87)),null,new Rect(xs,2,Math.Max(1,xe-xs),h-4));
  }
  var pen=new Pen(new SolidColorBrush(Color.FromRgb(94,190,255)),1.2);double amp=(h/2-7);
  int old=-1;double lo=0,hi=0;
  for(int x=px0;x<px1;x++){
   int b=(int)((double)(x-px0)/(px1-px0)*count);if(b>=count)b=count-1;
   if(b!=old){lo=mins[b];hi=maxs[b];old=b;}
   double y0=mid-Math.Max(0,hi)*amp,y1=mid-Math.Min(0,lo)*amp;if(y1-y0<1.2){y0=mid-0.6;y1=mid+0.6;}
   dc.DrawLine(pen,new Point(x,y0),new Point(x,y1));
  }
  if(position>=0&&duration>0){
   double xp=px0+(Math.Max(0,Math.Min(position,duration))/duration)*(px1-px0);
   dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(255,122,122)),2),new Point(xp,3),new Point(xp,h-3));
  }
 }
}

// Reusable player: local file picker + drag/drop, MediaPlayer playback, real
// waveform, click/drag seek and range, volume, loop, A/B slots, open folder.
public class AudioPlayer014:UserControl {
 readonly MediaPlayer[] players=new MediaPlayer[2];
 readonly string[] files=new string[2];
 readonly WavInfo014[] infos=new WavInfo014[2];
 readonly bool[] opened=new bool[2];
 readonly bool[] pendingPlay=new bool[2];
 int active=0;bool playing=false,muted=false,updating=false,hasSelection=false;double selectionStart=0,selectionEnd=0,volume=0.8;
 readonly Waveform014 wave=new Waveform014();
 readonly TextBlock titleText,slotText,timeText,statusText,rangeHint;
 readonly Slider seek,volSlider;
 readonly TextBox selStartBox,selEndBox;
 readonly CheckBox loopBox;
 readonly Button playButton;
 readonly DispatcherTimer timer;
 public event Action<string,int> FileChanged;

 static TextBlock Text(string value,string key="ink",double fs=13,bool bold=false){
  var t=new TextBlock{Text=value,FontSize=fs,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};t.SetResourceReference(TextBlock.ForegroundProperty,key);return t;
 }
 static Button Btn(string value,Action action,string style="") {
  var b=new Button{Content=value,FontSize=13,Padding=new Thickness(9,4,9,4),MinHeight=30};
  if(style=="primary"){b.SetResourceReference(Control.BackgroundProperty,"primary");b.SetResourceReference(Control.ForegroundProperty,"on");b.SetResourceReference(Control.BorderBrushProperty,"primary");}
  if(action==null)b.IsEnabled=false;else b.Click+=delegate{action();};return b;
 }
 static string Fmt(double seconds){if(seconds<0||double.IsNaN(seconds))seconds=0;int m=(int)(seconds/60);double s=seconds-m*60;return m+":"+s.ToString("00.0");}
 static bool ParseTime(string text,out double seconds){
  seconds=0;if(string.IsNullOrWhiteSpace(text))return false;text=text.Trim();
  if(text.Contains(":")){var p=text.Split(':');if(p.Length!=2)return false;double m,s;if(!double.TryParse(p[0],out m)||!double.TryParse(p[1],out s)||m<0||s<0)return false;seconds=m*60+s;return true;}
  return double.TryParse(text,out seconds)&&seconds>=0;
 }
 public AudioPlayer014(string title="音频播放器"){
  FontSize=13;
  for(int i=0;i<2;i++){
   int slot=i;players[i]=new MediaPlayer();players[i].MediaOpened+=delegate{if(opened!=null){}opened[slot]=true;OnOpened(slot);};
   players[i].MediaEnded+=delegate{OnEnded(slot);};
   players[i].MediaFailed+=delegate(object s,ExceptionEventArgs e){string msg=e.ErrorException==null?e.ToString():e.ErrorException.Message;if(slot==active){playing=false;timer.Stop();statusText.Text="媒体无法播放："+msg;UpdateButtons();}};
  }
  timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};timer.Tick+=delegate{OnTick();};
  titleText=Text(title,"ink",14,true);slotText=Text("A：未载入  |  B：未载入","sub",12);timeText=Text("0:00.0 / 0:00.0","sub",12);statusText=Text("请选择或拖入本地音频文件（WAV/MP3/FLAC/M4A）","sub",12);statusText.TextWrapping=TextWrapping.Wrap;
  rangeHint=Text("区间：未选择（拖动波形选择；循环将播放选区或整段）","sub",12);rangeHint.TextWrapping=TextWrapping.Wrap;
  wave.AllowDrop=false;
  seek=new Slider{Minimum=0,Maximum=1,Value=0,SmallChange=0.001,LargeChange=0.05,IsMoveToPointEnabled=true,Margin=new Thickness(0,4,0,0)};
  seek.ValueChanged+=delegate{if(updating)return;SeekSeconds(seek.Value*Duration.TotalSeconds);};
  volSlider=new Slider{Minimum=0,Maximum=100,Value=80,Width=96,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center};volSlider.ValueChanged+=delegate{if(updating)return;volume=volSlider.Value/100.0;ApplyVolume();};
  loopBox=new CheckBox{Content="循环",MinHeight=28,FontSize=13,Foreground=null};loopBox.Click+=delegate{Loop=loopBox.IsChecked==true;};
  selStartBox=new TextBox{Width=58,MinHeight=28,FontSize=12,TextAlignment=TextAlignment.Center,ToolTip="区间起点（秒或 m:ss.s）"};selEndBox=new TextBox{Width=58,MinHeight=28,FontSize=12,TextAlignment=TextAlignment.Center,ToolTip="区间终点（秒或 m:ss.s）"};
  AutomationProperties.SetName(selStartBox,"Player 区间起点");AutomationProperties.SetName(selEndBox,"Player 区间终点");
  wave.SeekRequested+=delegate(double sec){SeekSeconds(sec);};
  wave.RangeChanged+=delegate(double s,double e){ApplySelection(s,e,true);};
  var header=new WrapPanel{Margin=new Thickness(0,0,0,4)};header.Children.Add(titleText);header.Children.Add(new Border{Width=10});
  header.Children.Add(Btn("载入 A",delegate{ChooseFile(0);}));header.Children.Add(Btn("载入 B",delegate{ChooseFile(1);}));header.Children.Add(Btn("听 A",delegate{SelectSlot(0);}));header.Children.Add(Btn("听 B",delegate{SelectSlot(1);}));header.Children.Add(Btn("打开所在目录",OpenFolder));
  var controls=new WrapPanel{Margin=new Thickness(0,4,0,0)};
  playButton=Btn("播放",TogglePlay,"primary");controls.Children.Add(playButton);controls.Children.Add(Btn("暂停",Pause));controls.Children.Add(Btn("停止",Stop));controls.Children.Add(new Border{Width=10});controls.Children.Add(timeText);controls.Children.Add(new Border{Width=10});controls.Children.Add(Text("音量","sub",12));controls.Children.Add(volSlider);controls.Children.Add(loopBox);
  var rangeRow=new WrapPanel{Margin=new Thickness(0,3,0,0)};rangeRow.Children.Add(Text("区间","sub",12));rangeRow.Children.Add(selStartBox);rangeRow.Children.Add(Text(" — ","sub",12));rangeRow.Children.Add(selEndBox);rangeRow.Children.Add(Btn("设为起点",delegate{SetBoundary(true);}));rangeRow.Children.Add(Btn("设为终点",delegate{SetBoundary(false);}));rangeRow.Children.Add(Btn("应用区间",ApplyFromBoxes));rangeRow.Children.Add(Btn("清除区间",ClearSelection));
  var root=new StackPanel();root.Children.Add(header);root.Children.Add(slotText);root.Children.Add(wave);root.Children.Add(seek);root.Children.Add(controls);root.Children.Add(rangeRow);root.Children.Add(rangeHint);root.Children.Add(statusText);
  Content=root;AllowDrop=true;
  DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}};
  Drop+=delegate(object s,DragEventArgs e){try{var list=e.Data.GetData(DataFormats.FileDrop) as string[];if(list!=null&&list.Length>0){string p=list[0];if(IsAudio(p))LoadFile(p,active);else statusText.Text="请拖入音频文件（WAV/MP3/FLAC/M4A）";}e.Handled=true;}catch(Exception ex){statusText.Text="拖入失败："+ex.Message;}};
  Loaded+=delegate{UpdateLabels();};
  UpdateButtons();UpdateLabels();
 }
 static bool IsAudio(string p){string e=Path.GetExtension(p??"").ToLowerInvariant();return e==".wav"||e==".mp3"||e==".flac"||e==".m4a"||e==".aac"||e==".ogg";}
 public string FilePath{get{return files[active]??"";}}
 public string FileA{get{return files[0]??"";}}
 public string FileB{get{return files[1]??"";}}
 public int ActiveSlot{get{return active;}}
 public bool IsPlaying{get{return playing;}}
 public bool Loop{get;set;}
 public bool Muted{get{return muted;}set{muted=value;ApplyVolume();}}
 public double Volume{get{return volume;}set{volume=Math.Max(0,Math.Min(1,value));updating=true;try{volSlider.Value=volume*100;}finally{updating=false;}ApplyVolume();}}
 public bool HasSelection{get{return hasSelection;}}
 public double SelectionStartSeconds{get{return selectionStart;}}
 public double SelectionEndSeconds{get{return selectionEnd;}}
 public TimeSpan Position{get{return TimeSpan.FromSeconds(CurrentPositionSeconds());}}
 public TimeSpan Duration{
  get{
   try{if(players[active].NaturalDuration.HasTimeSpan&&players[active].NaturalDuration.TimeSpan.TotalSeconds>0)return players[active].NaturalDuration.TimeSpan;}catch{}
   if(infos[active]!=null&&infos[active].duration>0)return TimeSpan.FromSeconds(infos[active].duration);
   return TimeSpan.Zero;
  }
 }
 double CurrentPositionSeconds(){
  try{double s=players[active].Position.TotalSeconds;if(double.IsNaN(s)||s<0)return 0;double d=Duration.TotalSeconds;return d>0?Math.Min(s,d):s;}catch{return 0;}
 }
 double EffectiveVolume{get{return muted?0:Math.Max(0,Math.Min(1,volume));}}
 void ApplyVolume(){for(int i=0;i<2;i++){try{players[i].Volume=EffectiveVolume;}catch{}}}
 public void LoadFile(string path,int slot=-1){LoadFileInternal(path,slot);}
 void ChooseFile(int slot){
  var d=new Microsoft.Win32.OpenFileDialog{Title="选择本地音频",Filter="音频文件|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.ogg|所有文件|*.*",CheckFileExists=true};
  if(d.ShowDialog()!=true)return;LoadFileInternal(d.FileName,slot);
 }
 void LoadFileInternal(string path,int slot){
  try{
   if(string.IsNullOrWhiteSpace(path)||!File.Exists(path)){statusText.Text="音频文件不存在";return;}
   int target=slot<0?active:(slot==1?1:0);string full=Path.GetFullPath(path);
   if(target==active){playing=false;pendingPlay[target]=false;timer.Stop();}
   try{players[target].Stop();players[target].Close();}catch{}
   opened[target]=false;pendingPlay[target]=false;files[target]=full;infos[target]=null;
   if(target==active){wave.Clear();wave.SetSelection(0,0,false);hasSelection=false;selStartBox.Text="";selEndBox.Text="";rangeHint.Text="区间：未选择（拖动波形选择；循环将播放选区或整段）";seek.Value=0;}
   wave.AllowDrop=AllowDrop;
   try{infos[target]=WavInfo014.Load(full);}catch(Exception ex){statusText.Text="波形预览不可用："+ex.Message;}
   players[target].Volume=EffectiveVolume;
   players[target].Open(new Uri(full,UriKind.Absolute));
   statusText.Text="正在载入："+Path.GetFileName(full);
   UpdateLabels();
   if(FileChanged!=null)FileChanged(full,target);
  }catch(Exception ex){statusText.Text="载入失败："+ex.Message;playing=false;UpdateButtons();}
 }
 void SelectSlot(int slot){
  if(slot<0||slot>1||slot==active)return;
  bool was=playing;if(was){try{players[active].Pause();}catch{}playing=false;timer.Stop();}
  pendingPlay[active]=false;active=slot;
  if(infos[active]!=null){wave.SetWave(infos[active]);wave.SetSelection(selectionStart,selectionEnd,hasSelection);}else{wave.Clear();wave.SetDuration(0);}
  if(!string.IsNullOrEmpty(files[active]))players[active].Volume=EffectiveVolume;
  UpdateLabels();UpdatePositionUi();
  statusText.Text=string.IsNullOrEmpty(files[active])?"当前路（"+(active==0?"A":"B")+"）尚未载入音频":"已切换到 "+(active==0?"A":"B")+" 路";
  if(was&&!string.IsNullOrEmpty(files[active]))Play();else UpdateButtons();
 }
 void OnOpened(int slot){
  opened[slot]=true;
  try{players[slot].Volume=EffectiveVolume;}catch{}
  if(slot!=active){UpdateLabels();return;}
  double dur=Duration.TotalSeconds;updating=true;try{seek.Maximum=Math.Max(0.001,dur);seek.Value=CurrentPositionSeconds();}finally{updating=false;}
  if(infos[slot]!=null){wave.SetWave(infos[slot]);wave.SetDuration(infos[slot].duration>0?infos[slot].duration:dur);}
  else{wave.Clear();wave.SetDuration(dur);}
  wave.SetSelection(selectionStart,selectionEnd,hasSelection);
  UpdatePositionUi();
  if(pendingPlay[slot]){pendingPlay[slot]=false;try{players[slot].Play();playing=true;timer.Start();statusText.Text="播放中";}catch(Exception ex){statusText.Text="播放失败："+ex.Message;playing=false;}UpdateButtons();}
  else{statusText.Text="已载入："+Path.GetFileName(files[slot])+(infos[slot]!=null?"  ·  "+Duration.TotalSeconds.ToString("0.0")+" s":"");UpdateButtons();}
 }
 void OnEnded(int slot){
  if(slot!=active)return;
  if(Loop){
   if(hasSelection&&selectionEnd>selectionStart)SeekSeconds(selectionStart);else {try{players[active].Position=TimeSpan.Zero;}catch{}}
   try{players[active].Play();}catch{}playing=true;timer.Start();return;
  }
  playing=false;timer.Stop();statusText.Text="播放结束";UpdatePositionUi();UpdateButtons();
 }
 void OnTick(){
  if(!playing){timer.Stop();return;}
  double pos=CurrentPositionSeconds(),dur=Duration.TotalSeconds;
  if(hasSelection&&selectionEnd>selectionStart&&pos>=selectionEnd-0.025){
   if(Loop){SeekSeconds(selectionStart);players[active].Play();}
   else{try{players[active].Pause();}catch{}playing=false;timer.Stop();statusText.Text="区间播放完成";}
  }else if(Loop&&!hasSelection&&dur>0&&pos>=dur-0.035){
   SeekSeconds(0);try{players[active].Play();}catch{}playing=true;
  }
  UpdatePositionUi();
 }
 public void Play(){
  if(playing)return;string f=files[active];if(string.IsNullOrEmpty(f)||!File.Exists(f)){statusText.Text="请先载入音频文件";return;}
  double dur=Duration.TotalSeconds;double pos=CurrentPositionSeconds();
  if(hasSelection&&selectionEnd>selectionStart&&(pos<selectionStart-0.02||pos>=selectionEnd-0.02)){SeekSeconds(selectionStart);pos=selectionStart;}
  if(!opened[active]){pendingPlay[active]=true;statusText.Text="正在打开音频…";return;}
  try{players[active].Volume=EffectiveVolume;if(dur>0&&pos>=dur-0.04)players[active].Position=TimeSpan.Zero;players[active].Play();playing=true;timer.Start();statusText.Text="播放中";}catch(Exception ex){statusText.Text="播放失败："+ex.Message;playing=false;}
  UpdateButtons();
 }
 public void Pause(){
  if(!playing)return;try{players[active].Pause();}catch{}playing=false;timer.Stop();statusText.Text="已暂停";UpdatePositionUi();UpdateButtons();
 }
 public void Stop(){
  pendingPlay[active]=false;timer.Stop();playing=false;
  try{players[active].Stop();players[active].Position=TimeSpan.Zero;}catch{}
  updating=true;try{seek.Value=0;}finally{updating=false;}
  wave.SetPosition(0);UpdatePositionUi();statusText.Text="已停止";UpdateButtons();
 }
 void TogglePlay(){if(playing)Pause();else Play();}
 public void SeekSeconds(double seconds){
  double dur=Duration.TotalSeconds;if(dur<=0)return;seconds=Math.Max(0,Math.Min(seconds,dur));
  try{players[active].Position=TimeSpan.FromSeconds(seconds);}catch{}
  UpdatePositionUi();
 }
 void UpdatePositionUi(){
  double pos=CurrentPositionSeconds(),dur=Duration.TotalSeconds;
  timeText.Text=Fmt(pos)+" / "+Fmt(dur);wave.SetPosition(pos);
  if(!seek.IsMouseCaptured){updating=true;try{seek.Maximum=Math.Max(0.001,dur);seek.Value=Math.Min(dur,pos);}finally{updating=false;}}
 }
 void UpdateButtons(){playButton.Content=playing?"播放中":"播放";}
 void UpdateLabels(){
  string a=string.IsNullOrEmpty(files[0])?"未载入":Path.GetFileName(files[0]);string b=string.IsNullOrEmpty(files[1])?"未载入":Path.GetFileName(files[1]);
  slotText.Text=(active==0?"▶ A：":"A：")+a+"  |  "+(active==1?"▶ B：":"B：")+b;slotText.ToolTip="A："+(files[0]??"")+"\nB："+(files[1]??"");
 }
 void ApplySelection(double s,double e,bool fromWave){
  double dur=Duration.TotalSeconds;if(dur<=0)return;if(e<s){double t=s;s=e;e=t;}s=Math.Max(0,Math.Min(s,dur));e=Math.Max(0,Math.Min(e,dur));
  if(e-s<0.01){hasSelection=false;rangeHint.Text="区间太短（需至少 0.01 秒），未应用";wave.SetSelection(0,0,false);return;}
  hasSelection=true;selectionStart=s;selectionEnd=e;selStartBox.Text=Fmt(s);selEndBox.Text=Fmt(e);wave.SetSelection(s,e,true);
  rangeHint.Text="区间："+Fmt(s)+" — "+Fmt(e)+"（"+(e-s).ToString("0.00")+" s）"+(Loop?" · 循环播放选区":" · 播放到终点停止");
  if(playing){try{players[active].Position=TimeSpan.FromSeconds(s);}catch{}}
 }
 void ApplyFromBoxes(){
  double s,e;if(!ParseTime(selStartBox.Text,out s)||!ParseTime(selEndBox.Text,out e)){rangeHint.Text="区间输入无效，请使用秒或 m:ss.s";return;}
  ApplySelection(s,e,false);statusText.Text=hasSelection?"已应用区间":"区间未应用";
 }
 void SetBoundary(bool start){
  double dur=Duration.TotalSeconds;if(dur<=0){statusText.Text="载入音频后才能设置区间";return;}double pos=CurrentPositionSeconds();
  double s=start?pos:(hasSelection?selectionStart:0);double e=start?(hasSelection?selectionEnd:dur):pos;if(!start&&!hasSelection)s=0;
  if(e<pos&&!start){e=dur;}
  ApplySelection(s,e,false);
 }
 void ClearSelection(){hasSelection=false;selStartBox.Text="";selEndBox.Text="";rangeHint.Text="区间：未选择（拖动波形选择；循环将播放选区或整段）";wave.SetSelection(0,0,false);}
 void OpenFolder(){
  try{string f=files[active];if(string.IsNullOrEmpty(f)||!File.Exists(f)){statusText.Text="尚未载入音频";return;}Process.Start("explorer.exe","/select,\""+f+"\"");}catch(Exception ex){statusText.Text="无法打开目录："+ex.Message;}
 }
 public void Shutdown(){
  playing=false;pendingPlay[0]=pendingPlay[1]=false;timer.Stop();
  for(int i=0;i<2;i++){try{players[i].Stop();players[i].Close();}catch{}}
 }
}
