using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 const int clipRate=48000;
 [DllImport(dll)] static extern int playPreview(int device,float[] data,int count,float gain);
 [DllImport(dll,EntryPoint="stopPreview")] static extern void stopPreviewDevice();
 DateTime previewDeadline;
 bool clipBusy;
 Button takeButton;
 string playingClip="";
 DispatcherTimer playbackPoll;
 TextBlock playingLabel;
 internal double previewLength;
 void stopPreview(){
  if(playbackPoll!=null)playbackPoll.Stop();
  stopPreviewDevice();playingClip="";
 }
 void leavePreview(){stopPreview();playingLabel=null;}
 string previewText(){
  if(head==null||head.cable||!heads.Contains(head))return "未选择监听设备，请在设备与路由中选择耳机";
  return (playingClip.Length==0?"仅本机试听":"正在试听 "+playingClip)+"   ·   "+head.name;
 }
 void audition(float[] clip,string label){
  stopPreview();
  if(running||externalRvcActive||clip==null||head==null||head.cable||!heads.Contains(head)||(routed&&dest.id==head.id)){error="请先停止实时变声，选择独立的监听耳机";return;}
  if(mix.ear<=-60){error="请在混音页调高耳返音量";return;}
  if(playPreview(head.index,clip,clip.Length,(float)Math.Pow(10,mix.ear/20))==0){error="监听设备不可用，请检查占用或重新检测";return;}
  error="";playingClip=label;
  if(playingLabel!=null)playingLabel.Text=previewText();
  previewDeadline=DateTime.UtcNow.AddSeconds((double)clip.Length/clipRate+.2);startPreviewTimer();
 }
 void startPreviewTimer(){
  if(playbackPoll==null){playbackPoll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};playbackPoll.Tick+=delegate{if(DateTime.UtcNow>=previewDeadline)stopPreview();};}
  playbackPoll.Start();
 }
 void finishTake(bool convert){}
}
