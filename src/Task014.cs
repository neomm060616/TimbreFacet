using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F=System.Windows.FrameworkElement;
using V=System.Windows.VerticalAlignment;

// 0.1.4-alpha.6: one real task registry for training, inference, separation,
// TTS and model tools. Heavy work is serialized; realtime voice has priority
// and is never stopped implicitly by a background action.
class TaskItem014 {
 public string id=Guid.NewGuid().ToString("N");
 public string name="",type="",status="等待",log="",resultPath="";
 public bool heavy=true;
 public DateTime created=DateTime.Now,started=DateTime.MinValue,finished=DateTime.MinValue;
 public long elapsedMs;
 [ScriptIgnore] public Action cancelAction=null;
 [ScriptIgnore] public Action retryAction=null;
 public bool IsActive{get{
  return status=="等待"||status=="运行"||status=="运行中"||string.Equals(status,"waiting",StringComparison.OrdinalIgnoreCase)||
    string.Equals(status,"running",StringComparison.OrdinalIgnoreCase);
 }}
}
class TaskHistory014 {
 public string id="",name="",type="",status="",log="",resultPath="";
 public bool heavy=true;
 public DateTime created=DateTime.Now,finished=DateTime.MinValue;
 public long elapsedMs;
}
partial class Config {
 public List<TaskHistory014> taskHistory014=new List<TaskHistory014>();
}
partial class MainWindow {
 readonly List<TaskItem014> taskItems014=new List<TaskItem014>();
 Action taskRefresh014,taskRows014;
 string taskHistoryMessage014="";

 static bool TaskActive014(TaskItem014 t){return t!=null&&t.IsActive;}
 string TaskBlockingReason014(bool heavy,string label){
  if(heavy&&running)return "实时变声正在运行，请先停止实时变声再启动高负载任务（"+label+"）";
  if(trainBusy)return "训练正在运行，请等待完成或取消后再启动（"+label+"）";
  if(inferenceBusy)return "推理正在运行，请等待完成或取消后再启动（"+label+"）";
  if(modelImportBusy)return "模型导入正在进行，请等待完成后再启动（"+label+"）";
  if(clipBusy)return "文件处理正在进行，请等待完成后再启动（"+label+"）";
  if(heavy){
   var any=taskItems014.FirstOrDefault(x=>x.IsActive);
   if(any!=null)return "已有任务运行中："+any.name+"（"+TaskStatusText014(any.status)+"）。同一时间只允许一个高负载任务，请等待完成或取消。";
  }else{
   var active=taskItems014.FirstOrDefault(x=>x.IsActive&&x.heavy);
   if(active!=null)return "高负载任务正在运行："+active.name+"（"+TaskStatusText014(active.status)+"）。请等待完成或取消后再启动 TTS。";
  }
  return "";
 }
 string TaskStatusText014(string status){
  switch((status??"").Trim().ToLowerInvariant()){
   case "waiting":case "等待":return "等待";
   case "running":case "运行中":case "运行":return "运行";
   case "success":case "completed":case "已完成":case "成功":return "成功";
   case "failed":case "失败":return "失败";
   case "cancelled":case "canceled":case "已取消":return "已取消";
   default:return string.IsNullOrEmpty(status)?"等待":status;
  }
 }
 string TaskStatusKey014(string status){
  string s=TaskStatusText014(status);return s=="成功"?"ok":s=="失败"?"bad":s=="运行"?"primary":s=="已取消"?"warn":"sub";
 }
 TaskItem014 BeginTask014(string name,string type,bool heavy,Action cancel,Action retry,string initialLog=""){
  var t=new TaskItem014{name=name??"",type=type??"",status="等待",heavy=heavy,cancelAction=cancel,retryAction=retry,log=initialLog??""};
  if(t.log.Length>0&&!t.log.EndsWith("\n"))t.log+="\r\n";
  taskItems014.Insert(0,t);
  while(taskItems014.Count>120){int at=taskItems014.FindLastIndex(x=>!x.IsActive);if(at<0)break;taskItems014.RemoveAt(at);}
  taskHistoryMessage014="";RefreshTasksSoon014(true);
  return t;
 }
 void MarkTaskRunning014(TaskItem014 t){
  if(t==null)return;t.status="运行";t.started=DateTime.Now;t.created=t.started;
  AppendTaskLog014(t,"开始执行");
 }
 void AppendTaskLog014(TaskItem014 t,string text){
  if(t==null||text==null)return;
  string line=text.TrimEnd('\r','\n');
  if(line.Length==0)return;
  lock(t){t.log+="["+DateTime.Now.ToString("HH:mm:ss")+"] "+line+"\r\n";if(t.log.Length>160000)t.log=t.log.Substring(t.log.Length-120000);}
  RefreshTasksSoon014();
 }
 void RefreshTasksSoon014(bool rebuild=false){
  Action refresh=delegate{
   if(rebuild&&taskRows014!=null)taskRows014();
   if(taskRefresh014!=null)taskRefresh014();
  };
  if(Dispatcher.CheckAccess())refresh();else if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(refresh);
 }
 void FinishTask014(TaskItem014 t,string status,string resultPath=null,string finalLog=null){
  if(t==null)return;
  if(finalLog!=null)AppendTaskLog014(t,finalLog);
  t.status=TaskStatusText014(status);
  if(t.started==DateTime.MinValue)t.started=DateTime.Now;
  t.finished=DateTime.Now;t.elapsedMs=Math.Max(0,(long)(t.finished-t.started).TotalMilliseconds);
  if(resultPath!=null)t.resultPath=resultPath;
  t.cancelAction=null;
  try{
   if(conf.taskHistory014==null)conf.taskHistory014=new List<TaskHistory014>();
   // Keep preferences.json small: full logs stay on the live task row, the
   // persisted history only keeps the tail needed for diagnosing the last run.
   string histLog=t.log??"";if(histLog.Length>6000)histLog=histLog.Substring(histLog.Length-6000);
   conf.taskHistory014.RemoveAll(h=>h!=null&&h.id==t.id);
   conf.taskHistory014.Insert(0,new TaskHistory014{id=t.id,name=t.name,type=t.type,status=t.status,log=histLog,resultPath=t.resultPath,heavy=t.heavy,created=t.created,finished=t.finished,elapsedMs=t.elapsedMs});
   if(conf.taskHistory014.Count>60)conf.taskHistory014.RemoveRange(60,conf.taskHistory014.Count-60);
   save();
  }catch{}
  RefreshTasksSoon014(true);
 }
 void CancelTask014(TaskItem014 t){
  if(t==null||!t.IsActive)return;
  AppendTaskLog014(t,"请求取消任务");
  Action action=t.cancelAction;
  if(action==null){FinishTask014(t,"已取消",null,"任务尚未开始，已取消");return;}
  try{action();}catch(Exception ex){AppendTaskLog014(t,"取消失败："+ex.Message);}
  RefreshTasksSoon014();
 }
 void RetryTask014(TaskItem014 t){
  if(t==null)return;
  if(t.IsActive){error="任务仍在运行，不能重试";render();return;}
  if(t.retryAction==null){error="该任务没有可用的重试入口，请从原页面重新启动";render();return;}
  try{t.retryAction();}catch(Exception ex){error="重试启动失败："+ex.Message;render();}
 }
 void OpenTaskResult014(string path){
  try{
   if(string.IsNullOrWhiteSpace(path)){error="任务没有结果路径";render();return;}
   if(File.Exists(path)){Process.Start("explorer.exe","/select,\""+path+"\"");return;}
   if(Directory.Exists(path)){Process.Start("explorer.exe","\""+path+"\"");return;}
   error="结果文件不存在："+path;render();
  }catch(Exception ex){error="无法打开结果："+ex.Message;render();}
 }
 enum TaskFilter014{Success,Failure,Cancelled,Week,All}
 bool SelectedHistory014(TaskFilter014 filter,string raw,DateTime finished,DateTime cutoff){
  string status=TaskStatusText014(raw);
  if(status!="成功"&&status!="失败"&&status!="已取消")return false;
  switch(filter){
   case TaskFilter014.Success:return status=="成功";
   case TaskFilter014.Failure:return status=="失败";
   case TaskFilter014.Cancelled:return status=="已取消";
   case TaskFilter014.Week:return finished!=DateTime.MinValue&&finished.ToLocalTime()<cutoff;
   case TaskFilter014.All:return true;
   default:return false;
  }
 }
 void ClearTaskHistory014(TaskFilter014 filter,string label){
  // ShowDialog runs a nested message loop. Select object identities before opening
  // it and re-check liveness afterwards so late arrivals are never swept up.
  var cutoff=DateTime.Now.AddDays(-7);
  var active=new HashSet<string>(taskItems014.Where(t=>t.IsActive).Select(t=>t.id));
  var live=new HashSet<TaskItem014>(taskItems014.Where(t=>!active.Contains(t.id)&&SelectedHistory014(filter,t.status,t.finished,cutoff)));
  var history=new HashSet<TaskHistory014>((conf.taskHistory014??new List<TaskHistory014>()).Where(h=>h!=null&&!active.Contains(h.id)&&SelectedHistory014(filter,h.status,h.finished,cutoff)));
  if(live.Count+history.Count==0){
   taskHistoryMessage014="没有符合条件的已结束任务。";RefreshTasksSoon014();return;
  }
  string prompt=label+"？\n本次会话 "+live.Count+" 行，本机历史 "+history.Count+" 条（同一任务可能同时出现）。\n只移除任务记录和记录中的日志，保留等待中、运行中的任务及所有音频、数据集、模型和输出文件。";
  if(!confirm014(prompt,"确认清理任务记录"))return;
  active=new HashSet<string>(taskItems014.Where(t=>t.IsActive).Select(t=>t.id));
  var before=conf.taskHistory014;
  var kept=(before??new List<TaskHistory014>()).Where(h=>h==null||!history.Contains(h)||active.Contains(h.id)||!SelectedHistory014(filter,h.status,h.finished,cutoff)).ToList();
  conf.taskHistory014=kept;
  if(!TrySavePreferences014()){
   conf.taskHistory014=before;taskHistoryMessage014="未清理，"+error;RefreshTasksSoon014();return;
  }
  int removed=taskItems014.RemoveAll(t=>live.Contains(t)&&!active.Contains(t.id)&&SelectedHistory014(filter,t.status,t.finished,cutoff));
  taskHistoryMessage014="已移除本次会话 "+removed+" 行、本机历史 "+((before==null?0:before.Count)-kept.Count)+" 条。所有输出文件均已保留。";
  RefreshTasksSoon014(true);
 }
 bool ActiveHeavyTask014(){return taskItems014.Any(x=>x.IsActive&&x.heavy);}
 void CancelActiveTasks014(){
  foreach(var t in taskItems014.Where(x=>x.IsActive).ToArray()){try{CancelTask014(t);}catch{}}
 }
 string TaskElapsed014(TaskItem014 t){
  long ms=t.elapsedMs;
  if(t.IsActive&&t.started!=DateTime.MinValue)ms=Math.Max(0,(long)(DateTime.Now-t.started).TotalMilliseconds);
  return (ms/1000.0).ToString("0.0")+" s";
 }
 static string TaskShortLog014(string log){
  if(string.IsNullOrEmpty(log))return "等待日志…";
  var lines=log.Replace("\r","").Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
  string s=string.Join("  ·  ",lines.Skip(Math.Max(0,lines.Length-4)).ToArray());
  return s.Length>560?s.Substring(s.Length-560):s;
 }
 F taskPanel014(){
  var rows=new StackPanel();
  var summary=T("",13,"sub");summary.TextWrapping=TextWrapping.Wrap;
  var refreshActions=new List<Action>();
  taskRefresh014=delegate{
   try{
    int active=taskItems014.Count(x=>x.IsActive);
    summary.Text="进行中/等待 "+active+" 项  ·  本次会话 "+taskItems014.Count+" 项  ·  历史 "+((conf.taskHistory014??new List<TaskHistory014>()).Count)+" 项。实时或高负载任务运行时，其余高负载入口会被拒绝并提示先停止/等待。";
    if(taskHistoryMessage014.Length!=0)summary.Text+="\n"+taskHistoryMessage014;
    foreach(var a in refreshActions)a();
   }catch{}
  };
  taskRows014=delegate{
  rows.Children.Clear();refreshActions.Clear();
  // Live registry rows (kept for the session so a finished/retried row remains visible).
  foreach(var task in taskItems014.Where(x=>x.IsActive).Concat(taskItems014.Where(x=>!x.IsActive).Take(14))){
   var t=task;var status=T("",13,"primary",true);var logText=T("",12,"sub");logText.TextWrapping=TextWrapping.Wrap;logText.MaxHeight=54;logText.TextTrimming=TextTrimming.CharacterEllipsis;
   var elapsed=T("",12,"sub");var result=T("",12,"sub");result.TextWrapping=TextWrapping.Wrap;result.TextTrimming=TextTrimming.CharacterEllipsis;
   var cancel=btn("取消",()=>CancelTask014(t));var retry=btn("重试",()=>RetryTask014(t));var open=btn("打开结果",()=>OpenTaskResult014(t.resultPath));
   cancel.MinHeight=30;retry.MinHeight=30;open.MinHeight=30;cancel.Padding=new Thickness(8,3,8,3);retry.Padding=new Thickness(8,3,8,3);open.Padding=new Thickness(8,3,8,3);
   var nameText=T(t.name+"  ·  "+t.type+(t.heavy?"  ·  高负载":""),14,"ink",true);nameText.TextWrapping=TextWrapping.Wrap;
   var buttons=new System.Windows.Controls.WrapPanel();buttons.Children.Add(cancel);buttons.Children.Add(retry);buttons.Children.Add(open);
   var card=box(stack(row("* 8 Auto 8 Auto",nameText,null,status,null,elapsed),gap(4),logText,gap(3),result,gap(4),buttons),"field",9,9);
   rows.Children.Add(pad(card,0,0,0,6));
   refreshActions.Add(delegate{
    status.Text=TaskStatusText014(t.status);status.SetResourceReference(TextBlock.ForegroundProperty,TaskStatusKey014(t.status));
    elapsed.Text="耗时 "+TaskElapsed014(t);logText.Text=TaskShortLog014(t.log);logText.ToolTip=t.log;
    result.Text=string.IsNullOrEmpty(t.resultPath)?"结果：尚未生成":"结果："+t.resultPath;result.ToolTip=t.resultPath;
    cancel.IsEnabled=t.IsActive&&t.cancelAction!=null;retry.IsEnabled=!t.IsActive&&t.retryAction!=null;open.IsEnabled=!string.IsNullOrEmpty(t.resultPath);
   });
  }
  if(taskItems014.Count==0)rows.Children.Add(wrapNote("本次会话尚无任务。开始训练、推理、人声分离、TTS 或模型工具后，这里会显示等待/运行/成功/失败/已取消、日志、结果路径与重试入口。"));
  // Persisted history from earlier sessions, excluding rows already shown above.
  var liveIds=new HashSet<string>(taskItems014.Select(x=>x.id));
  var history=(conf.taskHistory014??new List<TaskHistory014>()).Where(x=>x!=null&&!liveIds.Contains(x.id)).Take(10).ToList();
  if(history.Count>0){
   var hist=new StackPanel();
   foreach(var h in history){
    string line=(h.status=="成功"?"○":"×")+" "+h.name+"  ·  "+h.type+"  ·  "+TaskStatusText014(h.status)+"  ·  "+(h.finished==DateTime.MinValue?"":h.finished.ToString("MM-dd HH:mm"))+"  ·  "+(h.elapsedMs/1000.0).ToString("0.0")+" s"+(string.IsNullOrEmpty(h.resultPath)?"":"  ·  "+h.resultPath);
    var ht=T(line,12,TaskStatusKey014(h.status));ht.TextWrapping=TextWrapping.Wrap;hist.Children.Add(ht);
   }
   rows.Children.Add(pad(T("历史任务（本机配置记录；重试请回到对应创作页面）",12,"sub"),0,6,0,3));rows.Children.Add(box(hist,"field",9,9));
  }
  };
  var filters=new WrapPanel();
  Action<TaskFilter014,string> addFilter=delegate(TaskFilter014 filter,string caption){
   var button=btn(caption,()=>ClearTaskHistory014(filter,caption));
   button.MinHeight=30;button.Padding=new Thickness(8,3,8,3);button.Margin=new Thickness(0,0,6,4);
   System.Windows.Automation.AutomationProperties.SetAutomationId(button,"task-clear-"+filter);
   filters.Children.Add(button);
  };
  addFilter(TaskFilter014.Success,"清理已完成");addFilter(TaskFilter014.Failure,"清理失败");
  addFilter(TaskFilter014.Cancelled,"清理已取消");addFilter(TaskFilter014.Week,"清理 7 天以前");
  addFilter(TaskFilter014.All,"清理全部历史");
  var body=stack(title("统一任务管理"),gap(2),summary,gap(8),filters,gap(4),rows);
  var panel=box(body,"card",12);
  RefreshTasksSoon014(true);
  return panel;
 }
}
