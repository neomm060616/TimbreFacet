using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

partial class MainWindow {
 bool modelImportBusy;
 string modelImportStatus="";
 string modelImportError="";

 string importPython084(){
  var cands=new System.Collections.Generic.List<string>();
  cands.Add(Path.Combine(rootDir,"runtime","python","python.exe"));
  foreach(string key in new[]{"RVC_IMPORT_PYTHON","RVC_WEBUI_PYTHON"}){
   string v=Environment.GetEnvironmentVariable(key);if(!string.IsNullOrWhiteSpace(v))cands.Add(v);
  }
  string src=Path.Combine(rootDir,"webui","rvc_webui");
  cands.Add(Path.Combine(src,".venv","Scripts","python.exe"));
  cands.Add(Path.Combine(rootDir,"webui",".venv","Scripts","python.exe"));
  cands.Add(Path.Combine(rootDir,"runtime","python.exe"));
  try{
   string cur=rootDir.TrimEnd('\\');
   for(int i=0;i<5&&!string.IsNullOrEmpty(cur);i++){
    cands.Add(Path.Combine(cur,"webui","rvc_webui",".venv","Scripts","python.exe"));
    cur=Path.GetDirectoryName(cur);
   }
  }catch{}
  foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
   if(string.IsNullOrWhiteSpace(dir))continue;
   try{cands.Add(Path.Combine(dir.Trim(),"python.exe"));}catch{}
  }
  foreach(var p in cands){
   if(string.IsNullOrWhiteSpace(p)||p.IndexOf("\\WindowsApps\\",StringComparison.OrdinalIgnoreCase)>=0)continue;
   try{if(File.Exists(p))return p;}catch{}
  }
  return "";
 }
 string safeImportName084(string name){
  if(string.IsNullOrWhiteSpace(name))name="voice";
  var bad=Path.GetInvalidFileNameChars();
  var sb=new StringBuilder();
  foreach(char c in name.Trim())sb.Append(Array.IndexOf(bad,c)>=0?'_':c);
  string s=sb.ToString().Trim().Trim('.');
  if(s.Length==0||s.StartsWith("_")||s.StartsWith("."))s="voice_"+s;
  return s.Length>80?s.Substring(0,80):s;
 }
 async Task<Tuple<int,string>> runImportTool084(string script,string args){
  var result=await Task.Run(new Func<Tuple<int,string>>(()=>{
   try{
    var psi=new ProcessStartInfo(importPython084(),"-X utf8 -I -B \""+script+"\" "+args){WorkingDirectory=rootDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    using(var p=Process.Start(psi)){
     var so=p.StandardOutput.ReadToEndAsync();var se=p.StandardError.ReadToEndAsync();
     if(!p.WaitForExit(600000)){try{p.Kill();}catch{}return Tuple.Create(-1,"超时已终止");}
     string text=(so.Result??"")+(se.Result??"");
     return Tuple.Create(p.ExitCode,text);
    }
   }catch(Exception ex){return Tuple.Create(-1,ex.Message);}
  }));
  return result;
 }
 int chooseImportSpeaker084(){
  var w=new Window{Title="导入 .pth：选择导出说话人",Width=420,Height=190,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
  var hint=new TextBlock{Text="输入要导出的说话人 ID（0–109）。单说话人模型填训练时用的 speaker id；多说话人模型填清单内的 speaker id。",TextWrapping=TextWrapping.Wrap,FontSize=13};
  var tb=new TextBox{Text="0",Height=30,FontSize=14,VerticalContentAlignment=VerticalAlignment.Center};
  var ok=new Button{Content="确定",Width=88,Height=30,Margin=new Thickness(0,0,8,0)};
  var cancel=new Button{Content="取消",Width=88,Height=30};
  int result=-1;
  ok.Click+=delegate{int sid;if(int.TryParse((tb.Text??"").Trim(),out sid)&&sid>=0&&sid<=109){result=sid;w.Close();}};
  cancel.Click+=delegate{w.Close();};
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  buttons.Children.Add(ok);buttons.Children.Add(cancel);
  var panel=new StackPanel{Margin=new Thickness(16)};
  panel.Children.Add(hint);panel.Children.Add(new Border{Height=8});panel.Children.Add(tb);panel.Children.Add(new Border{Height=10});panel.Children.Add(buttons);
  w.Content=panel;w.ShowDialog();
  return result;
 }
 async void importPthModel(){
  if(modelImportBusy)return;
  var d=new Microsoft.Win32.OpenFileDialog{Title="选择 RVC .pth 模型",Filter="RVC 模型|*.pth",CheckFileExists=true};
  if(d.ShowDialog()!=true)return;
  if(!localFolder(Path.GetDirectoryName(d.FileName))){error="请选择本地模型文件";return;}
  string name=safeImportName084(Path.GetFileNameWithoutExtension(d.FileName));
  string target=Path.Combine(modelsRoot,name);
  if(File.Exists(Path.Combine(target,"voice.onnx"))){
   if(MessageBox.Show(this,"模型「"+name+"」已存在，是否覆盖？","导入模型",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  }
  string py=importPython084();
  string tool=Path.Combine(rootDir,"tools","import_voice.py");
  if(string.IsNullOrWhiteSpace(py)||!File.Exists(tool)){error="模型转换需要本机 Python（含 torch/numpy/onnxruntime）以及 tools/import_voice.py";render();return;}
  if(trainBusy){error="训练正在运行，请等待完成后再导入模型";render();return;}
 if(inferenceBusy){error="正在推理，请等待完成后再导入模型";render();return;}
  int speakerId=chooseImportSpeaker084();
  if(speakerId<0)return;
  try{Directory.CreateDirectory(target);}catch(Exception ex){error="无法创建模型目录："+ex.Message;render();return;}
  modelImportBusy=true;modelImportStatus="正在从 .pth 导出 ONNX…";modelImportError="";error="";render();
  var res=await runImportTool084(tool,"\""+d.FileName+"\" \""+target+"\" --speaker-id "+speakerId+" --json");
  bool ok=res.Item1==0&&File.Exists(Path.Combine(target,"voice.onnx"));
  if(ok&&!File.Exists(Path.Combine(target,"content.onnx"))){
   string baseFile=Path.Combine(modelsRoot,"_base","content.onnx");
   if(!File.Exists(baseFile))baseFile=Path.Combine(rootDir,"content.onnx");
   if(File.Exists(baseFile)){try{File.Copy(baseFile,Path.Combine(target,"content.onnx"),true);}catch{}}
   if(!File.Exists(Path.Combine(target,"content.onnx"))){ok=false;modelImportError="voice.onnx 已生成，但缺少 content.onnx 基座（请放到 models/rvc/_base/content.onnx）";}
  }
  modelImportBusy=false;modelImportStatus=ok?"模型已导入："+name:(modelImportError==""?"模型导入失败（退出码 "+res.Item1+"）":"模型导入失败："+modelImportError);
  if(ok&&!running&&!externalRvcActive){try{selectSharedModel(name);error="";}catch{}}
  try{string logText=(res.Item2??"").Replace("\r"," ").Replace("\n"," ");File.AppendAllText(Path.Combine(home,"events.log"),DateTime.Now.ToString("o")+" import pth "+(ok?"ok":"fail")+" name="+name+" "+logText.Substring(0,Math.Min(500,logText.Length))+Environment.NewLine);}catch{}
  if(!ok)error=modelImportStatus;
  render();
 }
 async void importIndexModel(){
  if(modelImportBusy)return;
  var d=new Microsoft.Win32.OpenFileDialog{Title="选择 RVC .index 索引",Filter="RVC 索引|*.index",CheckFileExists=true};
  if(d.ShowDialog()!=true)return;
  if(!localFolder(Path.GetDirectoryName(d.FileName))){error="请选择本地索引文件";return;}
  string stem=safeImportName084(Path.GetFileNameWithoutExtension(d.FileName));
  var dirs=Directory.Exists(modelsRoot)?Directory.GetDirectories(modelsRoot).Where(x=>{string n=Path.GetFileName(x);return !n.StartsWith("_")&&!n.StartsWith(".");}).ToList():new System.Collections.Generic.List<string>();
  string target=dirs.FirstOrDefault(x=>string.Equals(Path.GetFileName(x),stem,StringComparison.OrdinalIgnoreCase))??dirs.FirstOrDefault(x=>Directory.Exists(x));
  if(string.IsNullOrEmpty(target)){error="请先导入同名 .pth 模型或至少建立一个模型目录，再导入索引";render();return;}
  string py=importPython084();string tool=Path.Combine(rootDir,"tools","import_voice.py");
  if(string.IsNullOrWhiteSpace(py)||!File.Exists(tool)){error="索引转换需要本机 Python（含 numpy/faiss）以及 tools/import_voice.py";render();return;}
  if(trainBusy){error="训练正在运行，请等待完成后再导入索引";render();return;}
  if(inferenceBusy){error="正在推理，请等待完成后再导入索引";render();return;}
  modelImportBusy=true;modelImportStatus="正在转换 .index → features.f32…";modelImportError="";error="";render();
  string importSource=d.FileName;string tempIndex="";
  if(d.FileName.Any(delegate(char c){return c>127;})){
   try{tempIndex=Path.Combine(Path.GetTempPath(),"tf_index_"+Guid.NewGuid().ToString("N")+".index");File.Copy(d.FileName,tempIndex,true);importSource=tempIndex;}catch{}
  }
  var res=await runImportTool084(tool,"\""+importSource+"\" \""+target+"\" --sampling kmeans --json");
  if(!string.IsNullOrEmpty(tempIndex)){try{File.Delete(tempIndex);}catch{}}
  bool ok=res.Item1==0&&File.Exists(Path.Combine(target,"features.f32"));
  modelImportBusy=false;modelImportStatus=ok?"索引已转换到 "+Path.GetFileName(target):(modelImportError==""?"索引转换失败（退出码 "+res.Item1+"）":"索引转换失败："+modelImportError);
  if(ok){try{conf.ai.index=Path.Combine(target,"features.f32");if(modelDir.Equals(target,StringComparison.OrdinalIgnoreCase)){tryBindModelIndex(target,conf.ai);save();}}catch{}}
  if(!ok)error=modelImportStatus;
  render();
 }
}
