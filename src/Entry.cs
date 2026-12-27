using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
[assembly:AssemblyTitle("音棱 TimbreFacet")]
[assembly:AssemblyProduct("TimbreFacet")]
[assembly:AssemblyVersion(BuildInfo.AssemblyVersion)]
[assembly:AssemblyFileVersion(BuildInfo.AssemblyVersion)]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
partial class MainWindow {
 bool accountAvailable;
 void migrateLegacyHome(){
  try{
   if(File.Exists(cfg))return;
   string baseDir=Directory.GetParent(home).Parent.FullName;
   foreach(string ver in new[]{"0.1.3","0.1.2","0.1.1","0.1.0"}){
    string legacyDir=Path.Combine(baseDir,ver,guest?"Guest":"Account");
    string legacy=Path.Combine(legacyDir,"preferences.json");
    if(!File.Exists(legacy)||Path.GetFullPath(legacy)==Path.GetFullPath(cfg))continue;
    Directory.CreateDirectory(home);
    File.Copy(legacy,cfg+".before-"+ver+".bak",false);
    File.Copy(legacy,cfg,false);
    string oldThemes=Path.Combine(legacyDir,"ThemeImages");
    if(Directory.Exists(oldThemes)){
     string newThemes=Path.Combine(home,"ThemeImages");Directory.CreateDirectory(newThemes);
     foreach(string file in Directory.GetFiles(oldThemes,"*",SearchOption.AllDirectories)){
      string rel=file.Substring(oldThemes.Length).TrimStart('\\');string dest=Path.Combine(newThemes,rel);
      if(File.Exists(dest))continue;
      Directory.CreateDirectory(Path.GetDirectoryName(dest));
      File.Copy(file,dest,false);
     }
    }
    File.AppendAllText(log,"["+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"] migrated preferences from "+ver+" (read-only copy): "+legacy+"\r\n");
    return;
   }
  }catch{}
 }
 void openProfile(){
  if(!verifyingInstall)migrateLegacyHome();
  logged=true;loadPreferences();loadLocale();loadWindowHint();refresh();ensureDefaultModel();page=0;showLive=true;
 }
 MainWindow(){
   Title=BuildInfo.Title;Icon=Brand084.Mark();FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=16;
  Width=Math.Min(1456,SystemParameters.WorkArea.Width*.94);Height=Math.Min(939,SystemParameters.WorkArea.Height*.94);
  UseLayoutRounding=true;SnapsToDevicePixels=true;
  MinWidth=480;MinHeight=300;WindowStartupLocation=WindowStartupLocation.CenterScreen;
  var asm=Assembly.GetExecutingAssembly();
  Resources=(ResourceDictionary)XamlReader.Load(asm.GetManifestResourceStream("skin"));
  var names=asm.GetManifestResourceNames();
  accountAvailable=Array.IndexOf(names,"username")>=0&&Array.IndexOf(names,"account")>=0;
  user="本机游客";
  if(!guest&&accountAvailable){
   using(var r=new StreamReader(asm.GetManifestResourceStream("username")))user=r.ReadToEnd().Trim();
   using(var r=new StreamReader(asm.GetManifestResourceStream("account")))account=r.ReadToEnd().Trim();
  }
  Directory.CreateDirectory(home);cfg=Path.Combine(home,"preferences.json");session=Path.Combine(home,"session.bin");log=Path.Combine(home,"events.log");
  installOwnedKeys014();PreviewKeyDown+=workspaceKeys;
  if(guest||(accountAvailable&&remembered()))openProfile();
  render();
  SizeChanged+=delegate{resizeWorkspace014();};
  timer.Interval=TimeSpan.FromMilliseconds(100);timer.Tick+=delegate{if(logged){remoteTick();if(++externalTicks%10==0)pollExternal();}update();};timer.Start();
  Closing+=(sender,e)=>{
   if(datasetCopyCts014!=null){CancelDatasetCopy014();error="正在清理数据集临时副本，请稍后再关闭";e.Cancel=true;return;}
   if(clipBusy){error="文件仍在处理中，请稍后关闭";e.Cancel=true;return;}
   timer.Stop();foreach(var stopTool in toolStops014)stopTool();CancelActiveTasks014();stopTraining();if(switching084||!logged)return;
   save();finishTake(false);stop();closeExternal();stopInferencePlayback();ShutdownCreatorPlayers014();leavePreview();
  };
 }
 [System.Runtime.InteropServices.DllImport(dll,CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int inferenceChild084(IntPtr map,IntPtr request,IntPtr response,IntPtr owner,string runtime);
 [System.Runtime.InteropServices.DllImport(dll,CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int audioHost084(string pipe,IntPtr ring,string primary,int exclusive,string aux,int loopKind,string loopId,IntPtr outRing);
 [System.Runtime.InteropServices.DllImport(dll,CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int previewPlay084(string output,IntPtr clip);
 // Setup runs the real WPF constructor, device scan, layout and first render without
 // reading or migrating a user's preferences, starting capture, or installing a tray icon.
 static bool verifyingInstall;
 static int verifyInstall(){
  verifyingInstall=true;
  home=Path.Combine(Path.GetTempPath(),"TF-start-"+Guid.NewGuid().ToString("N"));
  try{
   LocalPaths014.NewDirectory(home);
   AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var w=new MainWindow{Opacity=0,ShowInTaskbar=false,ShowActivated=false};
   w.Show();w.UpdateLayout();
   bool ok=w.IsLoaded&&w.Content!=null&&w.ActualWidth>0&&w.ActualHeight>0;
   w.switching084=true;w.Close();app.Shutdown();
   return ok?0:12;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 13;}
  finally{
   try{
    foreach(string name in new[]{"preferences.json","events.log","preferences.json.tmp","session.bin"}){
     string file=Path.Combine(home,name);
     if(File.Exists(file))LocalPaths014.DeleteFile(file);
    }
    Directory.Delete(home,false);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 [STAThread] static void Main(){
  var cmd=Environment.GetCommandLineArgs();
  if(cmd.Length==2&&cmd[1]=="--verify-install"){Environment.ExitCode=verifyInstall();return;}
  if(cmd.Length>1&&cmd[1]=="--tts"){Environment.ExitCode=speechWorker();return;}
  if(cmd.Length>1&&cmd[1]=="--offline-084"){Environment.ExitCode=worker084();return;}
  if(cmd.Length>1&&cmd[1]=="--rvc-offline"){Environment.ExitCode=rvcOfflineCli(cmd);return;}
  if(cmd.Length>1&&cmd[1]=="--factory-worker-084"){Environment.ExitCode=scanWorker084();return;}
  if(cmd.Length>1&&cmd[1]=="--scan-vst3"){Environment.ExitCode=cmd.Length==3?scanPlugin084(cmd[2]):24;return;}
  if(cmd.Length>1&&(cmd[1]=="--stream-084"||cmd[1]=="--effect-084")){
   Environment.ExitCode=6;if(cmd.Length!=6)return;
   var handles=new IntPtr[4];
   for(int j=0;j<4;j++){long n;if(!long.TryParse(cmd[j+2],out n)||n<=0)return;handles[j]=new IntPtr(n);}
   if(cmd[1]=="--effect-084"){Environment.ExitCode=effectChild084(handles[0],handles[1],handles[2],handles[3]);return;}
   Environment.ExitCode=inferenceChild084(handles[0],handles[1],handles[2],handles[3],Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"onnxruntime.dll"));return;
  }
  if(cmd.Length>1&&cmd[1]=="--audio-host"){
   Environment.ExitCode=6;if(cmd.Length!=10)return;
   long h;if(!long.TryParse(cmd[3],out h)||h<=0)return;int ex;if(!int.TryParse(cmd[5],out ex))return;int kind;if(!int.TryParse(cmd[7],out kind))return;long oh;if(!long.TryParse(cmd[9],out oh))return;
   Environment.ExitCode=audioHost084(cmd[2],new IntPtr(h),cmd[4],ex,cmd[6],kind,cmd[8],new IntPtr(oh));return;
  }
  if(cmd.Length>1&&cmd[1]=="--preview-play"){
   Environment.ExitCode=6;if(cmd.Length!=4)return;long h;if(!long.TryParse(cmd[3],out h)||h<=0)return;
   Environment.ExitCode=previewPlay084(cmd[2],new IntPtr(h));return;
  }
  if(Array.IndexOf(Environment.GetCommandLineArgs(),"--account")>=0&&Array.IndexOf(Assembly.GetExecutingAssembly().GetManifestResourceNames(),"account")<0){
   MessageBox.Show("本构建仅支持游客，请直接启动。");return;
  }
  bool first;using(var singleton=new Mutex(true,"Local\\TimbreFacetDesktop01",out first)){
   if(!first&&Array.IndexOf(Environment.GetCommandLineArgs(),"--switch")>=0){try{first=singleton.WaitOne(5000);}catch(AbandonedMutexException){first=true;}}
   if(!first){MessageBox.Show("TimbreFacet 或旧版程序正在运行。请先退出旧窗口，再打开 "+BuildInfo.Version+"。");return;}
   AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
   var app=new Application();
   app.DispatcherUnhandledException+=delegate(object s,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e){halt();MessageBox.Show(e.Exception.Message,"操作失败，音频已停止");};
   try{
    var argv=Environment.GetCommandLineArgs();
    bool startup=startupAnimations014()&&SystemParameters.ClientAreaAnimation&&Array.IndexOf(argv,"--no-startup-animation")<0&&argv.Length==1;
    if(!startup){
     var w=new MainWindow();w.Loaded+=delegate{w.installTray();};w.Closed+=delegate{w.disposeTray();};app.Run(w);
    }else{
     StartupBrand brand=null;bool opened=false;Action open=null;
     open=delegate{if(opened)return;opened=true;try{var w=new MainWindow();w.Loaded+=delegate{w.installTray();};w.Closed+=delegate{w.disposeTray();};app.MainWindow=w;w.Show();}finally{if(brand!=null){brand.Hide();brand.Close();}}};
     brand=new StartupBrand{Skip=open};
     brand.Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){if(!opened){e.Cancel=true;app.Dispatcher.BeginInvoke(new Action(open));}};
     int hold=400,testHold;if(int.TryParse(Environment.GetEnvironmentVariable("TF_TEST_STARTUP_HOLD_MS"),out testHold)&&testHold>=100&&testHold<=15000)hold=testHold;
     var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(hold)};
     timer.Tick+=delegate{timer.Stop();open();};
     brand.Loaded+=delegate{brand.Activate();brand.Focus();string mark=Environment.GetEnvironmentVariable("TF_TEST_STARTUP_MARK");if(!string.IsNullOrEmpty(mark))try{File.WriteAllText(mark,"loaded");}catch{}timer.Start();};
     brand.Closed+=delegate{timer.Stop();};app.Run(brand);
    }
   }finally{singleton.ReleaseMutex();}
  }
 }
}
