using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Net;
using System.Net.Sockets;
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
 bool webUiRunning{get{try{return webUiProcess!=null&&!webUiProcess.HasExited;}catch{return false;}}}
 string webUiFolder{get{return Path.Combine(rootDir,"webui");}}
 string webUiScript{
  get{string a=Path.Combine(webUiFolder,"workbench.py");if(File.Exists(a))return a;return Path.Combine(rootDir,"tools","workbench.py");}
 }
 string webUiPython{
  get{
   var candidates=new[]{Path.Combine(webUiFolder,".venv","Scripts","python.exe"),Path.Combine(rootDir,"webui","runtime","python.exe"),Path.Combine(rootDir,"runtime","python.exe")};
   foreach(var p in candidates)if(File.Exists(p))return p;
   return "python.exe";
  }
 }
 static bool portFree(int p){try{var l=new TcpListener(IPAddress.Loopback,p);l.Start();l.Stop();return true;}catch{return false;}}
 int freeWebUiPort(){for(int p=7865;p<=7899;p++)if(portFree(p))return p;return 0;}
 bool webUiHealthy(int port){
  try{var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+"/health");req.Proxy=null;req.Timeout=800;req.ReadWriteTimeout=800;using(var r=req.GetResponse())return r!=null;}catch{return false;}
 }
 void appendWebUiLog(string s){if(s==null)return;lock(webUiLog){if(webUiLog.Length>20000)webUiLog.Remove(0,10000);webUiLog.AppendLine(s);}}
 void bindWebUiJob(Process p){
  try{
   webUiJob=CreateJobObjectUi(IntPtr.Zero,null);
   if(webUiJob==IntPtr.Zero)return;
   var info=new JobExt084{LimitFlags=0x2000};
   if(!SetInformationJobObjectUi(webUiJob,9,ref info,(uint)Marshal.SizeOf(typeof(JobExt084)))||!AssignProcessToJobObjectUi(webUiJob,p.Handle)){CloseHandle(webUiJob);webUiJob=IntPtr.Zero;}
  }catch{webUiJob=IntPtr.Zero;}
 }
 async void startWebUi(){
  if(webUiBusy)return;
  if(webUiRunning){openWebUi();return;}
  if(running){
   if(MessageBox.Show(this,"启动 WebUI 将先停止实时变声并释放显存，是否继续？","显存互斥",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   stop();
  }
  if(externalRvcActive){error="请先关闭 RVC 原窗";return;}
  string script=webUiScript;
  if(!File.Exists(script)){error="未找到 WebUI 工作台脚本，请检查 webui/workbench.py 或 tools/workbench.py";render();return;}
  int port=freeWebUiPort();if(port==0){error="7865–7899 端口全部被占用";render();return;}
  string py=webUiPython;
  try{
   Directory.CreateDirectory(modelsRoot);
   var psi=new ProcessStartInfo(py,"-I -B \""+script+"\" --host 127.0.0.1 --port "+port+" --root \""+rootDir.TrimEnd('\\')+"\" --models \""+modelsRoot.TrimEnd('\\')+"\""){WorkingDirectory=webUiFolder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   webUiProcess=new Process{StartInfo=psi,EnableRaisingEvents=true};
   webUiProcess.OutputDataReceived+=(s,e)=>{if(e.Data!=null)appendWebUiLog(e.Data);};
   webUiProcess.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)appendWebUiLog("[err] "+e.Data);};
   webUiProcess.Start();bindWebUiJob(webUiProcess);
   webUiProcess.BeginOutputReadLine();webUiProcess.BeginErrorReadLine();
   webUiBusy=true;webUiPort=port;webUiUrl="";webUiLog.Clear();error="WebUI 正在启动…";render();
   for(int i=0;i<150;i++){
    await Task.Delay(200);
    if(webUiProcess==null||webUiProcess.HasExited)break;
    if(webUiHealthy(port)){webUiUrl="http://127.0.0.1:"+port+"/";webUiBusy=false;error="";render();return;}
   }
   webUiBusy=false;
   if(webUiRunning){error="WebUI 未在 30 秒内就绪，请查看日志";}
   else{error="WebUI 启动失败，请查看日志与 Python 环境";stopWebUi(false);}
   render();
  }catch(Exception ex){webUiBusy=false;error="WebUI 启动失败："+ex.Message;stopWebUi(false);render();}
 }
 void stopWebUi(bool notify=true){
  var p=webUiProcess;webUiProcess=null;
  try{if(p!=null&&!p.HasExited){p.Kill();p.WaitForExit(5000);}}catch{}
  if(webUiJob!=IntPtr.Zero){try{CloseHandle(webUiJob);}catch{}webUiJob=IntPtr.Zero;}
  try{if(p!=null)p.Dispose();}catch{}
  webUiPort=0;webUiUrl="";webUiBusy=false;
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
 string webUiStatus(){return webUiRunning?(string.IsNullOrEmpty(webUiUrl)?"启动中 · 127.0.0.1:"+webUiPort:webUiUrl):"未启动";}
 string webUiModelName(){return Directory.Exists(modelDir)?new DirectoryInfo(modelDir).Name:conf.aiName;}
}
