using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using F=System.Windows.FrameworkElement;

partial class MainWindow {
 [DllImport(dll)] static extern int routeState([Out]double[] data);
 readonly double[] endpoints=new double[6];
 int routeMask,externalTicks;
 string outputMode(){return (routeMask&16)==0?"未打开":(routeMask&8)!=0?"独占":"共享";}
 string routeText(){
  if(externalRvcActive)return "设备由 RVC 原窗管理";
  if(!routed&&running&&!string.IsNullOrEmpty(board.b2))return "B2 · "+busInfo(4);
  if(!routed)return dest==null?"仅本地录音":"仅本机监听和录音";
  string name=viaMixer?"Voicemeeter":"CABLE Input";
  if(!running)return name+" · 未启动";
  if(muted||sendMuted||mix.send<=-60||board.cuts[3]||board.gains[3]<=-60)return name+" · 已静音";
  if(aiMode&&phase<3)return name+(metrics[6]>=0?" · 推理欠载，暂时静音":" · 预热静音");
  if((routeMask&2)==0||endpoints[4]>500||metrics[3]==0)return name+" · 等待音频";
  return name+" · 写入中 / "+outputMode();
 }
 bool canSave=true;
 TextBlock routeLabel;
 string targetMic{get{return !routed?"仅本机":viaMixer?(publication==null?"待指定发布端":publication.name):readback==null?"未找到 CABLE Output":readback.name;}}
 static readonly string[] rvcModels={"content.onnx","voice.onnx"};
 static bool localFolder(string path){
  try{return !string.IsNullOrWhiteSpace(path)&&path.Length>=3&&path[1]==':'&&path[2]=='\\'&&new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Network&&Directory.Exists(path);}
  catch{return false;}
 }
 static string missing(string dir,string[] names){
  var files=names.Where(x=>!File.Exists(Path.Combine(dir,x))).ToArray();
  return files.Length==0?"":"缺少 "+string.Join("、",files)+"，请重新选择本地模型目录";
 }
 string missingEngine(){
  if(!aiMode)return "";
  if(!File.Exists(Path.Combine(rootDir,"onnxruntime.dll")))return "应用目录缺少 onnxruntime.dll";
  if(!string.IsNullOrEmpty(mix.index)&&!File.Exists(mix.index))return "索引已移动，请移除或重选 .f32 文件";
  return missing(modelDir,rvcModels);
 }
 void loadPreferences(){
  if(!File.Exists(cfg))return;
  string raw;
  try{raw=File.ReadAllText(cfg);}catch{canSave=false;return;}
  try{
   loadConfigData(raw,false);save();
  }catch(Exception ex){
   string backup=cfg+".bad-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff");
   try{File.WriteAllText(backup,raw);note("loadPreferences backup: "+backup+" ("+ex.Message+")");}catch{}
   try{
    loadConfigData(raw,true);save();note("loadPreferences field repair succeeded");
   }catch(Exception ex2){canSave=false;note("loadPreferences failed after repair: "+ex2.Message);}
  }
 }
 void loadConfigData(string raw,bool repair){
   var data=json.Deserialize<Config>(raw);
   if(data==null||data.current==null||data.ai==null||data.board==null||data.presets==null||data.voices==null)throw new InvalidDataException();
   if(repair){
    foreach(var m in new[]{data.ai,data.current.mix}.Concat(data.voices.Values).Concat(data.presets.Values.Select(x=>x.mix))){migrateMix(m);normalizeMix(m);}
   }
   validatePreset(data.current);
   foreach(var x in data.presets.Values)validatePreset(x);
   foreach(var x in data.voices.Values.Concat(new[]{data.ai}))validateMix(x);
   validateBoard(data.board);
   if(data.scenes==null)throw new InvalidDataException();
   foreach(var pair in data.scenes){validateName(pair.Key);validateScene(pair.Value);}
   if(!factory.Contains(data.scene)&&!data.scenes.ContainsKey(data.scene??""))data.scene="自定义";
   conf=data;
 }
 bool prepareExternal(){
  if(rec){error="请先结束当前录音";return false;}
  if(running){
   if(MessageBox.Show("打开原窗将停止内置变声并释放音频设备。继续吗？","切换到 RVC 原窗",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return false;
   stop();
  }
  leavePreview();error="";return true;
 }
 void externalChanged(){
  if(externalRvcActive&&running){stop();error="已停止内置引擎，音频设备交给 RVC 原窗";}
  if(logged)render();
 }
 string sessionText(){
  if(externalRvcActive)return "RVC 原窗";
  if(!running){
   if(needScan||error.StartsWith("已静音"))return "已停止";
   if(mic==null||(viaMixer&&publication==null))return "待配置";
   return "未启动";
  }
  if(muted)return "已静音";
  if(metrics[3]==0)return "等待采集";
  if(aiMode&&phase<3)return phase==1?"模型加载中":"缓冲中";
  return aiMode?"推理中":"采集中";
 }
 string faultText(int code){
  if((code==3||code==10||code==11)&&boardMeters[38]>=0&&boardMeters[38]<5)return buses[(int)boardMeters[38]]+" 中断或缓冲异常，已关闭所有输出";
  switch(code){
   case 1:return "设备中断或未收到采样，请检查 "+mic+" 与 "+dest+" 后重新检测";
   case 2:return "处理结果异常，已关闭发送和耳返";
   case 3:return "输出缓冲溢出 · "+dest;
   case 4:return "音频处理超时，请降低系统负载";
   case 5:return "参数队列已满，请重新启动";
   case 6:return kind+" 加载失败，检查模型格式、计算后端及运行库";
   case 7:return kind+" 推理异常，请确认模型版本和后端";
   case 8:return kind+" 持续缺帧，请增加额外缓冲或降低负载";
   case 9:return "麦克风已打开但没有采样 · "+mic+"，请检查权限、占用或切换输入";
   case 10:return "发送设备停止响应 · "+dest+"，请重扫，耳返已停止";
   case 11:return "监听设备停止响应 · "+head+"，发送已停止";
   case 12:return "推理后端不可用，请检查 ORT 或在高级项选择 CPU";
   case 13:return "索引不可用，请移除或重选与模型特征维度一致的 .f32（v1=256 / v2=768）";
   case 15:return "VST3 中断、超时或返回无效音频。发送已锁定，请检查插件后手动重启";
   case 14:return "模型文件已丢失，已锁定发送，请恢复模型后重新启动";
   default:return "端点不可用，请重扫设备 · "+code;
  }
 }
}
