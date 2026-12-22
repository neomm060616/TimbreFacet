using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
using F=System.Windows.FrameworkElement;
partial class Config {
 public string fallback084="";
 public bool retry084,watchFullscreen=true;
 public System.Collections.Generic.Dictionary<string,bool> recipient084=new System.Collections.Generic.Dictionary<string,bool>();
}
partial class MainWindow {
 readonly string[] speedNames={"极速","均衡","高音质","录音棚","自定义"};
 readonly int[] water084={2,3,4,6},chunk084={70,90,110,140},reserve084={0,0,20,40};
 bool retried084,retrying084;
 TextBlock resources084;
 void updateReaders(){}
 int currentSpeed(){
  for(int i=0;i<4;i++)if(mix.k[23]==water084[i]&&(!aiMode||mix.k[25]==reserve084[i])&&(!isRvc||mix.chunk==chunk084[i]))return i;
  return 4;
 }
 void speed084(int i){
  if(i<0||i>4||running||clipBusy||externalRvcActive)return;
  if(i==4){go(5);return;}
  mix.k[23]=water084[i];if(aiMode)mix.k[25]=reserve084[i];if(isRvc)mix.chunk=chunk084[i];
  save();render();
 }
 void handleFailure084(int code){stop();}
 F performancePanel(){
  var speeds=combo(speedNames,speedNames[currentSpeed()],s=>speed084(Array.IndexOf(speedNames,s)));
  speeds.IsEnabled=!running&&!clipBusy&&!externalRvcActive;
  resources084=T("",14,"sub");resources084.TextWrapping=TextWrapping.Wrap;
  return box(stack(title("性能与诊断"),gap(),
   row("122 *",T("性能档位"),speeds),gap(),
   T("停机设置 · 下次启动生效 · 自定义进入 RVC 参数",13,"sub"),
   T(kind+"  /  预填 "+(mix.k[23])+" 块"+(aiMode?"  /  额外 "+mix.k[25]+" ms":"")+(isRvc?"  /  GPU "+(mix.chunk==0?"自动":mix.chunk+" ms"):""),14),gap(),resources084));
 }
 void monitor084(){}
 Forms.NotifyIcon tray084;bool trayPref084;
 static bool systemUsesLightTheme(){
  try{using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){var value=key==null?null:key.GetValue("SystemUsesLightTheme");return value is int&&(int)value!=0;}}catch{return false;}
 }
 System.Drawing.Icon trayIcon084(){
  string resource=Forms.SystemInformation.HighContrast?"traycontrast":systemUsesLightTheme()?"traylight":"traydark";
  try{using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){if(stream!=null)return new System.Drawing.Icon(stream);}}catch{}
  return System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
 }
 void trayPreferenceChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs e){
  if(e.Category!=Microsoft.Win32.UserPreferenceCategory.General&&e.Category!=Microsoft.Win32.UserPreferenceCategory.Color&&e.Category!=Microsoft.Win32.UserPreferenceCategory.Accessibility)return;
  try{Dispatcher.BeginInvoke(new Action(refreshTrayIcon));}catch{}
 }
 void refreshTrayIcon(){
  if(tray084==null)return;
  try{var next=trayIcon084();var old=tray084.Icon;tray084.Icon=next;if(old!=null&&!ReferenceEquals(old,next))old.Dispose();}catch{}
 }
 void installTray(){
  if(tray084!=null)return;
  try{
   var menu=new Forms.ContextMenuStrip();
   Action show=delegate{Show();WindowState=WindowState.Normal;Activate();};
   menu.Items.Add("打开音棱 TimbreFacet",null,(o,e)=>show());
   menu.Items.Add("内置外发急停",null,(o,e)=>{if(logged&&!emergency)emergencyAction(false);});
   menu.Items.Add("退出",null,(o,e)=>Close());
  tray084=new Forms.NotifyIcon{Icon=trayIcon084(),Text=BuildInfo.Title,ContextMenuStrip=menu,Visible=true};
   tray084.DoubleClick+=delegate{show();};
   try{Microsoft.Win32.SystemEvents.UserPreferenceChanged+=trayPreferenceChanged;trayPref084=true;}catch{trayPref084=false;}
  }catch{disposeTray();error="托盘不可用，主窗口仍可操作";}
 }
 void disposeTray(){
  if(trayPref084){try{Microsoft.Win32.SystemEvents.UserPreferenceChanged-=trayPreferenceChanged;}catch{}trayPref084=false;}
  if(tray084==null)return;
  tray084.Visible=false;tray084.ContextMenuStrip.Dispose();if(tray084.Icon!=null)tray084.Icon.Dispose();tray084.Dispose();tray084=null;
 }
}
