using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

static class DesktopProbe014 {
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool GetKeyboardState(byte[] state);
 [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] state);
 const BindingFlags inst=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static Window win;
 static object cfg;
 static int failures;
 static string dir;
 static object Get(object o,string name){return o.GetType().GetField(name,inst).GetValue(o);}
 static void Set(object o,string name,object value){o.GetType().GetField(name,inst).SetValue(o,value);}
 static object Call(string name,params object[] args){return win.GetType().GetMethod(name,inst).Invoke(win,args);}
 static void Check(bool ok,string label){Console.WriteLine((ok?"PASS ":"FAIL ")+label);if(!ok)failures++;}
 static IEnumerable<DependencyObject> Walk(DependencyObject root){
  yield return root;
  foreach(object o in LogicalTreeHelper.GetChildren(root))if(o is DependencyObject)
   foreach(var value in Walk((DependencyObject)o))yield return value;
 }
 static IEnumerable<T> Controls<T>() where T:class{return Walk(win).OfType<T>();}
 static Button Button(string name){return Controls<Button>().FirstOrDefault(b=>Equals(b.Content,name));}
 static bool Usable(FrameworkElement control,double logicalWidth){
  return control!=null&&control.IsVisible&&control.IsEnabled&&control.ActualWidth>=logicalWidth&&
   LayoutInformation.GetLayoutSlot(control).Width>=logicalWidth&&control.ActualHeight>12;
 }
 static void Click(Button button){button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));Pump();}
 static void Pump(){
  var frame=new DispatcherFrame();
  Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));
  Dispatcher.PushFrame(frame);win.UpdateLayout();
 }
 static void Save(Window w,string name){
  var v=(FrameworkElement)w.Content;v.UpdateLayout();
  var image=new RenderTargetBitmap((int)Math.Ceiling(v.ActualWidth),(int)Math.Ceiling(v.ActualHeight),96,96,PixelFormats.Pbgra32);
  var visual=new DrawingVisual();
  using(var dc=visual.RenderOpen()){
   var rect=new Rect(0,0,v.ActualWidth,v.ActualHeight);
   dc.DrawRectangle(w.Background,null,rect);dc.DrawRectangle(new VisualBrush(v),null,rect);
  }
  image.Render(visual);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
  using(var file=new FileStream(Path.Combine(dir,name+".png"),FileMode.CreateNew))png.Save(file);
 }
 static void Go(int page){Call("go",page);Pump();}
 static void Layout(){
  var screens=System.Windows.Forms.Screen.AllScreens;
  Console.WriteLine("hardware monitors="+screens.Length);
  foreach(var screen in screens)Console.WriteLine(screen.DeviceName+" "+screen.Bounds+" "+screen.WorkingArea);
  uint dpi=GetDpiForWindow(new WindowInteropHelper(win).Handle);
  Console.WriteLine("owner_dpi="+dpi+" WPF_scale="+VisualTreeHelper.GetDpi(win).DpiScaleX);
  double wide=win.Width,h=win.Height;
  win.WindowState=WindowState.Maximized;Pump();
  Check(win.WindowState==WindowState.Maximized&&win.ActualWidth>=wide-1&&win.ActualHeight>=h-1,"maximize "+win.ActualWidth+"x"+win.ActualHeight);
  Save(win,"maximized");
  win.WindowState=WindowState.Normal;Pump();
  Check(Math.Abs(win.ActualWidth-wide)<2&&Math.Abs(win.ActualHeight-h)<2,"restore dimensions");
  for(int k=1;k<screens.Length;k++){
   var screen=screens[k];win.Left=(screen.WorkingArea.Left+24)*96.0/dpi;win.Top=(screen.WorkingArea.Top+24)*96.0/dpi;Pump();
   Console.WriteLine("moved_to="+System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(win).Handle).DeviceName+" dpi="+GetDpiForWindow(new WindowInteropHelper(win).Handle));
  }
  win.Left=8;win.Top=8;win.Width=640;win.Height=360;Pump();
  var nav=Controls<Button>().Where(b=>AutomationProperties.GetAutomationId(b).StartsWith("nav-")).ToArray();
  Check(nav.Length==9&&((Border)Get(win,"navHost014")).Width==64,"compact navigation 9 entries");
  Check(!Controls<TextBlock>().Any(t=>t.Text=="α1"),"no obsolete alpha label in compact navigation");
  foreach(int id in new[]{0,4,6,7,9,10,8,11,1}){
   var b=Controls<Button>().Single(item=>AutomationProperties.GetAutomationId(item)=="nav-"+id);
   b.BringIntoView();Pump();Click(b);
   var panic=(Button)Get(win,"emergency014");var root=(FrameworkElement)win.Content;
   var pt=panic.TranslatePoint(new Point(),root);
   Check((int)Get(win,"page")==id&&Usable(panic,72)&&pt.X>=0&&pt.Y>=0&&pt.X+panic.ActualWidth<=root.ActualWidth+1&&pt.Y+panic.ActualHeight<=root.ActualHeight+1,
    "navigation and emergency in viewport id="+id);
  }
  bool seen=false;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
  timer.Tick+=delegate{
   var w=Application.Current.Windows.Cast<Window>().FirstOrDefault(o=>o!=win&&o.IsVisible);
   if(w==null)return;timer.Stop();seen=true;
   try{
    var accept=Walk(w).OfType<Button>().Single(b=>Equals(b.Content,"保存并应用"));
    var pt=accept.TranslatePoint(new Point(),(FrameworkElement)w.Content);
    Check(w.ActualHeight<=win.ActualHeight+1&&w.ActualWidth<=win.ActualWidth+1&&Usable(accept,80)&&pt.Y>=0&&pt.Y+accept.ActualHeight<=w.ActualHeight,
      "theme dialog fits small owner and save action is reachable "+w.ActualWidth+"x"+w.ActualHeight);
    Save(w,"editor-small");
    byte[] old=new byte[256],pressed=new byte[256];pressed[0x11]=pressed[0xa2]=128;
    if(!GetKeyboardState(old)||!SetKeyboardState(pressed))throw new Exception("keyboard state");
    try{
     var key=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(w),Environment.TickCount,Key.F12){RoutedEvent=Keyboard.PreviewKeyDownEvent};
     w.RaiseEvent(key);
     Check(key.Handled&&(bool)Get(win,"emergency")&&(bool)Get(win,"sendMuted"),"Ctrl+F12 during modal theme editing");
     win.GetType().GetMethod("emergencySend",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{0});
     Set(win,"emergency",false);Set(win,"error","");
    }finally{SetKeyboardState(old);}
   }finally{w.Close();}
  };
  timer.Start();Call("editSkin");Pump();Check(seen,"editor opened and closed");
  win.Width=Math.Min(1456,SystemParameters.WorkArea.Width-22);win.Height=Math.Min(940,SystemParameters.WorkArea.Height-22);
  Go(0);
 }
 static void Keys(){
  // Thread-local virtual keyboard state only. No SendInput, global hotkey or
  // keyboard input to any other application.
  byte[] old=new byte[256];
  if(!GetKeyboardState(old))throw new Exception("keyboard state");
  try{
   byte[] pressed=new byte[256];pressed[0x11]=pressed[0xa2]=128;
   if(!SetKeyboardState(pressed))throw new Exception("thread-local control state");
   var src=PresentationSource.FromVisual(win);
   foreach(int p in new[]{0,9,8,4}){
    Set(cfg,"animations014",p!=0);Call("setPalette",p%3);Go(p);
    var key=new KeyEventArgs(Keyboard.PrimaryDevice,src,Environment.TickCount,Key.F12){RoutedEvent=Keyboard.PreviewKeyDownEvent};
    win.RaiseEvent(key);
    Check(key.Handled&&(bool)Get(win,"emergency")&&(bool)Get(win,"sendMuted"),"WPF Ctrl+F12 page="+p+" palette="+p%3);
    win.GetType().GetMethod("emergencySend",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{0});
    Set(win,"emergency",false);
   }
  }finally{SetKeyboardState(old);}
  Set(cfg,"animations014",false);Set(win,"error","");Call("setPalette",0);Go(0);
 }
 static void Studio(){
  var input=Controls<Slider>().First(s=>AutomationProperties.GetName(s)=="音高偏移");
  var ai=Get(cfg,"ai");float old=(float)Get(ai,"pitch"),next=old>=20?old-2:old+2;
  input.Value=next;Pump();Check((float)Get(ai,"pitch")==next,"pitch slider write");
  Click(Button("撤销"));Check((float)Get(ai,"pitch")==old,"undo restores pitch");
  Click(Button("重做"));Check((float)Get(ai,"pitch")==next,"redo survives page render");
  input=Controls<Slider>().First(s=>AutomationProperties.GetName(s)=="音高偏移");
  input.Value=next+1;Pump();Call("render");Pump();Go(8);Go(0);Click(Button("撤销"));
  Check((float)Get(ai,"pitch")==next,"undo survives reflow and navigation");
  var keyLock=Controls<Button>().Single(b=>AutomationProperties.GetName(b)=="锁定 2");Click(keyLock);
  Check(!Controls<Slider>().First(s=>AutomationProperties.GetName(s)=="输出音量").IsEnabled,"locked parameter is visibly disabled");
  Click(Controls<Button>().Single(b=>AutomationProperties.GetName(b)=="锁定 2"));
  Check(Controls<Slider>().First(s=>AutomationProperties.GetName(s)=="输出音量").IsEnabled,"unlocked parameter is editable");
  var expected=new[]{"1024","Hamming","线性频率","热力","60"};
  foreach(string item in expected){
   var c=Controls<ComboBox>().First(combo=>combo.Items.Contains(item));
   Check(Usable(c,68),"analysis option "+item+" allocated width="+LayoutInformation.GetLayoutSlot(c).Width);
  }
  foreach(int fps in new[]{15,30,60}){
   var c=Controls<ComboBox>().First(combo=>combo.Items.Contains("60")&&combo.Items.Contains("15"));
   c.SelectedItem=fps.ToString();Pump();
   var timer=(DispatcherTimer)Get(win,"analysisTimer014");
   Check((int)Get(cfg,"analysisFps014")==fps&&Math.Abs(timer.Interval.TotalMilliseconds-1000.0/fps)<1,"FPS binding "+fps);
  }
  var viz=Button("关闭可视化");viz.BringIntoView();Pump();
  ((ScrollViewer)Get(win,"currentScroll")).ScrollToEnd();Pump();Save(win,"analysis-controls");
  Click(viz);
  Check(!(bool)Get(cfg,"analysisEnabled014")&&!((DispatcherTimer)Get(win,"analysisTimer014")).IsEnabled&&
    !(bool)Get(Get(win,"analysisEngine014"),"Running"),"visualization off stops polling and subscription");
  Click(Button("开启可视化"));Check((bool)Get(cfg,"analysisEnabled014"),"visualization restored");
  Set(cfg,"liveMode014",1);Call("render");Pump();
  Check(Controls<TextBlock>().Any(t=>t.Text=="引擎"),"simple mode engine card");
  var model=Controls<ComboBox>().FirstOrDefault(b=>b.Items.Contains("QA_RC2"));
  Check(Usable(model,108),"simple mode model selector");
  Save(win,"simple-mode");Set(cfg,"liveMode014",0);Call("render");Pump();
  Set(cfg,"inferShareParams014",true);
  foreach(int p in new[]{5,7}){
   Go(p);
   var names=new[]{"PM","YIN","RMVPE","FCPE","Harvest","CREPE"};
   foreach(int alg in new[]{1,2,3,4,5,0}){
    var button=Button(names[alg]);
    Check(Usable(button,46),"F0 control "+p+" "+names[alg]+" width="+(button==null?-1:LayoutInformation.GetLayoutSlot(button).Width));
    if(button!=null&&button.IsEnabled){
     Click(button);Check(((float[])Get(ai,"k"))[21]==alg,"bound F0 "+p+" "+names[alg]);
    }
   }
  }
  Go(8);var import=Button("导入配置");
  Check(Usable(import,84),"training project import button in tree");Save(win,"training-actions");
 }
 [STAThread] static int Main(string[] args){
  try{
   dir=Path.GetFullPath(args[0]);
   if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("Evidence directory must be new");
   Directory.CreateDirectory(dir);
   AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
   RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var t=Assembly.LoadFrom("TimbreFacet.exe").GetType("MainWindow");
   t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(dir,"profile/0.1.4/Guest"));
   win=(Window)Activator.CreateInstance(t,true);
   app.MainWindow=win;win.ShowInTaskbar=false;win.ShowActivated=false;win.Opacity=0;
   cfg=Get(win,"conf");Set(cfg,"animations014",false);Set(cfg,"liveMode014",0);Set(cfg,"inspector014",false);
   win.Show();Pump();
   Layout();Keys();Studio();
   win.Close();app.Shutdown();Console.WriteLine("FAILURES="+failures);
   return failures>0?1:0;
  }catch(Exception e){Console.WriteLine(e);return 2;}
 }
}
