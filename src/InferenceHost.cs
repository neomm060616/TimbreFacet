using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Media;

partial class MainWindow {
 bool inferenceBusy;
 string inferenceStatus="";
 string inferenceDetail="";
 string inferenceError="";
 SoundPlayer inferencePlayer;

 string inferenceF0Name(){
  int a=(int)Math.Round(conf.ai.k[21]);
  return a==1?"YIN":a==2?"RMVPE":a==3?"FCPE":a==4?"Harvest":a==5?"CREPE":"PM";
 }
 string inferenceOutputPath(){
  if(!string.IsNullOrWhiteSpace(conf.inferOutput))return conf.inferOutput.Trim();
  if(!string.IsNullOrWhiteSpace(conf.inferInput)){
   try{
    string dir=Path.GetDirectoryName(conf.inferInput);
    if(localFolder(dir))return Path.Combine(dir,Path.GetFileNameWithoutExtension(conf.inferInput)+"_rvc.wav");
   }catch{}
  }
  try{return Path.Combine(conf.path,"inference_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".wav");}catch{return "";}
 }
 void chooseInferenceInput(){
  if(inferenceBusy)return;
  var d=new Microsoft.Win32.OpenFileDialog{Title="选择要转换的音频",Filter="音频文件|*.wav;*.mp3;*.flac;*.m4a;*.aac;*.ogg|所有文件|*.*",CheckFileExists=true};
  if(d.ShowDialog()!=true)return;
  if(!localFolder(Path.GetDirectoryName(d.FileName))){error="请选择本地音频文件";return;}
  conf.inferInput=d.FileName;
  if(string.IsNullOrWhiteSpace(conf.inferOutput))conf.inferOutput=inferenceOutputPath();
  save();error="";render();
 }
 void chooseInferenceOutput(){
  if(inferenceBusy)return;
  var d=new Microsoft.Win32.SaveFileDialog{Title="选择输出 WAV 位置",Filter="WAV 音频|*.wav",DefaultExt=".wav",FileName=string.IsNullOrEmpty(inferenceOutputPath())?"output_wav":Path.GetFileNameWithoutExtension(inferenceOutputPath())};
  if(d.ShowDialog()!=true)return;
  if(!localFolder(Path.GetDirectoryName(d.FileName))){error="请选择本地输出目录";return;}
  conf.inferOutput=d.FileName.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)?d.FileName:d.FileName+".wav";
  save();error="";render();
 }
 void openInferenceFolder(){
  try{
   string path=inferenceOutputPath();
   if(!string.IsNullOrEmpty(path)){string dir=Path.GetDirectoryName(path);if(localFolder(dir)){Process.Start("explorer.exe","\""+dir+"\"");return;}}
   Directory.CreateDirectory(conf.path);Process.Start("explorer.exe","\""+conf.path+"\"");
  }catch(Exception ex){error="无法打开输出目录："+ex.Message;}
 }
 void playInferenceResult(){
  string path=inferenceOutputPath();
  if(string.IsNullOrEmpty(path)||!File.Exists(path)){error="还没有可播放的推理输出";render();return;}
  try{
   stopInferencePlayback();
   inferencePlayer=new SoundPlayer(path);
   inferencePlayer.Play();
   error="正在播放推理结果";
  }catch(Exception ex){error="无法播放推理结果："+ex.Message;}
  render();
 }
 void stopInferencePlayback(){
  try{if(inferencePlayer!=null){inferencePlayer.Stop();inferencePlayer.Dispose();}}catch{}
  inferencePlayer=null;
 }
 float[] resampleInference084(float[] source,int from,int to){
  if(source==null||source.Length==0||to<=0||to==from)return source;
  int n=(int)Math.Round(source.Length*(double)to/from);
  if(n<1)n=1;
  var dst=new float[n];
  double step=(double)from/to;
  double cutoff=to<from?(double)to/from:1.0;
  const int taps=16;
  for(int i=0;i<n;i++){
   double center=i*step;
   int start=(int)Math.Floor(center)-taps;
   int end=(int)Math.Floor(center)+taps+1;
   double sum=0,weightSum=0;
   for(int j=start;j<end;j++){
    if(j<0||j>=source.Length)continue;
    double x=center-j;
    double t=x/taps;
    double window=0.42+0.5*Math.Cos(Math.PI*t)+0.08*Math.Cos(2*Math.PI*t);
    double sinc;
    if(Math.Abs(x)<1e-9)sinc=cutoff;
    else sinc=Math.Sin(Math.PI*x*cutoff)/(Math.PI*x*cutoff);
    double w=window*sinc;
    sum+=source[j]*w;weightSum+=w;
   }
   dst[i]=(float)(weightSum==0?0:sum/weightSum);
  }
  return dst;
 }
 bool writeInferenceWav084(string output,float[] result,int sampleRate){
  string tmp=output+".tmp-"+Process.GetCurrentProcess().Id;
  try{
   using(var w=new BinaryWriter(new FileStream(tmp,FileMode.Create,FileAccess.Write)))
   using(var s=new MemoryStream()){
    int n=result.Length;
    for(int i=0;i<n;i++){short v=(short)Math.Round(Math.Max(-1,Math.Min(1,result[i]))*32767);var b=BitConverter.GetBytes(v);s.Write(b,0,2);}
    byte[] pcm=s.ToArray();
    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Length);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(sampleRate);w.Write(sampleRate*2);w.Write((short)2);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length);w.Write(pcm);
   }
   if(File.Exists(output))File.Delete(output);
   File.Move(tmp,output);
   return true;
  }catch{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}return false;}
 }
 string runInferenceCore084(string model,string input,string output,Mix m,int resampleSr){
  var data=new float[60*48000+1];
  int n=decodeFile(input,data,data.Length);
  if(n<=0)throw new InvalidDataException("无法解码输入音频（支持 WAV/MP3/FLAC，最长 60 秒）");
  if(n==data.Length)throw new InvalidDataException("输入音频超过 60 秒");
  Array.Resize(ref data,n);
  var sw=Stopwatch.StartNew();
  var p=new float[]{0,0,1,1,1,0,1};
  int actual=0;var result=offlineJob084(data,m,p,model,a=>actual=a);
  sw.Stop();
  float peak=0;double sum=0;int clipped=0;
  for(int i=0;i<result.Length;i++){
   float a=Math.Abs(result[i]);
   if(float.IsNaN(a)||float.IsInfinity(a))throw new InvalidDataException("输出包含非有限值");
   if(a>peak)peak=a;sum+=result[i]*result[i];if(a>=0.9999f)clipped++;
  }
  if(peak<=0.0001f)throw new InvalidDataException("输出全零，请检查模型与计算后端");
  int outRate=48000;
  if(resampleSr>=16000&&resampleSr!=48000){result=resampleInference084(result,48000,resampleSr);outRate=resampleSr;}
  if(!writeInferenceWav084(output,result,outRate))throw new InvalidDataException("无法写入输出 WAV");
  double peakDb=20*Math.Log10(peak);double rmsDb=10*Math.Log10(sum/Math.Max(1,n));
  return string.Format(CultureInfo.InvariantCulture,"完成 · {0:0.000} 秒 · 峰值 {1:0.00} dB · RMS {2:0.00} dB · {3:0} ms · F0 {4} · 输出 {5} Hz{6}",n/48000.0,peakDb,rmsDb,sw.ElapsedMilliseconds,pitchNames[actual]+(actual!=m.k[21]?"（权重不可用，已回退）":""),outRate,clipped>0?" · 削波 "+clipped:"");
 }
 async void startInference(){
  if(inferenceBusy)return;
  if(trainBusy){error="训练正在运行，请等待完成后再开始模型推理";render();return;}
  if(modelImportBusy){error="模型导入正在进行，请等待完成后再开始模型推理";render();return;}
  if(running){
   if(MessageBox.Show(this,"运行模型推理将先停止实时变声并释放显存，是否继续？","显存互斥",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   stop();
  }
  string model=modelDir;
  if(string.IsNullOrEmpty(model)||!Directory.Exists(model)||!File.Exists(Path.Combine(model,"voice.onnx"))||!File.Exists(Path.Combine(model,"content.onnx"))){error="请选择模型目录（需含 voice.onnx 和 content.onnx）";render();return;}
  string input=conf.inferInput;
  if(string.IsNullOrWhiteSpace(input)||!File.Exists(input)){error="请选择输入音频";render();return;}
  string output=inferenceOutputPath();
  if(string.IsNullOrWhiteSpace(output)){error="请选择输出位置";render();return;}
  if(!output.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))output+=".wav";
  try{
   output=Path.GetFullPath(output);
   if(!localFolder(Path.GetDirectoryName(output))){Directory.CreateDirectory(Path.GetDirectoryName(output));}
  }catch{error="输出路径无效";render();return;}
  try{if(string.Equals(Path.GetFullPath(input),output,StringComparison.OrdinalIgnoreCase)){error="输出不能覆盖输入文件";render();return;}}catch{}
  if(!string.IsNullOrWhiteSpace(conf.inferOutput)&&!string.Equals(conf.inferOutput,output,StringComparison.OrdinalIgnoreCase)){}
  conf.inferOutput=output;
  var m=cloneMix(conf.ai);
  m.dir=model;
  m.speakerModel=conf.inferSpeakerModel;m.speakerId=conf.inferSpeakerId;tryBindModelIndex(model,m);
  if(string.IsNullOrEmpty(m.index))m.index="";
  inferenceBusy=true;inferenceStatus="推理中…";inferenceDetail="";inferenceError="";stopInferencePlayback();error="";save();render();
  string detail=null;string err=null;bool ok=false;
  try{detail=await Task.Run(new Func<string>(()=>runInferenceCore084(model,input,output,m,conf.inferResample)));ok=true;}
  catch(Exception ex){err=ex==null?"未知错误":ex.Message;}
  inferenceBusy=false;inferenceStatus=ok?"完成":"失败";inferenceDetail=ok?detail:"";inferenceError=ok?"":"模型推理失败："+(err??"未知错误");
  error=inferenceError;
  try{File.AppendAllText(Path.Combine(home,"events.log"),DateTime.Now.ToString("o")+" inference "+(ok?"ok":"fail")+" model="+model+" input="+input+" output="+output+" f0="+inferenceF0Name()+(ok?"":" error="+inferenceError)+Environment.NewLine);}catch{}
  save();render();
 }
}
