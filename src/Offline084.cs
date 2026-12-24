using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using System.Globalization;
partial class MainWindow {
 const int protocol084=0x564D8401,protocol084v2=0x564D8402;
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int fileRate(string name);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int decodeFile(string name,[Out]float[] data,int count);
 [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int convertClip(float[] samples,int n,[Out]float[] output,float[] parameters,string runtime,string dir);
 static void writeFloats084(BinaryWriter writer,float[] samples){
  var bytes=new byte[checked(samples.Length*4)];Buffer.BlockCopy(samples,0,bytes,0,bytes.Length);writer.Write(bytes);
 }
 static float[] readFloats084(BinaryReader reader,int count){
  if(count<1||count>48000*600)throw new InvalidDataException();
  byte[] bytes=reader.ReadBytes(count*4);if(bytes.Length!=count*4)throw new EndOfStreamException();
  var result=new float[count];Buffer.BlockCopy(bytes,0,result,0,bytes.Length);
  if(result.Any(x=>float.IsInfinity(x)||float.IsNaN(x)))throw new InvalidDataException();return result;
 }
 [DllImport(dll)] static extern int clipF0();
 static int worker084(){
  try{
   using(var input=new BinaryReader(Console.OpenStandardInput()))
   using(var writer=new BinaryWriter(Console.OpenStandardOutput())){
    int magic=input.ReadInt32();
    if(magic!=protocol084&&magic!=protocol084v2)return 2;
    var token=input.ReadBytes(16);if(token.Length!=16)return 2;
    int count=input.ReadInt32();bool reference=input.ReadBoolean();
    var folder=local084Path(input);var index=local084Path(input);
    if(reference||index!=null&&(folder==null||!index.EndsWith(".f32",StringComparison.OrdinalIgnoreCase)))return 3;
    float[] settings;
    if(magic==protocol084v2){int kCount=input.ReadInt32();if(kCount<26||kCount>29)return 2;settings=readFloats084(input,kCount);if(kCount==26)settings=ExtendK084(settings);}
    else settings=ExtendK084(readFloats084(input,26));
    var cli=Environment.GetCommandLineArgs();
    if(cli.Length>2){
     int id;if(cli.Length!=4||cli[2]!="--speaker"||!int.TryParse(cli[3],out id)||id<0||id>=speakers(folder).speakerCount)return 3;
     settings[28]=id+1;
    }
    var mixValues=readFloats084(input,7);var parameters=readFloats084(input,7);
    var source=readFloats084(input,count);
    if(configureV2(settings,settings.Length,null,index)==0)return 4;
    mixSettings(mixValues,1);
    var output=new float[count];
    if(convertClip(source,count,output,parameters,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"onnxruntime.dll"),folder)==0)return 5;
    if(!output.Any(x=>Math.Abs(x)>.0001))return 6;
    writer.Write(magic);writer.Write(token);writer.Write(count);writeFloats084(writer,output);if(magic==protocol084v2)writer.Write(clipF0());writer.Flush();return 0;
   }
  }catch{return 7;}
 }
 static float[] ExtendK084(float[] k){
  if(k!=null&&k.Length==26){var a=new float[29];Array.Copy(k,a,26);a[26]=50;a[27]=0;a[28]=0;return a;}
  return k;
 }
 static float[] offlineJob084(float[] source,Mix m,float[] p,string folder,Action<int> reportPitch=null,CancellationToken cancel=default(CancellationToken)){
  if(source==null||source.Length==0||source.Length>48000*600||m.k==null||(m.k.Length!=26&&m.k.Length!=29)||p.Length!=7)throw new InvalidDataException("离线转换参数无效");
  if(m.k.Length==26)m.k=ExtendK084(m.k);
  var exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
  var start=new ProcessStartInfo(exe,"--offline-084"+(m.k[28]>0?" --speaker "+((int)m.k[28]-1):"")){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true};
  var id=Guid.NewGuid().ToByteArray();
  using(var child=Process.Start(start))using(var lifetime=bindOffline084(child)){
   var exchange=Task.Run(delegate{
    using(var writer=new BinaryWriter(child.StandardInput.BaseStream)){
     writer.Write(protocol084v2);writer.Write(id);writer.Write(source.Length);writer.Write(false);
     sendPath084(writer,folder);sendPath084(writer,m.index??"");writer.Write(m.k.Length);writeFloats084(writer,m.k);
     writeFloats084(writer,new[]{m.input,m.send,m.ear,m.pitch,m.gate,m.chunk,m.blend});writeFloats084(writer,p);writeFloats084(writer,source);writer.Flush();
    }
    using(var reader=new BinaryReader(child.StandardOutput.BaseStream)){
     if(reader.ReadInt32()!=protocol084v2||!reader.ReadBytes(16).SequenceEqual(id)||reader.ReadInt32()!=source.Length)throw new InvalidDataException("响应不匹配");
     var audio=readFloats084(reader,source.Length);int actual=reader.ReadInt32();if(actual<0||actual>5)throw new InvalidDataException();if(reportPitch!=null)reportPitch(actual);return audio;
    }
   });
   try{
    var wait=Stopwatch.StartNew();
    while(!exchange.IsCompleted){
     if(cancel.IsCancellationRequested){
      try{if(!child.HasExited)child.Kill();}catch{}
      throw new OperationCanceledException(cancel);
     }
     if(wait.ElapsedMilliseconds>600000)throw new InvalidDataException("离线转换超时，已终止独立任务");
     exchange.Wait(100);
    }
    if(cancel.IsCancellationRequested)throw new OperationCanceledException(cancel);
    if(!exchange.Wait(5000)||!child.WaitForExit(5000))throw new InvalidDataException("离线转换超时，已终止独立任务");
    if(child.ExitCode!=0)throw new InvalidDataException("离线进程异常退出");
    return exchange.Result;
   }catch(AggregateException ex){
    string detail=ex.InnerException==null?ex.Message:ex.InnerException.Message;
    try{if(child.HasExited)detail+=", exit="+child.ExitCode;}catch{}
    throw new InvalidDataException("离线转换失败，请检查模型、索引和计算后端（"+detail+"）");
   }
   finally{if(!child.HasExited){try{child.Kill();child.WaitForExit(3000);}catch{}}}
  }
 }
 static int modelDimOffline084(string dir){
  try{
   string f=Path.Combine(dir??"","voice.meta.json");
   if(File.Exists(f)){
    var meta=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(f));
    if(meta!=null&&meta.ContainsKey("featureDim")){int d=Convert.ToInt32(meta["featureDim"]);if(d==256||d==768)return d;}
   }
  }catch{}
  return 768;
 }
 static bool localIndexOk084(string path,out long rows,string modelDir=null){
   rows=0;
   try{
    if(string.IsNullOrWhiteSpace(path)||!path.EndsWith(".f32",StringComparison.OrdinalIgnoreCase)||!File.Exists(path))return false;
    long stride=(long)modelDimOffline084(modelDir)*4;long n=new FileInfo(path).Length;if(n<=0||n%stride!=0||n>4096L*stride)return false;rows=n/stride;return true;
  }catch{return false;}
 }
 static bool parseFloat084(string text,float min,float max,out float value){
  value=0;if(!float.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value))return false;
  return !float.IsNaN(value)&&!float.IsInfinity(value)&&value>=min&&value<=max;
 }
 static int rvcOfflineCli(string[] args){
  if(args.Length<5){Console.Error.WriteLine("usage: TimbreFacet.exe --rvc-offline <modelDir> <in> <out> [--speaker id] [--pitch f] [--formant f] [--index auto|none|path.f32] [--index-rate f] [--protect f] [--rms f] [--f0 pm|yin|rmvpe|fcpe|harvest|crepe] [--chunk 0|70|90|110|140] [--json]");return 2;}
  string model=null,input=null,output=null,indexArg="auto",f0Arg="pm";bool jsonOut=false;float pitch=0,formant=0,indexRate=0,protect=0.5f,rms=0;int chunk=0;int? sid=null;
  var positional=new List<string>();
  try{
   for(int i=2;i<args.Length;i++){
    string a=args[i];
    if(a=="--json"){jsonOut=true;continue;}
    if(a.StartsWith("--")){
     if(i+1>=args.Length)throw new InvalidDataException("缺少参数值: "+a);
     string v=args[++i];
     if(a=="--speaker")sid=int.Parse(v);else if(a=="--pitch"){if(!parseFloat084(v,-24,24,out pitch))throw new InvalidDataException("--pitch 超出 -24..24");}
     else if(a=="--formant"){if(!parseFloat084(v,-8,8,out formant))throw new InvalidDataException("--formant 超出 -8..8");}
     else if(a=="--index")indexArg=v;
     else if(a=="--index-rate"){if(!parseFloat084(v,0,100,out indexRate))throw new InvalidDataException("--index-rate 超出 0..100");}
     else if(a=="--protect"){if(!parseFloat084(v,0,0.5f,out protect))throw new InvalidDataException("--protect 超出 0..0.5");}
     else if(a=="--rms"){if(!parseFloat084(v,0,100,out rms))throw new InvalidDataException("--rms 超出 0..100");}
     else if(a=="--f0")f0Arg=v;
     else if(a=="--chunk"){int c;if(!int.TryParse(v,out c)||(c!=0&&c!=70&&c!=90&&c!=110&&c!=140))throw new InvalidDataException("--chunk 仅支持 0/70/90/110/140");chunk=c;}
     else throw new InvalidDataException("未知参数: "+a);
     continue;
    }
    positional.Add(a);
   }
   if(positional.Count<3)throw new InvalidDataException("缺少 modelDir/input/output");
   model=Path.GetFullPath(positional[0]);input=positional[1];output=positional[2];
   if(!Directory.Exists(model)||!File.Exists(Path.Combine(model,"voice.onnx"))||!File.Exists(Path.Combine(model,"content.onnx")))throw new InvalidDataException("模型目录缺少 voice.onnx 或 content.onnx");
   if(!File.Exists(input))throw new InvalidDataException("输入文件不存在");
   var m=new Mix();m.dir=model;m.pitch=0;m.k[14]=formant;m.k[21]=0;m.k[22]=indexRate;m.k[26]=protect*100f;m.k[27]=0;var sp=speakers(model);m.speakerId=sid??sp.speakerId;if(m.speakerId<0||m.speakerId>=sp.speakerCount)throw new InvalidDataException("--speaker out of range");m.k[28]=m.speakerId+1;m.k[15]=rms;m.chunk=chunk;m.pitch=pitch;m.index="";
   if(indexArg=="auto"||indexArg=="none"){
    if(indexArg=="auto"){string auto=speakerFile(model,m.speakerId);long rr;if(localIndexOk084(auto,out rr,model))m.index=auto;}
   }else{
    long rr;if(!localIndexOk084(indexArg,out rr,model))throw new InvalidDataException("--index 需要合法本地 .f32（1–4096 行）");
    m.index=Path.GetFullPath(indexArg);
   }
   string f0Used="pm";bool f0Fallback=false;
   if(f0Arg=="harvest"||f0Arg=="crepe")m.k[21]=f0Arg=="harvest"?4:5;else if(f0Arg=="yin"){m.k[21]=1;f0Used="yin";}
   else if(f0Arg=="rmvpe"||f0Arg=="fcpe"){
    m.k[21]=f0Arg=="rmvpe"?2:3;
   }else if(f0Arg!="pm")throw new InvalidDataException("--f0 仅支持 pm/yin/rmvpe/fcpe/harvest/crepe");
   var data=new float[60*48000+1];int n=decodeFile(input,data,data.Length);
   if(n<=0)throw new InvalidDataException("无法解码输入 WAV/MP3/FLAC");if(n==data.Length)throw new InvalidDataException("输入音频超过 60 秒");
   Array.Resize(ref data,n);
   var sw=Stopwatch.StartNew();var p=new float[]{0,0,1,1,1,0,1};var result=offlineJob084(data,m,p,model,a=>{f0Used=pitchNames[a].ToLowerInvariant();f0Fallback=a!=m.k[21];});sw.Stop();
   if(f0Fallback)Console.Error.WriteLine("warn: "+f0Arg+" 权重缺失、格式不兼容或运行失败，已回退 PM");
   float peak=0;double sum=0;int clipped=0;for(int i=0;i<result.Length;i++){float a=Math.Abs(result[i]);if(a>peak)peak=a;sum+=result[i]*result[i];if(a>=0.9999f)clipped++;if(float.IsNaN(a)||float.IsInfinity(a))throw new InvalidDataException("输出包含非有限值");}
   if(peak<=0.0001f)throw new InvalidDataException("输出全零，请检查模型与计算后端");
   using(var w=new BinaryWriter(new FileStream(output,FileMode.Create,FileAccess.Write)))
   using(var s=new MemoryStream()){
    for(int i=0;i<n;i++){short v=(short)Math.Round(Math.Max(-1,Math.Min(1,result[i]))*32767);var b=BitConverter.GetBytes(v);s.Write(b,0,2);}
    byte[] pcm=s.ToArray();
    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Length);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(48000);w.Write(96000);w.Write((short)2);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length);w.Write(pcm);
   }
   if(jsonOut){
    double peakDb=peak>0?20*Math.Log10(peak):-999;double rmsDb=sum>0?10*Math.Log10(sum/n):-999;long rows=0;localIndexOk084(m.index,out rows,m.dir);
    Console.Out.WriteLine(string.Format(CultureInfo.InvariantCulture,"{{\"ok\":true,\"duration\":{0:0.000},\"sampleRate\":48000,\"peakDb\":{1:0.00},\"rmsDb\":{2:0.00},\"clipped\":{3},\"elapsedMs\":{4:0},\"f0Used\":\"{5}\",\"f0Fallback\":{6},\"indexRows\":{7},\"pitch\":{8:0.##},\"protect\":{9:0.00}}}",n/48000.0,peakDb,rmsDb,clipped,sw.ElapsedMilliseconds,f0Used,f0Fallback?"true":"false",rows,pitch,protect));
   }
   return 0;
  }catch(Exception ex){Console.Error.WriteLine("rvc offline: "+ex.Message);return 1;}
 }
 static string modelsBaseDir(){
  try{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models","rvc","_base");}catch{return "_base";}
 }
}
