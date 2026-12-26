using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using F=System.Windows.FrameworkElement;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

// 0.1.4-alpha.3: native voice library. Metadata comes from voice.meta.json and
// file lengths only; full ONNX weights are never read to render the page.
partial class Config {
 public string libraryView014="card",librarySection014="全部音色",librarySearch014="",librarySort014="名称",libraryFilter014="全部";
 public string librarySelected014="",libraryDiagnostic014="";
 public List<string> libraryFavorites014=new List<string>(),libraryRecent014=new List<string>(),libraryHidden014=new List<string>();
 public Dictionary<string,List<string>> libraryTags014=new Dictionary<string,List<string>>();
 public Dictionary<string,List<string>> libraryCategories014=new Dictionary<string,List<string>>();
 public Dictionary<string,string> libraryCustomNames014=new Dictionary<string,string>(),libraryCovers014=new Dictionary<string,string>();
 public Dictionary<string,long> libraryImportTimes014=new Dictionary<string,long>(),libraryLastUsed014=new Dictionary<string,long>();
}
class ModelEntry014 {
 public string Name="",Dir="",Version="未知",Speakers="未知",F0="未知",IndexStatus="无索引",Error="",Fingerprint="";
 public int SampleRate,FeatureDim,FrameSamples,SpeakerId,SpeakerCount=1,IndexDim;
 public long SizeBytes,ImportTime,LastUsedTime;
 public bool HasVoice,HasContent,HasIndex;
}
partial class MainWindow {
 readonly Dictionary<string,ModelEntry014> libraryCache014=new Dictionary<string,ModelEntry014>();
 System.Media.SoundPlayer libraryPlayer014;

 static long MetaLong014(Dictionary<string,object> m,string k,long d){try{return m!=null&&m.ContainsKey(k)?Convert.ToInt64(m[k]):d;}catch{return d;}}
 static string MetaText014(Dictionary<string,object> m,string k,string d){try{return m!=null&&m.ContainsKey(k)?Convert.ToString(m[k]):d;}catch{return d;}}
 List<ModelEntry014> ScanLibrary014(bool force=false){
  if(force)libraryCache014.Clear();
  var result=new List<ModelEntry014>();
  try{
   if(!Directory.Exists(modelsRoot))return result;
   foreach(string dir in Directory.GetDirectories(modelsRoot)){
    string nm=Path.GetFileName(dir);if(nm.StartsWith("_")||nm.StartsWith("."))continue;
    string voice=Path.Combine(dir,"voice.onnx"),content=Path.Combine(dir,"content.onnx"),metaPath=Path.Combine(dir,"voice.meta.json");
    if(!File.Exists(voice)&&!File.Exists(content)&&!File.Exists(metaPath))continue;
    ModelEntry014 e;if(!force&&libraryCache014.TryGetValue(dir,out e)){result.Add(e);continue;}
    e=new ModelEntry014{Name=nm,Dir=dir,HasVoice=File.Exists(voice),HasContent=File.Exists(content),ImportTime=new FileInfo(dir).CreationTimeUtc.Ticks};
    try{foreach(string f in Directory.EnumerateFiles(dir))e.SizeBytes+=new FileInfo(f).Length;}catch{}
    Dictionary<string,object> meta=null;
    if(File.Exists(metaPath)){try{meta=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(metaPath,Encoding.UTF8));}catch(Exception ex){e.Error="voice.meta.json 解析失败: "+ex.Message;}}
    e.Version=MetaText014(meta,"version","未知").ToLowerInvariant();
    e.SampleRate=(int)MetaLong014(meta,"sampleRate",MetaLong014(meta,"sr",0));
    e.FeatureDim=(int)MetaLong014(meta,"featureDim",0);
    e.FrameSamples=(int)MetaLong014(meta,"frameSamples",0);
    e.SpeakerId=(int)MetaLong014(meta,"speakerId",0);e.SpeakerCount=Math.Max(1,(int)MetaLong014(meta,"speakerCount",1));
    if(e.Version=="未知"&&e.FeatureDim==256)e.Version="v1";if(e.Version=="未知"&&e.FeatureDim==768)e.Version="v2";
    if(e.Version=="")e.Version="未知";if(e.FeatureDim==0)e.Error=(e.Error==""?"缺少 featureDim / sampleRate":e.Error);
    object f0=null;if(meta!=null&&meta.ContainsKey("f0"))f0=meta["f0"];
    e.F0=f0==null?"未知":(Convert.ToInt64(f0)!=0?"带 F0":"无 F0");
    e.Speakers=e.SpeakerCount+" 个"+(e.SpeakerCount>1?"（多说话人）":"（单说话人）");
    string feat=Path.Combine(dir,"features.f32");
    if(File.Exists(feat)&&e.FeatureDim>0){
     long n=new FileInfo(feat).Length;long stride=(long)e.FeatureDim*4;long rows=n/stride;
     e.HasIndex=n>0&&n%stride==0&&rows>=1&&rows<=4096;
     e.IndexDim=e.FeatureDim;e.IndexStatus=e.HasIndex?("可用 · "+rows+" 行 / "+e.FeatureDim+" 维"):"索引无效";
    }else{
     var idx=Directory.GetFiles(dir,"*.index").FirstOrDefault();
     if(idx!=null){e.HasIndex=true;e.IndexDim=e.FeatureDim;e.IndexStatus="存在 .index（待绑定 / 按需转换）";}
    }
    if(!e.HasVoice||!e.HasContent)e.Error=(e.Error==""?"缺少 "+(e.HasVoice?"":"voice.onnx ")+(e.HasContent?"":"content.onnx"):e.Error);
    e.Fingerprint=e.Version+"|"+e.SampleRate+"|"+e.FeatureDim+"|"+e.F0+"|"+e.SpeakerCount;
    long imp=MetaLong014(meta,"importTime",0);if(imp<=0&&conf.libraryImportTimes014.ContainsKey(nm))imp=conf.libraryImportTimes014[nm];if(imp<=0)imp=e.ImportTime;
    e.ImportTime=imp;if(conf.libraryLastUsed014.ContainsKey(nm))e.LastUsedTime=conf.libraryLastUsed014[nm];
    libraryCache014[dir]=e;result.Add(e);
   }
  }catch(Exception ex){error="扫描模型库失败: "+ex.Message;}
  return result;
 }
 string DisplayName014(ModelEntry014 e){return conf.libraryCustomNames014.ContainsKey(e.Name)&&!string.IsNullOrWhiteSpace(conf.libraryCustomNames014[e.Name])?conf.libraryCustomNames014[e.Name]:e.Name;}
 bool IsFavorite014(string name){return conf.libraryFavorites014.Contains(name);}
 F cover014(ModelEntry014 e,double height=104){
  ImageBrush ib=null;
  if(conf.libraryCovers014.ContainsKey(e.Name)&&File.Exists(conf.libraryCovers014[e.Name])){
   try{var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=480;bmp.UriSource=new Uri(conf.libraryCovers014[e.Name]);bmp.EndInit();bmp.Freeze();ib=new ImageBrush(bmp){Stretch=Stretch.UniformToFill};}catch{}
  }
  var b=new Border{Height=height,CornerRadius=new CornerRadius(10),ClipToBounds=true,Background=ib??color("tint")};
  if(ib==null){var g=new LinearGradientBrush(Color.FromRgb(52,120,246),Color.FromRgb(92,57,118),35);b.Background=g;
   b.Child=pad(T(string.IsNullOrEmpty(DisplayName014(e))?"TF":DisplayName014(e).Substring(0,1).ToUpperInvariant(),36,"primary",true),0,20,0,0);}
  return b;
 }
 void LibrarySelect014(ModelEntry014 e){
  conf.librarySelected014=e.Name;conf.libraryLastUsed014[e.Name]=DateTime.UtcNow.Ticks;
  if(!conf.libraryRecent014.Remove(e.Name)){}conf.libraryRecent014.Insert(0,e.Name);while(conf.libraryRecent014.Count>30)conf.libraryRecent014.RemoveAt(conf.libraryRecent014.Count-1);
  conf.libraryDiagnostic014="";save();render();
 }
 void LibraryOpen014(ModelEntry014 e){try{Process.Start("explorer.exe","\""+e.Dir+"\"");}catch(Exception ex){error=ex.Message;render();}}
 void LibraryApplyRealtime014(ModelEntry014 e){if(e.Error!=""&&(!e.HasVoice||!e.HasContent)){error="模型不完整，不能应用到实时变声: "+e.Error;render();return;}selectSharedModel(e.Name);}
 void LibraryApplyOffline014(ModelEntry014 e){if(e.Error!=""&&(!e.HasVoice||!e.HasContent)){error="模型不完整，不能应用到离线推理: "+e.Error;render();return;}conf.modelDir=conf.ai.dir=e.Dir;conf.aiName=e.Name;tryBindModelIndex(e.Dir,conf.ai);save();go(7);}
 void LibraryFavorite014(ModelEntry014 e){if(IsFavorite014(e.Name))conf.libraryFavorites014.Remove(e.Name);else conf.libraryFavorites014.Add(e.Name);save();render();}
 void LibraryTagAdd014(ModelEntry014 e){string t=askName014("添加标签",string.Join(",",Tags014(e)));if(t==null)return;var tags=t.Split(new[]{',','，'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x!="").ToList();conf.libraryTags014[e.Name]=tags;save();render();}
 List<string> Tags014(ModelEntry014 e){return conf.libraryTags014.ContainsKey(e.Name)?conf.libraryTags014[e.Name]:new List<string>();}
 void LibraryRename014(ModelEntry014 e){string n=askName014("自定义显示名称",DisplayName014(e));if(n==null||n.Trim()=="")return;conf.libraryCustomNames014[e.Name]=n.Trim();save();render();}
 void LibraryCover014(ModelEntry014 e){var d=new Microsoft.Win32.OpenFileDialog{Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.webp"};if(d.ShowDialog()!=true)return;try{var test=new BitmapImage();test.BeginInit();test.UriSource=new Uri(d.FileName);test.CacheOption=BitmapCacheOption.OnLoad;test.EndInit();conf.libraryCovers014[e.Name]=d.FileName;save();render();}catch(Exception ex){error="封面加载失败: "+ex.Message;render();}}
 void LibraryExport014(ModelEntry014 e){
  var d=new Microsoft.Win32.SaveFileDialog{FileName=e.Name+".model-info.json",Filter="模型资料|*.json"};if(d.ShowDialog()!=true)return;
  var tags=Tags014(e);var data=string.Format("{{\"name\":\"{0}\",\"dir\":\"{1}\",\"version\":\"{2}\",\"sampleRate\":{3},\"featureDim\":{4},\"frameSamples\":{5},\"speakerId\":{6},\"speakerCount\":{7},\"f0\":\"{8}\",\"indexDim\":{9},\"indexStatus\":\"{10}\",\"sizeBytes\":{11},\"tags\":[{12}],\"error\":\"{13}\"}}",
   Esc014(e.Name),Esc014(e.Dir),Esc014(e.Version),e.SampleRate,e.FeatureDim,e.FrameSamples,e.SpeakerId,e.SpeakerCount,Esc014(e.F0),e.IndexDim,Esc014(e.IndexStatus),e.SizeBytes,string.Join(",",tags.Select(x=>"\""+Esc014(x)+"\"").ToArray()),Esc014(e.Error));
  File.WriteAllText(d.FileName,data,new UTF8Encoding(false));error="模型资料已导出: "+Path.GetFileName(d.FileName);render();
 }
 static string Esc014(string s){return (s??"").Replace("\\","\\\\").Replace("\"","\\\"");}
 void LibraryRemoveRecord014(ModelEntry014 e){if(!conf.libraryHidden014.Contains(e.Name))conf.libraryHidden014.Add(e.Name);conf.librarySelected014="";save();error="已从音色库移除管理记录（本地文件保留）";render();}
 void LibraryCategory014(ModelEntry014 e,string name,bool remove){
  name=(name??"").Trim();
  if(name.Length==0)return;
  if(new[]{"全部音色","我的收藏","最近使用","最近导入","异常模型"}.Contains(name)){
   error="该名称已用于内置分类";render();return;
  }
  List<string> members;
  if(!conf.libraryCategories014.TryGetValue(name,out members))conf.libraryCategories014[name]=members=new List<string>();
  if(e!=null){
   if(remove)members.Remove(e.Name);else if(!members.Contains(e.Name))members.Add(e.Name);
   error=DisplayName014(e)+(remove?" 已移出 ":" 已加入 ")+name;
  }
  save();render();
 }
 void LibraryPlayPreview014(){
  try{
   string p=Path.Combine(Path.GetTempPath(),"TimbreFacet-0.1.4-library-preview.wav");
   using(var w=new BinaryWriter(File.Create(p))){int sr=48000,n=sr/2;w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+n*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(sr);w.Write(sr*2);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(n*2);for(int i=0;i<n;i++)w.Write((short)(Math.Sin(2*Math.PI*440*i/sr)*8000*(1-i/(double)n)));}
   if(libraryPlayer014!=null){libraryPlayer014.Stop();libraryPlayer014.Dispose();}libraryPlayer014=new System.Media.SoundPlayer(p);libraryPlayer014.Play();error="正在试听内置合法测试音（440 Hz，0.5 秒，仅本机播放，不外发）";render();
  }catch(Exception ex){error="试听失败: "+ex.Message;render();}
 }
 void LibraryStopPreview014(){try{if(libraryPlayer014!=null)libraryPlayer014.Stop();}catch{}error="试听已停止";render();}
 F libraryDetail014(ModelEntry014 e){
  Func<string,string,F> kv=delegate(string k,string v){return row("118 *",T(k,13,"sub"),T(v,13,"ink"));};
  long sizeMB=e.SizeBytes/1048576;
  var sb=new StackPanel();
  sb.Children.Add(cover014(e,120));sb.Children.Add(gap(8));sb.Children.Add(T(DisplayName014(e),20,"ink",true));sb.Children.Add(T(e.Dir,11,"sub"));
  sb.Children.Add(gap(8));sb.Children.Add(kv("模型版本",e.Version));sb.Children.Add(kv("模型大小",sizeMB+" MB（"+e.SizeBytes+" 字节）"));
  sb.Children.Add(kv("sampleRate",e.SampleRate>0?e.SampleRate+" Hz":"未知"));sb.Children.Add(kv("featureDim",e.FeatureDim>0?e.FeatureDim.ToString():"未知"));
  sb.Children.Add(kv("frameSamples",e.FrameSamples>0?e.FrameSamples.ToString():"未知"));sb.Children.Add(kv("speakerId / Count",e.SpeakerId+" / "+e.SpeakerCount));
  sb.Children.Add(kv("speakerInfo",e.SpeakerCount>1?"多说话人 · 可在实时/推理页选择":"单说话人"));
  sb.Children.Add(kv("F0",e.F0));sb.Children.Add(kv("索引维度",e.IndexDim>0?e.IndexDim.ToString():"未知"));sb.Children.Add(kv("索引状态",e.IndexStatus));
  sb.Children.Add(kv("导入时间",e.ImportTime>0?new DateTime(e.ImportTime).ToString("yyyy-MM-dd HH:mm"):"未知"));
  sb.Children.Add(kv("最近使用",e.LastUsedTime>0?new DateTime(e.LastUsedTime).ToString("yyyy-MM-dd HH:mm"):"从未"));sb.Children.Add(kv("错误/诊断",e.Error==""?"完整（无已知异常）":e.Error));
  if(e.SpeakerCount>1){sb.Children.Add(line());sb.Children.Add(T("说话人列表（选择即绑定对应索引）",13,"sub"));for(int i=0;i<e.SpeakerCount;i++){int id=i;var b=btn("Speaker "+i+(conf.ai.speakerId==i?"  ✓":""),delegate{if(e.Error!=""&&(!e.HasVoice||!e.HasContent)){error="模型不完整";return;}conf.ai.dir=e.Dir;conf.modelDir=e.Dir;conf.aiName=e.Name;conf.ai.speakerId=id;tryBindModelIndex(e.Dir,conf.ai);syncMix();save();render();},conf.ai.speakerId==i?"selected":"");sb.Children.Add(b);}}
  sb.Children.Add(line());sb.Children.Add(T("标签: "+(Tags014(e).Count==0?"无":string.Join("、",Tags014(e))),12,"sub"));
  sb.Children.Add(new WrapPanel{Children={btn("试听",LibraryPlayPreview014),btn("停止试听",LibraryStopPreview014),btn("编辑标签",delegate{LibraryTagAdd014(e);}),btn("应用实时",delegate{LibraryApplyRealtime014(e);},"accent"),btn("应用离线",delegate{LibraryApplyOffline014(e);},"accent"),btn("模型诊断",delegate{
    var dup=ScanLibrary014(false).Where(x=>x.Fingerprint==e.Fingerprint&&x.Name!=e.Name).Select(x=>x.Name).ToList();
    conf.libraryDiagnostic014="模型: "+e.Name+"\n版本/采样率/维度/F0: "+e.Version+" / "+e.SampleRate+" / "+e.FeatureDim+" / "+e.F0+"\n索引: "+e.IndexStatus+"\n音量文件: "+(e.HasVoice?"OK":"缺失")+" / content: "+(e.HasContent?"OK":"缺失")+"\n重复模型: "+(dup.Count==0?"无":string.Join(",",dup.ToArray()))+"\n错误: "+(e.Error==""?"无":e.Error);save();render();
   }),btn("自定义名称",delegate{LibraryRename014(e);}),btn("选择封面",delegate{LibraryCover014(e);}),btn("收藏",delegate{LibraryFavorite014(e);}),btn("打开目录",delegate{LibraryOpen014(e);}),btn("导出资料",delegate{LibraryExport014(e);}),btn("从库移除",delegate{LibraryRemoveRecord014(e);}),btn("物理删除",delegate{LibraryDeletePhysical014(e);},"danger")}});
  if(conf.libraryCategories014.Count>0){
   string[] choices=conf.libraryCategories014.Keys.OrderBy(n=>n).ToArray();
   string chosen=choices.Contains(conf.librarySection014)?conf.librarySection014:choices[0];
   var assign=combo(choices,chosen,s=>chosen=s);
   System.Windows.Automation.AutomationProperties.SetName(assign,"音色分类");
   sb.Children.Add(gap(6));sb.Children.Add(assign);
   sb.Children.Add(new WrapPanel{Children={btn("加入分类",()=>LibraryCategory014(e,chosen,false)),btn("移出分类",()=>LibraryCategory014(e,chosen,true))}});
  }
  if(conf.libraryDiagnostic014!=""){sb.Children.Add(gap(6));sb.Children.Add(box(wrapNote(conf.libraryDiagnostic014),"field",9));}
  return box(new ScrollViewer{Content=sb,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}, "card",12);
 }
 F libraryPage014(){
  var all=ScanLibrary014(false).Where(x=>!conf.libraryHidden014.Contains(x.Name)).ToList();
  string section=conf.librarySection014;
  if(section=="我的收藏")all=all.Where(x=>IsFavorite014(x.Name)).ToList();
  else if(section=="最近使用")all=all.OrderByDescending(x=>x.LastUsedTime).Where(x=>x.LastUsedTime>0).ToList();
  else if(section=="最近导入")all=all.OrderByDescending(x=>x.ImportTime).ToList();
  else if(section=="异常模型")all=all.Where(x=>x.Error!="").ToList();
  else if(section!="全部音色"&&section!="")all=all.Where(x=>conf.libraryCategories014.ContainsKey(section)&&conf.libraryCategories014[section].Contains(x.Name)).ToList();
  string q=(conf.librarySearch014??"").Trim();
  if(q!="")all=all.Where(x=>DisplayName014(x).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||x.Name.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||x.Dir.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||Tags014(x).Any(t=>t.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
  if(conf.libraryFilter014=="有索引")all=all.Where(x=>x.HasIndex).ToList();else if(conf.libraryFilter014=="无索引")all=all.Where(x=>!x.HasIndex).ToList();else if(conf.libraryFilter014=="异常")all=all.Where(x=>x.Error!="").ToList();
  if(section=="最近使用"||conf.librarySort014=="最近使用")all=all.OrderByDescending(x=>x.LastUsedTime).ToList();else if(section=="最近导入")all=all.OrderByDescending(x=>x.ImportTime).ToList();else if(conf.librarySort014=="名称")all=all.OrderBy(x=>DisplayName014(x)).ToList();else if(conf.librarySort014=="大小")all=all.OrderByDescending(x=>x.SizeBytes).ToList();else if(conf.librarySort014=="导入时间")all=all.OrderByDescending(x=>x.ImportTime).ToList();
  var selected=all.FirstOrDefault(x=>x.Name==conf.librarySelected014)??all.FirstOrDefault();
  var searchBox=new TextBox{Text=conf.librarySearch014,Height=34,FontSize=14,ToolTip="按名称、标签、路径搜索"};
  searchBox.Tag="persistent-draft014";System.Windows.Automation.AutomationProperties.SetName(searchBox,"搜索音色");
  searchBox.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){conf.librarySearch014=searchBox.Text;save();render();e.Handled=true;}};
  var sortCombo=combo(new[]{"名称","最近使用","导入时间","大小"},conf.librarySort014,s=>{conf.librarySort014=s;save();render();});
  var filterCombo=combo(new[]{"全部","有索引","无索引","异常"},conf.libraryFilter014,s=>{conf.libraryFilter014=s;save();render();});
  var viewButton=btn(conf.libraryView014=="card"?"切换列表视图":"切换卡片视图",delegate{conf.libraryView014=conf.libraryView014=="card"?"list":"card";save();render();});
  F top=box(stack(title("音色库"),gap(8),row("1.6* 8 Auto 8 * 8 * 8 Auto 8 Auto 8 Auto",searchBox,null,btn("搜索",delegate{conf.librarySearch014=searchBox.Text;save();render();}),null,sortCombo,null,filterCombo,null,viewButton,null,btn("创建分类",delegate{string n=askName014(selected==null?"新建分类":"新建分类并加入当前音色","我的分类");if(n!=null)LibraryCategory014(selected,n,false);}),null,btn("刷新",delegate{ScanLibrary014(true);error="模型库已扫描/刷新";render();},"accent")),
    gap(6),row("* 8 * 8 * 8 * 8 * 8 *",btn("导入模型目录",chooseModel),null,btn("导入 .pth",modelImportBusy?(Action)null:(Action)importPthModel,"accent"),null,btn("导入 .index",modelImportBusy?(Action)null:(Action)importIndexModel),null,btn("TTS",()=>workbench("TTS")),null,btn("人声分离",()=>workbench("人声分离")),null,btn("模型工具",()=>workbench("模型处理"))),
    gap(5),wrapNote(string.IsNullOrEmpty(modelImportStatus)?"导入流程：文件检查 → 兼容性检查 → 转换 → 索引匹配 → 验证 → 完成。支持拖入/选择模型目录、.pth、ONNX 组合与索引；当前导入日志见提示。":modelImportStatus)),"card",12);
  var side=new StackPanel();
  var sections=new List<string>{"全部音色","我的收藏","最近使用","最近导入"};sections.AddRange(conf.libraryCategories014.Keys.OrderBy(x=>x));sections.Add("异常模型");
  foreach(string s in sections){string sec=s;var b=btn(sec+(sec==section?"  ✓":""),delegate{conf.librarySection014=sec;save();render();},sec==section?"selected":"plain");b.HorizontalContentAlignment=H.Left;side.Children.Add(b);}
  var mid=new StackPanel();
  if(all.Count==0)mid.Children.Add(box(wrapNote(all.Count==0?"当前筛选/分类下没有模型。点击「刷新」或导入兼容模型目录；需要先有 voice.onnx + content.onnx。":"没有匹配项。"),"field",16));
  if(conf.libraryView014=="list"){
   foreach(var e in all){var entry=e;var b=btn(row("* 90 90 80",stack(T(DisplayName014(entry),15,"ink",true),T(entry.Version+" · "+entry.SampleRate+" Hz · "+entry.F0,12,"sub")),T(entry.Speakers,12,"sub"),T(entry.IndexStatus,12,"sub"),T(entry.Error==""?"正常":"异常",12,entry.Error==""?"ok":"bad")),delegate{LibrarySelect014(entry);},entry.Name==conf.librarySelected014?"selected":"plain");b.HorizontalContentAlignment=H.Stretch;mid.Children.Add(pad(b,0,0,0,5));}
  }else{
   var wrap=new WrapPanel();foreach(var e in all){var entry=e;var card=new StackPanel();card.Children.Add(cover014(entry));card.Children.Add(gap(6));card.Children.Add(T(DisplayName014(entry),16,"ink",true));card.Children.Add(T(entry.Version+" · "+entry.SampleRate+" Hz · "+entry.F0,12,"sub"));card.Children.Add(T(entry.Speakers+" · "+(entry.HasIndex?"有索引":"无索引")+" · "+(entry.Error==""?"正常":"异常"),12,entry.Error==""?"sub":"bad"));if(Tags014(entry).Count>0)card.Children.Add(T("🏷 "+string.Join(" ",Tags014(entry)),12,"sub"));if(entry.Name==conf.librarySelected014&&Directory.Exists(modelDir)&&Path.GetFullPath(modelDir).TrimEnd('\\').Equals(Path.GetFullPath(entry.Dir).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))card.Children.Add(T("● 当前启用",12,"ok",true));
    var b=btn(card,delegate{LibrarySelect014(entry);},entry.Name==conf.librarySelected014?"selected":"plain");b.Width=235;b.Margin=new Thickness(0,0,9,9);b.HorizontalContentAlignment=H.Stretch;b.Padding=new Thickness(10);wrap.Children.Add(b);}
   mid.Children.Add(wrap);
  }
  F detail=selected==null?box(wrapNote("选择模型查看详细信息、试听与诊断。"),"card",14):libraryDetail014(selected);
  var body=row("170 10 * 10 320",box(new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"card",8),null,new ScrollViewer{Content=mid,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},null,detail);
  return stack(top,gap(10),body);
 }
}
