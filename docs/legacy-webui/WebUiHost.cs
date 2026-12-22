using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 [StructLayout(LayoutKind.Explicit,Size=144)] struct JobExt084{[FieldOffset(16)] public uint LimitFlags;}
 [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode,EntryPoint="CreateJobObjectW")] static extern IntPtr CreateJobObjectUi(IntPtr attr,string name);
 [DllImport("kernel32.dll",SetLastError=true,EntryPoint="SetInformationJobObject")] static extern bool SetInformationJobObjectUi(IntPtr job,int cls,ref JobExt084 info,uint len);
 [DllImport("kernel32.dll",SetLastError=true,EntryPoint="AssignProcessToJobObject")] static extern bool AssignProcessToJobObjectUi(IntPtr job,IntPtr process);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool CloseHandle(IntPtr h);
 Process webUiProcess;IntPtr webUiJob=IntPtr.Zero;int webUiPort;string webUiUrl="";
 bool webUiBusy;StringBuilder webUiLog=new StringBuilder();
 string webUiPythonUsed="";string webUiScriptUsed="";string webUiBackendDir="";int webUiActiveJobs;
 string webUiMode="workbench";
 bool webUiRunning{get{try{return webUiProcess!=null&&!webUiProcess.HasExited;}catch{return false;}}}
 string webUiFolder{get{return Path.Combine(rootDir,"webui");}}
 string webUiScript{
  get{string a=Path.Combine(webUiFolder,"workbench.py");if(File.Exists(a))return a;return Path.Combine(rootDir,"tools","workbench.py");}
 }
 string webUiScriptMode{get{return File.Exists(Path.Combine(webUiFolder,"workbench.py"))?"标准 webui/workbench.py":"兜底 tools/workbench.py";}}
 string webUiSourceDir{
  get{
   var cands=new List<string>();
   string env=Environment.GetEnvironmentVariable("RVC_WEBUI_SOURCE");
   if(!string.IsNullOrEmpty(env))cands.Add(env.Trim().TrimEnd('\\'));
   cands.Add(Path.Combine(webUiFolder,"rvc_webui"));
   cands.Add(Path.Combine(rootDir,"rvc_webui"));
   try{
    string cur=rootDir.TrimEnd('\\');
    for(int i=0;i<5;i++){cur=Path.GetDirectoryName(cur);if(string.IsNullOrEmpty(cur))break;cands.Add(Path.Combine(cur,"_sources","rvc-webui"));}
   }catch{}
   foreach(var d in cands){
    if(string.IsNullOrEmpty(d))continue;
    try{
     string full=Path.GetFullPath(d);
     if(File.Exists(Path.Combine(full,"webui.py"))&&File.Exists(Path.Combine(full,"train","train.py"))
        &&File.ReadAllText(Path.Combine(full,"webui.py")).IndexOf("TIMBREFACET_LISTEN_HOST",StringComparison.Ordinal)>=0)return full;
    }catch{}
   }
   return "";
  }
 }
 bool webUiOfficialAvailable{get{return !string.IsNullOrEmpty(webUiSourceDir);}}
 string webUiModeLabel{get{return webUiMode=="official"?"官方 RVC WebUI":webUiScriptMode;}}
 string webUiLogPath{get{return Path.Combine(home,"webui.log");}}
 static bool isStorePythonStub(string path){return !string.IsNullOrEmpty(path)&&path.IndexOf("\\WindowsApps\\",StringComparison.OrdinalIgnoreCase)>=0;}
 string webUiPython{
  get{
   var candidates=new List<string>();
   string env=Environment.GetEnvironmentVariable("RVC_WEBUI_PYTHON");
   if(!string.IsNullOrEmpty(env))candidates.Add(env);
   candidates.Add(Path.Combine(webUiFolder,".venv","Scripts","python.exe"));
   candidates.Add(Path.Combine(rootDir,"webui","runtime","python.exe"));
   candidates.Add(Path.Combine(rootDir,"runtime","python.exe"));
   string src=webUiSourceDir;
   if(!string.IsNullOrEmpty(src)){
    candidates.Add(Path.Combine(src,".venv","Scripts","python.exe"));
    candidates.Add(Path.Combine(src,"runtime","python.exe"));
   }
   string path=Environment.GetEnvironmentVariable("PATH")??"";
   foreach(string dir in path.Split(';')){
    if(string.IsNullOrWhiteSpace(dir))continue;
    try{candidates.Add(Path.Combine(dir.Trim(),"python.exe"));}catch{}
   }
   foreach(var p in candidates){
    if(string.IsNullOrEmpty(p)||isStorePythonStub(p))continue;
    try{if(File.Exists(p))return p;}catch{}
   }
   return "python.exe";
  }
 }
 bool pythonVersionOk(string py,out string message){
  message="";
  try{
   var psi=new ProcessStartInfo(py,"--version"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   using(var p=Process.Start(psi)){
    if(p==null){message="Python 启动失败";return false;}
    string text=p.StandardOutput.ReadToEnd()+p.StandardError.ReadToEnd();
    if(!p.WaitForExit(4000)){try{p.Kill();}catch{}message="Python --version 超时";return false;}
    int major,minor;match(text,out major,out minor);
    if(major<0){message="无法解析 Python 版本";return false;}
    if(major<3||(major==3&&minor<10)){message="Python 版本过低，需要 3.10+";return false;}
    return true;
   }
  }catch(Exception ex){message="Python 不可用："+ex.Message;return false;}
 }
 static void match(string text,out int major,out int minor){
  major=minor=-1;
  try{
   var m=System.Text.RegularExpressions.Regex.Match(text??"","Python\\s+(\\d+)\\.(\\d+)");
   if(m.Success){major=int.Parse(m.Groups[1].Value);minor=int.Parse(m.Groups[2].Value);}
  }catch{}
 }
 static bool portFree(int p){try{var l=new TcpListener(IPAddress.Loopback,p);l.Start();l.Stop();return true;}catch{return false;}}
 int freeWebUiPort(){for(int p=7865;p<=7899;p++)if(portFree(p))return p;return 0;}
 bool webUiHealthy(int port){
  try{
   var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+"/health");req.Proxy=null;req.Timeout=800;req.ReadWriteTimeout=800;
   using(var r=(HttpWebResponse)req.GetResponse()){
    if(r.StatusCode!=HttpStatusCode.OK)return false;
    string body;
    using(var stream=r.GetResponseStream())
    using(var reader=new StreamReader(stream,Encoding.UTF8)){
     var buffer=new char[4096];int n=reader.Read(buffer,0,buffer.Length);body=new string(buffer,0,n);
    }
    try{
     var ob=json.Deserialize<Dictionary<string,object>>(body);
     if(ob==null||!ob.ContainsKey("ok")||!(ob["ok"] is bool)||!(bool)ob["ok"])return false;
     if(!ob.ContainsKey("app")||Convert.ToString(ob["app"])!="TimbreFacet"){appendWebUiLog("[warn] /health 缺少 app=TimbreFacet，拒绝该端口");return false;}
     return true;
    }catch{return false;}
   }
  }catch{return false;}
 }
 bool webUiOfficialHealthy(int port){
  try{
   var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+"/");req.Proxy=null;req.Timeout=800;req.ReadWriteTimeout=800;req.AllowAutoRedirect=true;
   using(var r=(HttpWebResponse)req.GetResponse()){
    int code=(int)r.StatusCode;
    return code>=200&&code<400;
   }
  }catch{return false;}
 }
 void appendWebUiLog(string s){
  if(s==null)return;
  lock(webUiLog){
   if(webUiLog.Length>20000)webUiLog.Remove(0,10000);
   webUiLog.AppendLine(s);
   try{
    string file=webUiLogPath;
    try{if(File.Exists(file)&&new FileInfo(file).Length>2*1024*1024){string old=file+".old";if(File.Exists(old))File.Delete(old);File.Move(file,old);}}catch{}
    File.AppendAllText(file,"["+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"] "+s+Environment.NewLine,Encoding.UTF8);
   }catch{}
  }
 }
 void bindWebUiJob(Process p){
  try{
   webUiJob=CreateJobObjectUi(IntPtr.Zero,null);
   if(webUiJob==IntPtr.Zero)return;
   var info=new JobExt084{LimitFlags=0x2000};
   if(!SetInformationJobObjectUi(webUiJob,9,ref info,(uint)Marshal.SizeOf(typeof(JobExt084)))||!AssignProcessToJobObjectUi(webUiJob,p.Handle)){CloseHandle(webUiJob);webUiJob=IntPtr.Zero;}
  }catch{webUiJob=IntPtr.Zero;}
 }
 void webUiFetchStatus(){
  if(!webUiRunning||webUiPort<=0)return;
  if(webUiMode!="workbench")return;
  try{
   var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+webUiPort+"/api/status");req.Proxy=null;req.Timeout=1000;req.ReadWriteTimeout=1000;
   using(var r=(HttpWebResponse)req.GetResponse())using(var reader=new StreamReader(r.GetResponseStream(),Encoding.UTF8)){
    var ob=json.Deserialize<Dictionary<string,object>>(reader.ReadToEnd());
    if(ob!=null){
     if(ob.ContainsKey("activeJobs"))try{webUiActiveJobs=Convert.ToInt32(ob["activeJobs"]);}catch{}
     if(ob.ContainsKey("rvcBackendDir"))webUiBackendDir=Convert.ToString(ob["rvcBackendDir"])??"";
    }
   }
  }catch{}
 }
 void startWebUi(){startWebUiCore(webUiOfficialAvailable);}
 void startOfficialWebUi(){
  if(!webUiOfficialAvailable){error="未找到官方 RVC WebUI 源码：请把源码放到 webui\\rvc_webui，或设置 RVC_WEBUI_SOURCE";render();return;}
  startWebUiCore(true);
 }
 void startWorkbenchWebUi(){startWebUiCore(false);}
 async void startWebUiCore(bool official){
  if(webUiBusy)return;
  if(webUiRunning){openWebUi();return;}
  if(running){
   if(MessageBox.Show(this,"启动 WebUI 将先停止实时变声并释放显存，是否继续？","显存互斥",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   stop();
  }
  if(externalRvcActive){error="请先关闭 RVC 原窗";return;}
  string script=webUiScript;string sourceDir="";
  if(official){
   sourceDir=webUiSourceDir;
   if(string.IsNullOrEmpty(sourceDir)){error="未找到官方 RVC WebUI 源码：请把源码放到 webui\\rvc_webui，或设置 RVC_WEBUI_SOURCE";render();return;}
   script=Path.Combine(sourceDir,"webui.py");
  }
  if(!File.Exists(script)){error="未找到 WebUI 启动脚本："+script;render();return;}
  string py=webUiPython;string pyMessage;
  if(!pythonVersionOk(py,out pyMessage)){error="Python 预检失败："+pyMessage+"。请设置 RVC_WEBUI_PYTHON 或安装 Python 3.10+";render();return;}
  webUiPythonUsed=py;
  webUiScriptUsed=script;
  int port=freeWebUiPort();if(port==0){error="7865–7899 端口全部被占用";render();return;}
  try{
   Directory.CreateDirectory(modelsRoot);
   string workDir;
   ProcessStartInfo psi;
   if(official){
    workDir=sourceDir;
    psi=new ProcessStartInfo(py,"-B \""+script+"\""){WorkingDirectory=workDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    psi.EnvironmentVariables["TIMBREFACET_LISTEN_HOST"]="127.0.0.1";
    psi.EnvironmentVariables["TIMBREFACET_LISTEN_PORT"]=port.ToString();
    psi.EnvironmentVariables["GRADIO_ANALYTICS_ENABLED"]="False";
    psi.EnvironmentVariables["weight_root"]=modelsRoot;
    psi.EnvironmentVariables["outside_index_root"]=modelsRoot;
    webUiMode="official";
   }else{
    workDir=Directory.Exists(webUiFolder)?webUiFolder:rootDir.TrimEnd('\\');
    psi=new ProcessStartInfo(py,"-I -B \""+script+"\" --host 127.0.0.1 --port "+port+" --root \""+rootDir.TrimEnd('\\')+"\" --models \""+modelsRoot.TrimEnd('\\')+"\""){WorkingDirectory=workDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    webUiMode="workbench";
   }
   webUiProcess=new Process{StartInfo=psi,EnableRaisingEvents=true};
   webUiProcess.OutputDataReceived+=(s,e)=>{if(e.Data!=null)appendWebUiLog(e.Data);};
   webUiProcess.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)appendWebUiLog("[err] "+e.Data);};
   webUiProcess.Start();bindWebUiJob(webUiProcess);
   webUiProcess.BeginOutputReadLine();webUiProcess.BeginErrorReadLine();
   webUiBusy=true;webUiPort=port;webUiUrl="";webUiActiveJobs=0;webUiBackendDir="";webUiLog.Clear();error=(official?"官方 RVC WebUI":"WebUI")+" 正在启动…";render();
   int tries=official?900:150;
   for(int i=0;i<tries;i++){
    await Task.Delay(200);
    if(webUiProcess==null||webUiProcess.HasExited)break;
    bool ready=official?webUiOfficialHealthy(port):webUiHealthy(port);
    if(ready){
     webUiUrl="http://127.0.0.1:"+port+"/";webUiBusy=false;error="";
     if(!official)webUiFetchStatus();
     appendWebUiLog((official?"Official RVC WebUI":"WebUI")+" ready: "+webUiUrl+" pid="+(webUiProcess==null?0:webUiProcess.Id)+" port="+port+" python="+py+" script="+script);
     render();return;
    }
   }
   webUiBusy=false;
   if(webUiRunning){error=(official?"官方 RVC WebUI":"WebUI")+" 未在 "+(official?"180":"30")+" 秒内就绪，请查看日志";}
   else{error=(official?"官方 RVC WebUI":"WebUI")+" 启动失败，请查看日志与 Python 环境";stopWebUi(false);}
   render();
  }catch(Exception ex){webUiBusy=false;error="WebUI 启动失败："+ex.Message;stopWebUi(false);render();}
 }
 void stopWebUi(bool notify=true){
  int oldPort=webUiPort;var p=webUiProcess;webUiProcess=null;
  try{if(p!=null&&!p.HasExited){p.Kill();p.WaitForExit(5000);}}catch{}
  if(webUiJob!=IntPtr.Zero){try{CloseHandle(webUiJob);}catch{}webUiJob=IntPtr.Zero;}
  try{if(p!=null)p.Dispose();}catch{}
  if(oldPort>0){
   for(int i=0;i<50;i++){
    if(portFree(oldPort))break;
    Thread.Sleep(100);
   }
   Thread.Sleep(400);
  }
  webUiPort=0;webUiUrl="";webUiBusy=false;webUiActiveJobs=0;webUiMode="workbench";
  if(notify){error="WebUI 已停止，显存与端口已释放";render();}
 }
 void openWebUi(){
  if(!webUiRunning||string.IsNullOrEmpty(webUiUrl)){error="WebUI 尚未启动";return;}
  try{Process.Start(webUiUrl);error="";}catch(Exception ex){error="无法打开浏览器："+ex.Message;}
 }
 void copyWebUiUrl(){
  if(string.IsNullOrEmpty(webUiUrl)){error="WebUI 尚未就绪";return;}
  try{Clipboard.SetText(webUiUrl);error="地址已复制";}catch{}
  render();
 }
 void copyWebUiLog(){try{Clipboard.SetText(webUiLog.ToString());error="WebUI 日志已复制";}catch{error="复制日志失败";}render();}
 void clearWebUiLog(){lock(webUiLog){webUiLog.Length=0;}try{File.WriteAllText(webUiLogPath,"",Encoding.UTF8);}catch{}error="WebUI 日志已清空";render();}
 void openWebUiLog(){try{if(!File.Exists(webUiLogPath))File.WriteAllText(webUiLogPath,"",Encoding.UTF8);Process.Start("notepad.exe",webUiLogPath);}catch(Exception ex){error="无法打开日志："+ex.Message;}}
 string webUiDiagnostics(){
  string src=webUiSourceDir;
  return "Python="+webUiPythonUsed+" ("+webUiPython+")\n脚本="+(string.IsNullOrEmpty(webUiScriptUsed)?webUiScript:webUiScriptUsed)+"\n模式="+webUiModeLabel+"\n官方源码="+(string.IsNullOrEmpty(src)?"未找到":src)+"\n工作目录="+(webUiMode=="official"&&!string.IsNullOrEmpty(src)?src:(Directory.Exists(webUiFolder)?webUiFolder:rootDir.TrimEnd('\\')))+"\n状态="+webUiStatus()+"\n后台任务="+webUiActiveJobs+"\nRVC 后端="+(string.IsNullOrEmpty(webUiBackendDir)?"未探测":webUiBackendDir);
 }
 string webUiStatus(){
  if(!webUiRunning)return "未启动";
  if(string.IsNullOrEmpty(webUiUrl))return "启动中 · 127.0.0.1:"+webUiPort;
  if(webUiMode=="official")return webUiUrl+" · "+webUiModeLabel;
  return webUiUrl+" · "+webUiScriptMode+" · 任务 "+webUiActiveJobs;
 }
 string webUiModelName(){return Directory.Exists(modelDir)?new DirectoryInfo(modelDir).Name:conf.aiName;}
}
