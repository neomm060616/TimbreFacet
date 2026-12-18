using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading.Tasks;
partial class MainWindow {
 const int protocol084=0x564D8401;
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
static int worker084(){
  try{
   using(var input=new BinaryReader(Console.OpenStandardInput()))
   using(var writer=new BinaryWriter(Console.OpenStandardOutput())){
    if(input.ReadInt32()!=protocol084)return 2;
    var token=input.ReadBytes(16);if(token.Length!=16)return 2;
    int count=input.ReadInt32();bool reference=input.ReadBoolean();
    var folder=local084Path(input);var index=local084Path(input);
    if(reference||index!=null&&(folder==null||!index.EndsWith(".f32",StringComparison.OrdinalIgnoreCase)))return 3;
    var settings=readFloats084(input,26);var mixValues=readFloats084(input,7);var parameters=readFloats084(input,7);
    var source=readFloats084(input,count);
    if(configure(settings,null,index)==0)return 4;
    mixSettings(mixValues,1);
    var output=new float[count];
    if(convertClip(source,count,output,parameters,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"onnxruntime.dll"),folder)==0)return 5;
    if(!output.Any(x=>Math.Abs(x)>.0001))return 6;
    writer.Write(protocol084);writer.Write(token);writer.Write(count);writeFloats084(writer,output);writer.Flush();return 0;
   }
  }catch{return 7;}
 }
 static float[] offlineJob084(float[] source,Mix m,float[] p,string folder){
  if(source==null||source.Length==0||source.Length>48000*600||m.k.Length!=26||p.Length!=7)throw new InvalidDataException("离线转换参数无效");
  var exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
  var start=new ProcessStartInfo(exe,"--offline-084"){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true};
  var id=Guid.NewGuid().ToByteArray();
  using(var child=Process.Start(start))using(var lifetime=bindOffline084(child)){
   var exchange=Task.Run(delegate{
    using(var writer=new BinaryWriter(child.StandardInput.BaseStream)){
     writer.Write(protocol084);writer.Write(id);writer.Write(source.Length);writer.Write(false);
     sendPath084(writer,folder);sendPath084(writer,null);writeFloats084(writer,m.k);
     writeFloats084(writer,new[]{m.input,m.send,m.ear,m.pitch,m.gate,m.chunk,m.blend});writeFloats084(writer,p);writeFloats084(writer,source);writer.Flush();
    }
    using(var reader=new BinaryReader(child.StandardOutput.BaseStream)){
     if(reader.ReadInt32()!=protocol084||!reader.ReadBytes(16).SequenceEqual(id)||reader.ReadInt32()!=source.Length)throw new InvalidDataException("响应不匹配");
     return readFloats084(reader,source.Length);
    }
   });
   try{
    if(!exchange.Wait(600000)||!child.WaitForExit(5000))throw new InvalidDataException("离线转换超时，已终止独立任务");
    if(child.ExitCode!=0)throw new InvalidDataException("离线进程异常退出");
    return exchange.Result;
   }catch(AggregateException){throw new InvalidDataException("离线转换失败，请检查模型、索引和计算后端");}
   finally{if(!child.HasExited){try{child.Kill();child.WaitForExit(3000);}catch{}}}
  }
 }
 static int rvcOfflineCli(string[] args){
  if(args.Length<5)return 2;
  string model=args[2],input=args[3],output=args[4];
   try{
   var data=new float[60*48000+1];int n=decodeFile(input,data,data.Length);
   if(n<=0)throw new InvalidDataException("无法解码输入 WAV/MP3/FLAC");if(n==data.Length)throw new InvalidDataException("输入音频超过 60 秒");
   Array.Resize(ref data,n);
   var m=new Mix();m.dir=model;var p=new float[]{0,0,1,1,1,0,1};
   var result=offlineJob084(data,m,p,model);
   using(var w=new BinaryWriter(new FileStream(output,FileMode.Create,FileAccess.Write)))
   using(var s=new MemoryStream()){
     for(int i=0;i<n;i++){short v=(short)Math.Round(Math.Max(-1,Math.Min(1,result[i]))*32767);var b=BitConverter.GetBytes(v);s.Write(b,0,2);}
     byte[] pcm=s.ToArray();
     w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Length);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(48000);w.Write(96000);w.Write((short)2);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length);w.Write(pcm);
   }
   return 0;
  }catch(Exception ex){Console.Error.WriteLine("rvc offline: "+ex.Message);return 1;}
 }
}
