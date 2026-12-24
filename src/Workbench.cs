using System;
using System.Linq;
using System.Speech.Synthesis;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 static int speechWorker(){
  Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true});
  try{
   var data=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(new StreamReader(Console.OpenStandardInput(),Encoding.UTF8).ReadToEnd());
   using(var s=new SpeechSynthesizer()){
    var voice=s.GetInstalledVoices().Where(x=>x.Enabled).Select(x=>x.VoiceInfo).First(x=>x.Culture.Name+" "+x.Name==data["voice"]);
    s.SelectVoice(voice.Name);s.Rate=int.Parse(data["rate"]);s.Volume=int.Parse(data["volume"]);
    int pitch=int.Parse(data["pitch"]);if(Math.Abs(pitch)>10||string.IsNullOrWhiteSpace(data["text"]))throw new ArgumentException("检查文本和音高");
    string path=Path.GetFullPath(data["output"]);Directory.CreateDirectory(Path.GetDirectoryName(path));
    string tmp=path+"."+Guid.NewGuid()+".wav";
    try{
     s.SetOutputToWaveFile(tmp);
     s.SpeakProgress+=delegate(object o,SpeakProgressEventArgs e){Console.WriteLine("朗读 "+e.Text);};
     s.SpeakSsml("<speak version=\"1.0\" xmlns=\"http://www.w3.org/2001/10/synthesis\" xml:lang=\""+voice.Culture.Name+"\"><prosody pitch=\""+(pitch>=0?"+":"")+pitch+"st\">"+System.Security.SecurityElement.Escape(data["text"])+"</prosody></speak>");
     s.SetOutputToNull();File.Copy(tmp,path,true);Console.WriteLine(path);
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
   }
   return 0;
  }catch(Exception ex){Console.WriteLine(ex.Message);return 1;}
 }
 void workbench(string kind){go(kind=="TTS"?9:kind=="人声分离"?10:11);}
 FrameworkElement workbenchPage014(string kind){
  var panel=new StackPanel{Margin=new Thickness(20)};
  var win=this;
  var fields=new Dictionary<string,Func<string>>();
  Action<string,string,string,string> field=(key,label,value,type)=>{
   panel.Children.Add(pad(T(label),0,8,0,4));
   if(type=="list"){
    var c=new ComboBox{ItemsSource=value.Split('|'),SelectedIndex=0,MinHeight=28};
    System.Windows.Automation.AutomationProperties.SetName(c,label);panel.Children.Add(c);fields[key]=()=>Convert.ToString(c.SelectedItem);return;
   }
   var line=new DockPanel();panel.Children.Add(line);
   var t=new TextBox{Text=value,MinHeight=28,AcceptsReturn=key=="text",TextWrapping=TextWrapping.Wrap};
   System.Windows.Automation.AutomationProperties.SetName(t,label);
   if(key=="text")t.MinHeight=120;
   if(type!=""){
    var browse=new Button{Content="浏览",Width=65};
    DockPanel.SetDock(browse,Dock.Right);line.Children.Add(browse);
    browse.Click+=delegate{
     if(type=="dir"){using(var d=new System.Windows.Forms.FolderBrowserDialog())if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK)t.Text=d.SelectedPath;}
     else{Microsoft.Win32.FileDialog d=type=="save"?(Microsoft.Win32.FileDialog)new Microsoft.Win32.SaveFileDialog{DefaultExt=".wav"}:new Microsoft.Win32.OpenFileDialog();if(d.ShowDialog(win)==true)t.Text=d.FileName;}
    };
   }
   line.Children.Add(t);fields[key]=()=>t.Text;
  };
  string script="rvc_model_tools.py";
  if(kind=="模型处理"){
   field("op","操作  merge 融合 / extract 提取 / info 修改说明 / inspect 查看","merge|extract|info|inspect","list");
   field("a","模型 A 或训练检查点","","file");field("b","模型 B（融合）","","file");
   field("alpha","A 权重","0.5","");field("sr","采样率","40k|32k|48k","list");
   field("version","版本","v2|v1","list");field("f0","F0","1|0","list");
   field("name","另存名称（不含扩展名）","","");field("info","说明","","");
  }
  if(kind=="人声分离"){
   script="separate.py";
   field("input","音频文件","","file");field("batch","批量目录（优先）","","dir");
   field("output","输出目录","","dir");field("model","分离模型","去伴奏|去混响|去混响（激进）|去伴奏（激进）|提主旋律","list");
   field("format","输出格式","wav|flac|mp3|m4a","list");field("dtype","DirectML 精度","auto|fp16|fp32","list");
  }
  if(kind=="TTS"){
   using(var synth=new SpeechSynthesizer()){
    var voices=synth.GetInstalledVoices().Where(x=>x.Enabled).Select(x=>x.VoiceInfo.Culture.Name+" "+x.VoiceInfo.Name).ToArray();
    if(voices.Length==0){return box(stack(title("没有可用的离线语音"),gap(),wrapNote("安装 Windows 语音包后可使用文本转语音。"),gap(),btn("重新检测",()=>{toolPages014.Remove(9);render();})));}
    field("voice","语言与音色",string.Join("|",voices),"list");
   }
   field("text","合成文本","","");field("rate","语速 -10 至 10","0","");field("pitch","音高 -10 至 10 半音","0","");
   field("volume","音量 0 至 100","90","");field("output","WAV 文件",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"speech-"+DateTime.Now.ToString("yyyyMMddHHmmss")+".wav"),"save");
  }
  var log=new TextBox{IsReadOnly=true,Height=150,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var bar=new ProgressBar{Height=6,Margin=new Thickness(0,12,0,8)};
  panel.Children.Add(bar);
  var actions=new StackPanel{Orientation=Orientation.Horizontal};panel.Children.Add(actions);panel.Children.Add(log);
  var start=btn("开始",()=>{},"main");start.Width=100;var cancel=btn("停止",null,"danger");cancel.Width=100;cancel.Margin=new Thickness(8,0,8,0);
  actions.Children.Add(start);actions.Children.Add(cancel);
  if(kind=="TTS"){
   actions.Children.Add(btn("试听",()=>{try{new System.Media.SoundPlayer(fields["output"]()).Play();}catch(Exception ex){log.Text=ex.Message;}}));
   actions.Children.Add(btn("打开目录",()=>{try{Process.Start("explorer.exe","\""+Path.GetDirectoryName(fields["output"]())+"\"");}catch(Exception ex){log.Text=ex.Message;}}));
   actions.Children.Add(btn("送入音频变声",()=>{string file=fields["output"]();if(!File.Exists(file)){log.Text="请先生成 WAV";return;}conf.inferInput=file;save();log.Text="已送入音频变声页面："+file;go(7);},"accent"));
  }
  bool cancelled=false;Process proc=null;Microsoft.Win32.SafeHandles.SafeFileHandle job=null;TaskItem014 toolTask014=null;
  Action kill=delegate{if(job!=null)job.Dispose();try{if(proc!=null&&!proc.HasExited)proc.Kill();}catch{}};
  cancel.Click+=delegate{cancelled=true;cancel.IsEnabled=false;if(toolTask014!=null)AppendTaskLog014(toolTask014,"用户请求取消 "+kind);kill();};toolStops014.Add(kill);
  Action startAction=null;
  startAction=async delegate{
   try{
    bool heavy=kind=="模型处理";
    string block=TaskBlockingReason014(heavy,kind);if(block!=""){log.Text=block+"\r\n";error=block;return;}
    var data=new Dictionary<string,string>();foreach(var item in fields)data[item.Key]=item.Value();
    var psi=new ProcessStartInfo(importPython084(),"-X utf8 -IBu \""+Path.Combine(rootDir,"tools",script)+"\""){WorkingDirectory=rootDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
    if(kind=="TTS"){psi.FileName=Path.Combine(rootDir,"TimbreFacet.exe");psi.Arguments="--tts";}
    var bytes=Encoding.UTF8.GetBytes(json.Serialize(data));log.Text="启动中…\r\n";
    cancelled=false;
    var task=BeginTask014("模型工具 · "+(data.ContainsKey("op")?data["op"]:kind),heavy?"模型工具":"TTS",heavy,()=>{cancelled=true;kill();},()=>startAction(),"脚本 "+script+"\n输入 "+(data.ContainsKey("a")?data["a"]:"")+"\n名称 "+(data.ContainsKey("name")?data["name"]:""));
    toolTask014=task;MarkTaskRunning014(task);
    proc=Process.Start(psi);toolTasks014[kind]="运行中";job=bindOffline084(proc);start.IsEnabled=false;cancel.IsEnabled=bar.IsIndeterminate=true;
    DataReceivedEventHandler append=(s,e)=>{if(e.Data!=null){AppendTaskLog014(task,e.Data);log.Dispatcher.BeginInvoke(new Action(()=>{log.AppendText(e.Data+"\r\n");log.ScrollToEnd();}));}};
    proc.OutputDataReceived+=append;proc.ErrorDataReceived+=append;proc.BeginOutputReadLine();proc.BeginErrorReadLine();
    proc.StandardInput.BaseStream.Write(bytes,0,bytes.Length);proc.StandardInput.Close();
    var p=proc;await Task.Run(delegate{p.WaitForExit();});
    string resultText=cancelled?"已取消":p.ExitCode==0?"完成":"失败 "+p.ExitCode;
    toolTasks014[kind]=cancelled?"已取消":p.ExitCode==0?"完成":"失败 "+p.ExitCode;
    log.AppendText(cancelled?"已取消\r\n":p.ExitCode==0?"完成\r\n":"停止或失败 "+p.ExitCode+"\r\n");
    FinishTask014(task,cancelled?"已取消":p.ExitCode==0?"成功":"失败",null,resultText);
   }catch(Exception ex){toolTasks014[kind]="失败";try{log.AppendText(ex.Message);}catch{}if(toolTask014!=null)FinishTask014(toolTask014,"失败",null,"模型工具失败："+ex.Message);}
   finally{kill();try{if(job!=null)job.Dispose();}catch{}job=null;if(proc!=null)proc.Dispose();proc=null;start.IsEnabled=true;cancel.IsEnabled=bar.IsIndeterminate=false;toolTask014=null;}
  };
  start.Click+=delegate{startAction();};
  return panel;
 }
 F modelToolsPage014(){
  F legacy=workbenchPage014("模型处理");
  var top=box(stack(title("模型工具（process_ckpt 原生入口）"),gap(),
   wrapNote("保留原真实后端：tools/rvc_model_tools.py 的 merge（融合）/ extract（提取）/ info（修改说明）/ inspect（查看）。输入 .pth 为训练检查点或模型；A 必填，B 仅在融合时必填，另存名称不含扩展名。每次运行已接入统一任务管理，保留 Process/Job 取消。"),
   gap(4),wrapNote("运行前请先停止实时变声；同一时间只允许一个高负载任务。模型工具进程使用独立 Job 对象，取消或关闭窗口会终止子进程树。")),"card",12);
  return stack(top,gap(),legacy);
 }
}
