using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using F=System.Windows.FrameworkElement;

// Reflow existing column groups without rebuilding their controls or losing focus.
class ResponsiveGrid014:Grid {
 bool stacked; int[] columns;
 protected override Size MeasureOverride(Size constraint){
  if(columns==null){columns=Children.Cast<UIElement>().Select(GetColumn).ToArray();}
  double fixedWidth=ColumnDefinitions.Where(x=>x.Width.IsAbsolute).Sum(x=>x.Width.Value);
  int stars=ColumnDefinitions.Count(x=>x.Width.IsStar);
  double threshold=fixedWidth+stars*96;
  // Large paired cards become a single column before their fields compress.
  if(stars==2&&fixedWidth<=32&&Children.Count<=3&&Children.OfType<Button>().Count()!=2)threshold=840;
  bool next=!double.IsInfinity(constraint.Width)&&constraint.Width<threshold&&Children.Count>1;
  if(next!=stacked){
   stacked=next;RowDefinitions.Clear();
   for(int i=0;i<Children.Count;i++){
    SetColumn(Children[i],next?0:columns[i]);SetRow(Children[i],next?i:0);
    SetColumnSpan(Children[i],next?ColumnDefinitions.Count:1);
    if(next)RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   }
  }
  return base.MeasureOverride(constraint);
 }
}
partial class Config {
 public int navigation014=0; // 0 automatic, 1 expanded, 2 icons
 public bool animations014=true,inspector014;
 public int liveMode014;
}
partial class MainWindow {
 Grid workspace014,workspaceColumns014;
 Border navHost014,inspectorHost014;
 ContentControl content014;
 StackPanel navigation014;
 TextBlock global014,task014;
 Button theme014,emergency014;
 int displayed014=-1;

 readonly Dictionary<int,ScrollViewer> pageViews014=new Dictionary<int,ScrollViewer>();
 readonly Dictionary<int,Dictionary<FieldInfo,object>> pageFields014=new Dictionary<int,Dictionary<FieldInfo,object>>();
 readonly Dictionary<int,string> pageSignatures014=new Dictionary<int,string>();
 readonly Dictionary<int,FrameworkElement> toolPages014=new Dictionary<int,FrameworkElement>();
 readonly Dictionary<string,string> toolTasks014=new Dictionary<string,string>();
 readonly List<Action> toolStops014=new List<Action>();
 readonly Dictionary<int,double> scroll014=new Dictionary<int,double>();
 string[] names014={"实时变声","设置中心","偏好与诊断","实时变声","专业调音台","高级参数","音色库","音频变声","模型训练","文本转语音","人声分离","模型工具"};
 readonly Dictionary<Brush,string> brushKeys014=new Dictionary<Brush,string>();
 void bindTheme014(){
  var roots=new List<DependencyObject>();if(workspace014!=null)roots.Add(workspace014);roots.AddRange(pageViews014.Values);roots.AddRange(toolPages014.Values);if(inspectorView014!=null)roots.Add(inspectorView014);
  var seen=new HashSet<DependencyObject>();
  foreach(var root in roots)foreach(var element in descendants014(root).OfType<FrameworkElement>()){
   if(!seen.Add(element))continue;
   foreach(string prop in new[]{"Foreground","Background","BorderBrush","CaretBrush","Fill","Stroke"}){
    var field=element.GetType().GetField(prop+"Property",BindingFlags.Public|BindingFlags.Static|BindingFlags.FlattenHierarchy);
    if(field==null)continue;var dp=field.GetValue(null) as DependencyProperty;if(dp==null)continue;
    var b=element.GetValue(dp) as Brush;string key;if(b!=null&&brushKeys014.TryGetValue(b,out key))element.SetResourceReference(dp,key);
   }
  }
  brushKeys014.Clear();
 }
 void setBrush014(string key,Brush value){
  var current=Resources[key] as SolidColorBrush;var next=value as SolidColorBrush;
  if(current!=null&&next!=null&&!current.IsFrozen){current.Color=next.Color;current.Opacity=next.Opacity;}else Resources[key]=value;
 }
 string signature014(){return json.Serialize(conf)+"|"+running+"|"+rec+"|"+sendMuted+"|"+muted+"|"+listening+"|"+inferenceBusy+"|"+trainBusy+"|tasks:"+string.Join(",",taskItems014.Take(10).Select(x=>x.id+":"+x.status).ToArray());}
 void navigate014(int target,int section){
  if(target==3){target=section==1?1:0;if(section!=1)conf.liveMode014=1;}
  if(target==2){target=1;settingsTab014=1;}
  if(target==5){conf.inspector014=true;target=0;}
  if(target<0||target>=names014.Length)return;
  if(displayed014==target){page=target;render();return;}
  if(currentScroll!=null&&displayed014>=0)scroll014[displayed014]=currentScroll.VerticalOffset;
  if(displayed014>=0&&pageSignatures014.ContainsKey(displayed014))pageSignatures014[displayed014]=signature014();
  page=target;renderWorkspace014(true);
 }
 int settingsTab014;
 CheckBox animationToggle014(){
  var c=new CheckBox{Content="启用界面动画",IsChecked=conf.animations014,Margin=new Thickness(0,8,0,8)};
  c.Click+=delegate{conf.animations014=c.IsChecked==true;save();};return c;
 }
 void updateTheme014(){
  bindTheme014();
  if(theme014!=null)theme014.Content=conf.customSkin!=null?conf.customSkin.name:paletteId==0?"蓝白":paletteId==2?"深色":paletteId==1?"渐变紫色":"兼容霓虹";
 }
 void buildWorkspace014(){
  workspace014=new Grid{Background=Background,UseLayoutRounding=true};
  workspace014.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  workspace014.RowDefinitions.Add(new RowDefinition());workspace014.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  var top=new DockPanel{Margin=new Thickness(12,8,12,8)};
  var toggle=btn(icon("nav.menu"),()=>{conf.navigation014=navHost014.Width>100?2:1;save();resizeWorkspace014();});
  toggle.ToolTip="展开 / 收起导航栏";System.Windows.Automation.AutomationProperties.SetName(toggle,"展开或收起导航栏");
  DockPanel.SetDock(toggle,Dock.Left);top.Children.Add(toggle);
  emergency014=btn("外发急停",()=>emergencyAction(emergency),"danger");emergency014.ToolTip="Ctrl+F12 · 立即停止内置外发";
  DockPanel.SetDock(emergency014,Dock.Right);top.Children.Add(emergency014);
  theme014=btn("蓝白",()=>setPalette(paletteId==0?2:paletteId==2?1:0));theme014.Margin=new Thickness(8,0,8,0);theme014.ToolTip="切换蓝白、深色、渐变紫色";
  DockPanel.SetDock(theme014,Dock.Right);top.Children.Add(theme014);
  state=T("",13);global014=T("",12,"sub");global014.TextWrapping=TextWrapping.Wrap;
  top.Children.Add(pad(stack(state,global014),12));workspace014.Children.Add(box(top,"card",0,0));
  workspaceColumns014=new Grid();workspaceColumns014.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});workspaceColumns014.ColumnDefinitions.Add(new ColumnDefinition());workspaceColumns014.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  Grid.SetRow(workspaceColumns014,1);workspace014.Children.Add(workspaceColumns014);
  navigation014=new StackPanel();navHost014=box(new ScrollViewer{Content=navigation014,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},"side",8,0);workspaceColumns014.Children.Add(navHost014);
  content014=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,Margin=new Thickness(16,8,16,8)};Grid.SetColumn(content014,1);workspaceColumns014.Children.Add(content014);
  inspectorHost014=box(null,"card",8,12);Grid.SetColumn(inspectorHost014,2);workspaceColumns014.Children.Add(inspectorHost014);
  task014=T("",12,"sub");warning=T("",12,"bad");warning.TextWrapping=TextWrapping.Wrap;warning.MaxHeight=48;
  var foot=box(stack(task014,warning),"card",8,0);Grid.SetRow(foot,2);workspace014.Children.Add(foot);
  Content=workspace014;updateTheme014();
 }
 void buildNavigation014(bool compact){
  navigation014.Children.Clear();navigation014.Children.Add(pad(T(compact?"TF":"TimbreFacet",compact?18:22,"primary",true),compact?0:8,8,0,16));
  var groups=new[]{new[]{0,4,6},new[]{7,9,10},new[]{8,11},new[]{1}};var captions=new[]{"核心功能","音频创作","模型开发","系统"};
  for(int g=0;g<groups.Length;g++){
   navigation014.Children.Add(pad(T(compact?"·":captions[g],12,"sub"),8,12,0,4));
   foreach(int id in groups[g]){
    int n=id;string key=id<icons.Length?icons[id]:id==9?"audio.speech":id==10?"audio.split":"nav.tools";
    var b=btn(compact?(object)icon(key):label(key,names014[id]),()=>go(n),page==id?"selected":"plain");
    b.HorizontalContentAlignment=HorizontalAlignment.Stretch;if(compact)b.Padding=new Thickness(4);b.Margin=new Thickness(0,2,0,2);b.MinHeight=40;b.ToolTip=names014[id];
    System.Windows.Automation.AutomationProperties.SetName(b,names014[id]);System.Windows.Automation.AutomationProperties.SetAutomationId(b,"nav-"+id);navigation014.Children.Add(b);
   }
  }
  var auto=btn(compact?(object)icon("nav.auto"):"自动适应宽度",()=>{conf.navigation014=0;save();resizeWorkspace014();},"plain");if(compact)auto.Padding=new Thickness(4);auto.ToolTip="按窗口宽度自动展开或收起";System.Windows.Automation.AutomationProperties.SetName(auto,"自动适应宽度");navigation014.Children.Add(pad(auto,0,16));
  string compactVersion=BuildInfo.DisplayVersion.Substring(BuildInfo.DisplayVersion.LastIndexOf('-')+1);
  var versionLabel=T(compact?compactVersion:BuildInfo.DisplayVersion+" · 本地离线",11,"sub");versionLabel.ToolTip=BuildInfo.DisplayVersion;
  navigation014.Children.Add(pad(versionLabel,compact?0:8,12));
 }
 void resizeWorkspace014(){
  if(workspace014==null)return;
  double width=ActualWidth>0?ActualWidth:Width;
  bool compact=conf.navigation014==2||width<1080&&conf.navigation014!=1||width<800;
  double nav=compact?64:208;
  if(navHost014.Width!=nav){navHost014.Padding=new Thickness(compact?4:8);navHost014.Width=nav;buildNavigation014(compact);}
  bool right=conf.inspector014&&page==0&&width>=1400;
  inspectorHost014.Visibility=right?Visibility.Visible:Visibility.Collapsed;inspectorHost014.Width=right?400:0;
  if(inlineInspector014!=null)inlineInspector014.Visibility=conf.inspector014&&!right?Visibility.Visible:Visibility.Collapsed;
  // The same inspector remains attached to exactly one host as width changes.
  if(inspectorView014!=null){
   if(right&&inspectorHost014.Child!=inspectorView014){if(inlineInspector014!=null)inlineInspector014.Child=null;inspectorHost014.Child=inspectorView014;}
   else if(!right&&inlineInspector014!=null&&inlineInspector014.Child!=inspectorView014){inspectorHost014.Child=null;inlineInspector014.Child=inspectorView014;}
  }
 }
 Border inlineInspector014;ScrollViewer inspectorView014;
 void renderWorkspace014(bool navigation){
  var focusedButton=Keyboard.FocusedElement as Button;
  string focusId=focusedButton==null?"":System.Windows.Automation.AutomationProperties.GetAutomationId(focusedButton);
  string focusText=focusedButton!=null&&focusedButton.Content is string?(string)focusedButton.Content:"";
  if(!logged){theme();login();return;}
  theme();if(workspace014==null)buildWorkspace014();workspace014.Background=Background;
  int target=page;if(target==2){target=page=1;settingsTab014=1;}if(target==5){target=page=0;conf.inspector014=true;}
  if(displayed014>=0&&displayed014!=target)StopCreatorAudio014();
  double offset=currentScroll!=null&&displayed014==target?currentScroll.VerticalOffset:scroll014.ContainsKey(target)?scroll014[target]:0;
  string sig=signature014();bool reuse=navigation&&pageViews014.ContainsKey(target)&&pageSignatures014[target]==sig;
  if(target>=9)reuse=pageViews014.ContainsKey(target)&&toolPages014.ContainsKey(target);
  if(!reuse&&target>=9&&pageViews014.ContainsKey(target))pageViews014.Remove(target);
  if(!reuse){
   var draft=pageViews014.ContainsKey(target)?captureDraft014(pageViews014[target]):null;
   routeLabel=null;refreshBoard=null;showOfficial=null;remoteTab=false;
   F body;
   if(target>=9){if(!toolPages014.ContainsKey(target))toolPages014[target]=target==9?ttsPage014():target==10?separatePage014():modelToolsPage014();body=toolPages014[target];var parent=body.Parent as ContentControl;if(parent!=null)parent.Content=null;}
   else if(target==0){
    var liveModes014=new[]{"标准模式","简洁模式","专家模式"};
    int liveModeIndex=Math.Max(0,Math.Min(2,conf.liveMode014));
    var mode=combo(liveModes014,liveModes014[liveModeIndex],s=>{conf.liveMode014=Array.IndexOf(liveModes014,s);save();render();});
    var advancedButton=btn(conf.inspector014?"收起高级参数":"高级参数",()=>{conf.inspector014=!conf.inspector014;save();render();},"accent");
    F live=liveModeIndex==1?studioSimple014():liveModeIndex==2?studioExpert014():studioStandard014();
    if(inspectorHost014!=null)inspectorHost014.Child=null;
    inlineInspector014=new Border();inspectorView014=null;
    if(conf.inspector014)inspectorView014=new ScrollViewer{Content=rvcPage(),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    body=stack(row("* 8 Auto",mode,null,advancedButton),gap(16),live,gap(12),taskPanel014(),gap(),inlineInspector014);
   }
   else if(target==1){body=stack(row("* 8 *",btn("设备与路由",()=>{settingsTab014=0;render();},settingsTab014==0?"selected":""),null,btn("偏好与诊断",()=>{settingsTab014=1;render();},settingsTab014==1?"selected":"")),gap(16),settingsTab014==0?routing():settings());}
   else body=target==4?consolePage():target==6?libraryPage014():target==7?inferencePage():trainWorkbench014();
   var heading=T(names014[target],24,"ink",true);heading.Margin=new Thickness(0,0,0,16);
   var pagePanel=stack(heading,body);var scroll=new ScrollViewer{Content=pagePanel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   // Scroll viewport constrains all responsive grids. No fixed content minimum.
   pageViews014[target]=scroll;pageSignatures014[target]=sig;
   pageFields014[target]=captureFields014(scroll);restoreDraft014(scroll,draft);
  }else restoreFields014(pageFields014[target]);
  currentScroll=pageViews014[target];content014.Content=currentScroll;displayed014=target;
  currentScroll.ScrollToVerticalOffset(offset);buildNavigation014(navHost014.Width<100);resizeWorkspace014();updateTheme014();update();
  analysisRefresh014(target);
  if(focusedButton!=null){
   var replacement=descendants014(workspace014).OfType<Button>().FirstOrDefault(b=>b.IsEnabled&&((focusId!=""&&System.Windows.Automation.AutomationProperties.GetAutomationId(b)==focusId)||(!navigation&&focusId==""&&focusText!=""&&Equals(b.Content,focusText))));
   if(replacement!=null)Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>replacement.Focus()));
  }
  if(navigation&&conf.animations014&&SystemParameters.ClientAreaAnimation)content014.BeginAnimation(OpacityProperty,new DoubleAnimation(.65,1,TimeSpan.FromMilliseconds(120)));
 }
 Dictionary<FieldInfo,object> captureFields014(DependencyObject root){
  var controls=new HashSet<DependencyObject>(descendants014(root));
  var result=new Dictionary<FieldInfo,object>();
  foreach(var f in GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic)){
   if(f.Name.EndsWith("014")||f.Name=="state"||f.Name=="warning")continue;
   if((typeof(DependencyObject).IsAssignableFrom(f.FieldType)&&controls.Contains(f.GetValue(this) as DependencyObject))||f.Name=="refreshBoard"||f.Name=="showOfficial"||f.Name=="remoteTab")result[f]=f.GetValue(this);
  }return result;
 }
 void restoreFields014(Dictionary<FieldInfo,object> values){foreach(var v in values)if(!v.Key.IsInitOnly)v.Key.SetValue(this,v.Value);}
 static IEnumerable<DependencyObject> descendants014(DependencyObject root){
  yield return root;foreach(object c in LogicalTreeHelper.GetChildren(root))if(c is DependencyObject)foreach(var d in descendants014((DependencyObject)c))yield return d;
 }
 class Draft014{public string Name,Text;public int Start,Length;public bool Focus,Persistent;}
 List<Draft014> captureDraft014(DependencyObject root){return descendants014(root).OfType<TextBox>().Where(x=>!x.IsReadOnly).Select(x=>new Draft014{Name=System.Windows.Automation.AutomationProperties.GetName(x),Text=x.Text,Start=x.SelectionStart,Length=x.SelectionLength,Focus=x.IsKeyboardFocusWithin,Persistent=Convert.ToString(x.Tag)=="persistent-draft014"}).ToList();}
 void restoreDraft014(DependencyObject root,List<Draft014> values){
  if(values==null)return;var boxes=descendants014(root).OfType<TextBox>().Where(x=>!x.IsReadOnly).ToArray();
  // Only preserve actively edited text across structural refreshes. Other fields follow their authoritative config.
  for(int i=0;i<Math.Min(boxes.Length,values.Count);i++){var v=values[i];if((!v.Focus&&!v.Persistent)||v.Name!=System.Windows.Automation.AutomationProperties.GetName(boxes[i]))continue;var b=boxes[i];b.Text=v.Text;b.Select(v.Start,v.Length);if(v.Focus)Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>b.Focus()));}
 }
 bool confirm014(string message,string titleText){
  bool result=false;
  var dialog=new Window{Owner=this,Title=titleText,Width=Math.Min(440,ActualWidth-32),SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=color("card"),Foreground=color("ink"),Resources=Resources,ShowInTaskbar=false};
  var cancel=btn("取消",()=>dialog.Close());cancel.IsCancel=true;
  var accept=btn("确认",()=>{result=true;dialog.Close();},"main");accept.IsDefault=true;
  dialog.Content=pad(stack(wrapNote(message,"ink"),gap(16),row("* 8 *",cancel,null,accept)),24,24,24,24);dialog.ShowDialog();return result;
 }
 static bool startupAnimations014(){
  try{var file=System.IO.Path.Combine(home,"preferences.json");if(!System.IO.File.Exists(file))return true;return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Config>(System.IO.File.ReadAllText(file)).animations014;}catch{return false;}
 }
 F searchLibrary014(F body){
  var search=new TextBox{ToolTip="按音色名称和文件筛选",Margin=new Thickness(0,0,0,8)};
  System.Windows.Automation.AutomationProperties.SetName(search,"搜索音色");search.Tag="persistent-draft014";
  var cards=descendants014(body).OfType<Border>().Where(b=>descendants014(b).OfType<Button>().Any(x=>Convert.ToString(x.Content)=="打开")&&!descendants014(b).OfType<Button>().Any(x=>Convert.ToString(x.Content)=="TTS")).ToArray();
  var empty=wrapNote("没有匹配的音色。清除搜索或使用导入按钮添加模型。");empty.Visibility=Visibility.Collapsed;
  search.TextChanged+=delegate{int count=0;foreach(var card in cards){bool match=string.Join(" ",descendants014(card).OfType<TextBlock>().Select(x=>x.Text)).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0;card.Visibility=match?Visibility.Visible:Visibility.Collapsed;if(match)count++;}empty.Visibility=cards.Length>0&&count==0?Visibility.Visible:Visibility.Collapsed;};
  return stack(T("搜索音色",13,"sub"),gap(4),search,empty,body);
 }
 void updateWorkspace014(){
  if(global014==null)return;
  string device=running?(aiMode?(gpuActive()!=0?"DirectML GPU":"CPU"):"CPU / DSP"):"不可用（引擎未启动）";
  string cost=running&&(!aiMode||blocks>0)?(aiMode?workerMs:metrics[2]).ToString("F2")+" ms":"不可用";
  global014.Text="引擎 "+kind+"  ·  音色 "+(aiMode?conf.aiName:conf.selected)+"  ·  "+device+"  ·  处理 "+cost+"  ·  GPU 使用率 / 显存 不可用";
  global014.ToolTip=global014.Text;
  emergency014.Content=emergency?"解除急停":"外发急停";
  var taskActive=taskItems014.FirstOrDefault(x=>x.IsActive);
  task014.Text="外发 "+(emergency?"急停":running&&!sendMuted?"已启用":"关闭")+"  ·  "+(taskActive!=null?taskActive.name+" "+TaskStatusText014(taskActive.status):trainBusy?"训练运行中":modelImportBusy?"模型导入中":inferenceBusy?"推理运行中":clipBusy?"音频处理中":"就绪")+string.Concat(toolTasks014.Where(x=>x.Value=="运行中").Select(x=>"  ·  "+x.Key+" "+x.Value));task014.ToolTip=task014.Text;
  if(taskRefresh014!=null){try{taskRefresh014();}catch{}}
  if(trainMonitorRefresh014!=null)trainMonitorRefresh014();
 }
}
