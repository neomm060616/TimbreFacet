using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;
partial class MainWindow {
 F webUiPage(){
  var status=T(webUiStatus(),15,webUiRunning?"ok":"sub");
  var url=T(string.IsNullOrEmpty(webUiUrl)?"未启动":webUiUrl,14,"sub");url.ToolTip=url.Text;
  Button launch;
  if(webUiRunning)launch=btn("重新打开",openWebUi,"main");
  else if(webUiOfficialAvailable)launch=btn("启动官方 RVC WebUI",startOfficialWebUi,"main");
  else launch=btn("启动工作台",startWebUi,"main");
  var workbenchBtn=webUiOfficialAvailable?btn("内置工作台",(webUiRunning||webUiBusy)?(Action)null:(Action)startWorkbenchWebUi):null;
  var stop=btn("停止并释放显存",webUiRunning||webUiBusy?(Action)(()=>stopWebUi(true)):null,"accent");
  var open=btn("浏览器打开",webUiRunning?openWebUi:(Action)null);
  var copy=btn("复制地址",webUiRunning?copyWebUiUrl:(Action)null);
  var models=T(modelsRoot,13,"sub");models.ToolTip=modelsRoot;
  var logBox=new TextBox{Text=webUiLog.ToString(),IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=155,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=color("field"),Foreground=color("sub"),BorderBrush=color("line"),FontSize=12};
  var diag=T(webUiDiagnostics(),13,"sub");diag.TextWrapping=TextWrapping.Wrap;diag.ToolTip=diag.Text;
  var top=box(stack(title("RVC WebUI 融合工作台"),gap(10),status,gap(),url,gap(10),wrapNote(webUiOfficialAvailable?"已检测到官方 RVC WebUI 源码：优先按需拉起官方 Gradio 工作台（独立 Python 子进程，仅绑定 127.0.0.1 动态端口）；仍可点击「内置工作台」使用轻量重建页面。退出或强杀主程序时由 Windows Job Object 回收子进程树。":"按需拉起独立 Python 子进程，仅绑定 127.0.0.1 动态端口；训练、模型管理、建索引、离线试听与 ONNX 导出在页面内完成。退出或强杀主程序时由 Windows Job Object 回收子进程树。"),gap(),box(models,"field",9),gap(),row("* 8 * 8 * 8 * 8 * 8 * 8 * 8 *",launch,null,workbenchBtn,null,stop,null,open,null,copy),gap(9),row("* 8 *",btn("刷新实时模型库",delegate{error="";render();}),null,btn("打开共享模型目录",delegate{try{Directory.CreateDirectory(modelsRoot);System.Diagnostics.Process.Start("explorer.exe",modelsRoot);}catch{}},"accent"),null,null)),"card",16);
  var logCard=box(stack(title("工作台日志"),gap(),row("* 8 * 8 * 8 * 8 *",btn("复制日志",copyWebUiLog),null,btn("清空日志",clearWebUiLog),null,btn("打开日志",openWebUiLog),null,btn("环境诊断",delegate{error=webUiDiagnostics();render();})),gap(),logBox,gap(),diag),"card",14);
   var note=box(stack(title("模型与显存互斥"),gap(),wrapNote("真实上麦前如 WebUI 正在运行，程序会提示先停止 WebUI 并等待进程退出、显存回收；WebUI 启动时若实时引擎运行，会先确认并停止实时变声。"),gap(),wrapNote("共享目录："+modelsRoot),gap(),wrapNote("WebUI 源码挂载：优先官方 webui/rvc_webui/webui.py（或环境变量 RVC_WEBUI_SOURCE）；未找到时使用 webui/workbench.py / tools/workbench.py 内置工作台。")),"card",14);
  return stack(top,gap(),logCard,gap(),note);
 }
 F modelLibraryPage(){
  var names=sharedModelNames().ToList();var rows=new List<F>();
  foreach(var name in names){
   string n=name;var dir=Path.Combine(modelsRoot,name);
   bool selected=Directory.Exists(modelDir)&&Path.GetFullPath(modelDir).TrimEnd('\\').Equals(Path.GetFullPath(dir).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
   var files=string.Join("  ",Directory.EnumerateFiles(dir).Select(Path.GetFileName).Where(x=>x.EndsWith(".onnx",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".f32",StringComparison.OrdinalIgnoreCase)));
   var btnUse=btn(selected?"当前模型":"用于实时变声",()=>selectSharedModel(name),selected?"selected":"accent");
   var btnOpen=btn("打开",()=>{try{System.Diagnostics.Process.Start("explorer.exe",dir);}catch{}});
   rows.Add(box(row("* 8 140 8 142",stack(T(name,16,"ink",true),T(files,12,"sub")),null,btnUse,null,btnOpen),"card",10));
  }
  var list=new StackPanel();foreach(var r in rows)list.Children.Add(r);
  if(list.Children.Count==0)list.Children.Add(box(wrapNote("models/rvc/ 为空。可在 RVC WebUI 工作台导入 .pth 并导出 ONNX，或把兼容模型目录放入共享目录后点击刷新。"),"field",15));
  var top=box(stack(title("共享 RVC 模型库"),gap(),box(T(modelsRoot,13,"sub"),"field",9),gap(),
   row("* 8 * 8 *",btn("刷新实时模型库",delegate{error="";render();},"accent"),null,
    btn("打开共享目录",delegate{try{Directory.CreateDirectory(modelsRoot);System.Diagnostics.Process.Start("explorer.exe",modelsRoot);}catch{}}),null,
    btn("导入模型目录",chooseModel,"main"))),"card",14);
  return stack(top,gap(),list);
 }
}
