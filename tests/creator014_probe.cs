using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
class CreatorProbe014 {
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static object Call(object w,string n,params object[] a){return w.GetType().GetMethod(n,flags).Invoke(w,a);}
 static object Get(object w,string n){return w.GetType().GetField(n,flags).GetValue(w);}
 static void Set(object w,string n,object v){w.GetType().GetField(n,flags).SetValue(w,v);}
 static IEnumerable<DependencyObject> Walk(DependencyObject d){yield return d;foreach(var c in LogicalTreeHelper.GetChildren(d))if(c is DependencyObject)foreach(var n in Walk((DependencyObject)c))yield return n;}
 static string AutoName(DependencyObject d){return AutomationProperties.GetName(d)??"";}
 static void Pump(){var f=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>f.Continue=false));Dispatcher.PushFrame(f);}
 static void PumpFor(int ms){var end=DateTime.UtcNow.AddMilliseconds(ms);while(DateTime.UtcNow<end){Pump();Thread.Sleep(15);}}
 static void Check(bool c,string s){if(!c)throw new Exception(s);Console.WriteLine("PASS "+s);}
 static void Shot(Window w,string p){w.UpdateLayout();var r=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);r.Render(w);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(r));using(var f=File.Create(p))e.Save(f);}
 static void WriteSine(string path,int rate,double seconds,double freq,short amp){
  int n=(int)(rate*seconds);using(var bw=new BinaryWriter(File.Create(path))){bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));bw.Write(36+n*2);bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));bw.Write(16);bw.Write((short)1);bw.Write((short)1);bw.Write(rate);bw.Write(rate*2);bw.Write((short)2);bw.Write((short)16);bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));bw.Write(n*2);for(int i=0;i<n;i++)bw.Write((short)(Math.Sin(2*Math.PI*freq*i/rate)*amp));}
 }
 static object WaitField(object w,string field,bool value,int timeoutMs){var end=DateTime.UtcNow.AddMilliseconds(timeoutMs);while(DateTime.UtcNow<end){Pump();if((bool)Get(w,field)==value)return true;Thread.Sleep(20);}return false;}
 [STAThread] static int Main(){
  string tmp=Path.Combine(Path.GetTempPath(),"tf_alpha6_"+Guid.NewGuid().ToString("N"));
  try{
   try{Console.OutputEncoding=new System.Text.UTF8Encoding(false);}catch{}
   Directory.CreateDirectory(tmp);string wav=Path.Combine(tmp,"player-test-440.wav");WriteSine(wav,48000,1.4,440,12000);string wav2=Path.Combine(tmp,"player-test-660.wav");WriteSine(wav2,48000,1.1,660,10000);
   var app=new Application();SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   var asm=Assembly.LoadFrom("TimbreFacet.exe");var t=asm.GetType("MainWindow");
   string dir=Environment.GetEnvironmentVariable("TF_EVIDENCE014");if(string.IsNullOrWhiteSpace(dir))dir=Path.GetFullPath("../../docs/alpha6/screenshots");Directory.CreateDirectory(dir);
   t.GetField("home",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,Path.Combine(tmp,"profile/0.1.4/Guest"));
   var w=(Window)Activator.CreateInstance(t,true);app.MainWindow=w;w.Width=1520;w.Height=1000;w.Show();Pump();
   var conf=Get(w,"conf");Set(conf,"animations014",false);Set(conf,"navigation014",0);Set(conf,"inspector014",false);Call(w,"render");Pump();

   // 1. Inference page: real controls, dual track, independent parameters, batch queue.
   Call(w,"go",7);Pump();w.UpdateLayout();Pump();
   var tree=Walk(w).ToArray();
   var playerType=asm.GetType("AudioPlayer014");
   var load=playerType.GetMethod("LoadFile",flags);var play=playerType.GetMethod("Play",flags);var pause=playerType.GetMethod("Pause",flags);var stop=playerType.GetMethod("Stop",flags);var selectSlot=playerType.GetMethod("SelectSlot",flags);
   var inferPlayers=tree.Where(d=>playerType.IsInstanceOfType(d)).ToList();
   Check(inferPlayers.Count>=2,"inference page has two native AudioPlayer014 tracks ("+inferPlayers.Count+")");
   foreach(string label in new[]{"开始推理","取消当前推理","开始批量","添加多个音频","添加目录音频","重试失败/取消项","全部取消","保存预设","删除预设","Harvest","CREPE","RMVPE","FCPE","PM","YIN"})Check(tree.OfType<Button>().Any(b=>Convert.ToString(b.Content)==label),"inference control present: "+label);
   foreach(string name in new[]{"批量输出目录","批量命名规则"})Check(tree.OfType<TextBox>().Any(x=>AutoName(x)==name),"inference batch field present: "+name);
   Check(tree.OfType<Button>().Any(b=>Convert.ToString(b.Content).Contains("独立离线副本")),"inference default independent parameter mode visible");
   Check((bool)Get(conf,"inferShareParams014")==false,"inference independent mode is the default");
   Check(asm.GetType("WavInfo014")!=null&&load!=null,"native player types and load API exist");
   load.Invoke(inferPlayers[0],new object[]{wav,0});PumpFor(500);
   Shot(w,Path.Combine(dir,"inference.png"));
   Set(conf,"inferBatchOut014",Path.Combine(tmp,"batch-out"));Directory.CreateDirectory(Path.Combine(tmp,"batch-out"));Set(conf,"inferNameRule014","{name}_rvc");
   Call(w,"AddInferBatchFiles014",new object[]{new string[]{wav}});Pump();
   var batch=(IList)Get(w,"inferBatchItems014");Check(batch.Count==1,"batch queue accepts real audio file");
   object bitem=batch[0];Check((string)Get(bitem,"status")=="等待","batch item starts in waiting state");
   Check(((string)Get(bitem,"output")).EndsWith("player-test-440_rvc.wav"),"batch output naming rule computes real output path: "+Get(bitem,"output"));
   Call(w,"ClearInferBatch014");Pump();
   var pitchSlider=Walk(w).OfType<Slider>().FirstOrDefault(s=>AutoName(s).Contains("音高偏移"));
   Check(pitchSlider!=null,"inference pitch slider exists");
   var ai=Get(conf,"ai");float aiPitchBefore=(float)Get(ai,"pitch");double oldVal=pitchSlider.Value;pitchSlider.Value=Math.Min(pitchSlider.Maximum,oldVal+1);Pump();
   var inferMix=Get(conf,"inferMix014");Check(inferMix!=null,"inference independent Mix copy created");
   Check(Math.Abs((float)Get(ai,"pitch")-aiPitchBefore)<0.0001,"independent inference edit does not change conf.ai");
   Check(Math.Abs((float)Get(inferMix,"pitch")-((float)oldVal+1))<0.01,"independent inference edit writes conf.inferMix014");
   pitchSlider.Value=oldVal;Pump();
   // Optional real engine checks when a complete local model is present (not shipped; used for QA only).
   string fullModel="";var modelNames=(IEnumerable)Call(w,"sharedModelNames");foreach(var mn in modelNames){fullModel=Convert.ToString(mn);break;}
   if(fullModel!=""){
    Call(w,"selectSharedModel",fullModel);Pump();Set(conf,"inferInput",wav);string singleOut=Path.Combine(tmp,"native-single.wav");Set(conf,"inferOutput",singleOut);Call(w,"render");Pump();
    var runBtn=Walk(w).OfType<Button>().First(b=>Convert.ToString(b.Content)=="开始推理");runBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
    bool sawInferenceRunning=false;foreach(var tk in (IList)Get(w,"taskItems014")){if((string)Get(tk,"type")=="推理"&&(string)Get(tk,"status")=="运行")sawInferenceRunning=true;}
    bool inferIdle=(bool)WaitField(w,"inferenceBusy",false,240000);Pump();
    Check(inferIdle&&sawInferenceRunning,"real native inference task ran through unified task manager with model "+fullModel);
    Check(File.Exists(singleOut),"native single inference produced WAV: "+singleOut);
    var nt=asm.GetType("WavInfo014");var ni=nt.GetMethod("Load",BindingFlags.Static|BindingFlags.Public).Invoke(null,new object[]{singleOut});double npeak=(double)nt.GetProperty("PeakAbs",flags).GetValue(ni,null);double ndur=(double)nt.GetField("duration",flags).GetValue(ni);
    Check(npeak>0.0005&&ndur>0.5,"native single inference output is non-silent real audio: "+ndur.ToString("0.00")+" s peak "+npeak.ToString("0.0000"));
    Console.WriteLine("PASS optional native offline inference verified with local QA model "+fullModel);
    // Single inference cancellation: cancel immediately and verify event/task state.
    string cancelSingleOut=Path.Combine(tmp,"native-single-cancel.wav");Set(conf,"inferInput",wav);Set(conf,"inferOutput",cancelSingleOut);Call(w,"render");Pump();
    var runBtn2=Walk(w).OfType<Button>().First(b=>Convert.ToString(b.Content)=="开始推理");runBtn2.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();Call(w,"CancelInference014");Pump();
    bool singleCancelIdle=(bool)WaitField(w,"inferenceBusy",false,90000);Pump();bool singleCancelTask=false;foreach(var tk in (IList)Get(w,"taskItems014")){if((string)Get(tk,"type")=="推理"&&(string)Get(tk,"status")=="已取消")singleCancelTask=true;}
    Check(singleCancelIdle&&singleCancelTask&&Convert.ToString(Get(w,"inferenceStatus"))=="已取消","real single inference cancellation records 已取消 and releases busy state: "+Get(w,"inferenceStatus"));
    Console.WriteLine("PASS optional native single inference cancel verified");
    string batchOut=Path.Combine(tmp,"native-batch");Directory.CreateDirectory(batchOut);Set(conf,"inferBatchOut014",batchOut);Set(conf,"inferNameRule014","{name}_rvc");
    Call(w,"AddInferBatchFiles014",new object[]{new string[]{wav}});Pump();Call(w,"StartInferenceBatch014");Pump();
    bool bIdle=(bool)WaitField(w,"inferenceBusy",false,300000);Pump();
    var bItems=(IList)Get(w,"inferBatchItems014");Check(bIdle&&bItems.Count==1&&(string)Get(bItems[0],"status")=="成功","real native batch queue completed item successfully: "+Get(bItems[0],"error"));
    string bOut=Convert.ToString(Get(bItems[0],"output"));Check(File.Exists(bOut),"batch inference wrote real WAV: "+bOut);
    var bi=nt.GetMethod("Load",BindingFlags.Static|BindingFlags.Public).Invoke(null,new object[]{bOut});Check((double)nt.GetProperty("PeakAbs",flags).GetValue(bi,null)>0.0005,"batch inference output is non-silent");
    Console.WriteLine("PASS optional native batch inference verified elapsed_ms="+Get(bItems[0],"elapsedMs"));
    Call(w,"ClearInferBatch014");Pump();
    // Batch cancellation: cancel an in-flight real native job and verify task/item states.
    string cancelDir=Path.Combine(tmp,"native-batch-cancel");Directory.CreateDirectory(cancelDir);string wa=Path.Combine(tmp,"cancel-a.wav"),wb=Path.Combine(tmp,"cancel-b.wav");File.Copy(wav,wa,true);File.Copy(wav,wb,true);Set(conf,"inferBatchOut014",cancelDir);
    Call(w,"AddInferBatchFiles014",new object[]{new string[]{wa,wb}});Pump();Call(w,"StartInferenceBatch014");Pump();Call(w,"CancelInferBatch014");Pump();
    bool cancelIdle=(bool)WaitField(w,"inferenceBusy",false,90000);Pump();
    var cancelItems=(IList)Get(w,"inferBatchItems014");bool allCancelled=cancelItems.Count==2;foreach(var ci in cancelItems){if((string)Get(ci,"status")!="已取消")allCancelled=false;}
    bool cancelTaskSeen=false;foreach(var tk in (IList)Get(w,"taskItems014")){if((string)Get(tk,"type")=="推理"&&(string)Get(tk,"status")=="已取消")cancelTaskSeen=true;}
    Check(cancelIdle&&allCancelled&&cancelTaskSeen,"real batch cancellation marks task/items 已取消 and releases busy state");
    Console.WriteLine("PASS optional native batch cancel verified");
    Call(w,"ClearInferBatch014");Pump();
   }

   // 2. Separation page: five real model labels, three tracks, export/dataset-copy controls.
   Call(w,"go",10);Pump();w.UpdateLayout();Pump();tree=Walk(w).ToArray();
   var sepPlayers=tree.Where(d=>playerType.IsInstanceOfType(d)).ToList();Check(sepPlayers.Count>=3,"separation page has three native AudioPlayer014 tracks ("+sepPlayers.Count+")");
   load.Invoke(sepPlayers[0],new object[]{wav,0});PumpFor(500);
   var modelCombo=tree.OfType<ComboBox>().FirstOrDefault(c=>AutoName(c)=="分离模型");Check(modelCombo!=null,"separation model combo exists");
   var modelLabels=modelCombo.Items.Cast<object>().Select(Convert.ToString).ToList();
   foreach(string ml in new[]{"去伴奏","去混响","去混响（激进）","去伴奏（激进）","提主旋律"})Check(modelLabels.Contains(ml),"separation real model label: "+ml);
   foreach(string label in new[]{"开始分离","取消分离","分轨导出主轨","分轨导出辅轨","全部导出","送入音频变声","复制到训练数据集副本"})Check(tree.OfType<Button>().Any(b=>Convert.ToString(b.Content)==label),"separation control present: "+label);
   Check(tree.OfType<CheckBox>().Count(c=>Convert.ToString(c.Content)=="静音")>=3&&tree.OfType<CheckBox>().Count(c=>Convert.ToString(c.Content)=="独奏")>=3,"separation three-track mute/solo controls present");
   if(Environment.GetEnvironmentVariable("TF_ALPHA6_FULL")=="1"){
    string speechForSep=Path.Combine(tmp,"sep-speech.wav");object[] voiceArgs=new object[]{null};var vlist=(IList)Call(w,"EnumerateSpeechVoices014",voiceArgs);object v0=null;foreach(var vv in vlist){if(Convert.ToString(Get(vv,"lang")).StartsWith("zh",StringComparison.OrdinalIgnoreCase)){v0=vv;break;}}if(v0==null&&vlist.Count>0)v0=vlist[0];
    string vkey=Convert.ToString(Get(v0,"key"));Call(w,"RunSpeechWorker014","你好，这是一段用于人声分离测试的真实语音。",vkey,0,0,90,speechForSep,default(CancellationToken));Check(File.Exists(speechForSep),"real SAPI speech generated as separation input");
    Set(conf,"sepInput014",speechForSep);Set(conf,"sepBatch014","");string sepOut=Path.Combine(tmp,"sep-out");Set(conf,"sepOutput014",sepOut);Set(conf,"sepModel014","去伴奏");Set(conf,"sepFormat014","wav");Set(conf,"sepDtype014","auto");
    var sepStart=Walk(w).OfType<Button>().First(b=>Convert.ToString(b.Content)=="开始分离");sepStart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();Call(w,"CancelSeparation014");Pump();
    bool sepCancelIdle=(bool)WaitField(w,"sepBusy014",false,60000);Pump();bool sepCancelTask=false;foreach(var tk in (IList)Get(w,"taskItems014")){if((string)Get(tk,"type")=="人声分离"&&(string)Get(tk,"status")=="已取消")sepCancelTask=true;}
    Check(sepCancelIdle&&sepCancelTask&&Convert.ToString(Get(w,"sepStatusMessage014")).Contains("已取消"),"real separation cancellation terminates Python/Job and records 已取消: "+Get(w,"sepStatusMessage014"));
    Console.WriteLine("PASS optional separation cancel verified");
    sepStart=Walk(w).OfType<Button>().First(b=>Convert.ToString(b.Content)=="开始分离");sepStart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
    bool sepSawRunning=false;foreach(var tk in (IList)Get(w,"taskItems014")){if((string)Get(tk,"type")=="人声分离"&&(string)Get(tk,"status")=="运行")sepSawRunning=true;}
    bool sepIdle=(bool)WaitField(w,"sepBusy014",false,420000);Pump();
    var sepPairs=(IList)Get(w,"sepPairs014");Check(sepIdle&&sepSawRunning&&sepPairs.Count>=1,"real pymss separation task completed through unified task manager: "+Get(w,"sepStatusMessage014"));
    object spair=sepPairs[0];string sprimary=Convert.ToString(Get(spair,"primary"));string ssecondary=Convert.ToString(Get(spair,"secondary"));Check(File.Exists(sprimary)&&File.Exists(ssecondary),"real separated primary/secondary WAV files exist");
    var st=asm.GetType("WavInfo014");var si=st.GetMethod("Load",BindingFlags.Static|BindingFlags.Public).Invoke(null,new object[]{sprimary});Check((double)st.GetProperty("PeakAbs",flags).GetValue(si,null)>0.0001,"real separated primary stem is non-silent");
    Console.WriteLine("PASS optional real human-voice separation (去伴奏) verified: "+Path.GetFileName(sprimary)+" / "+Path.GetFileName(ssecondary));
   }
   PumpFor(700);w.UpdateLayout();Pump();
   Shot(w,Path.Combine(dir,"separate.png"));

   // 3. TTS page: real SAPI voices, text controls, player, workflow controls.
   Call(w,"go",9);Pump();w.UpdateLayout();Pump();tree=Walk(w).ToArray();
   var voiceList=tree.OfType<ListBox>().FirstOrDefault(x=>AutoName(x)=="TTS 语音列表");Check(voiceList!=null&&voiceList.Items.Count>0,"TTS installed voice list populated ("+(voiceList==null?0:voiceList.Items.Count)+")");
   var ttsText=tree.OfType<TextBox>().FirstOrDefault(x=>AutoName(x)=="TTS 合成文本");Check(ttsText!=null&&ttsText.AcceptsReturn,"TTS multi-line text editor present");
   var ttsOut=tree.OfType<TextBox>().FirstOrDefault(x=>AutoName(x)=="TTS 输出文件");Check(ttsOut!=null,"TTS output path field present");
   var ttsPlayers=tree.Where(d=>playerType.IsInstanceOfType(d)).ToList();Check(ttsPlayers.Count>=1,"TTS page has native result player");
   foreach(string label in new[]{"生成 WAV","取消生成","导入 TXT","清空","导出结果","送入音频变声","SAPI 合成 → RVC 推理"})Check(tree.OfType<Button>().Any(b=>Convert.ToString(b.Content)==label),"TTS control present: "+label);
   Check(tree.OfType<ComboBox>().Any(c=>AutoName(c)=="TTS 分段模式"),"TTS segmentation mode present");
   Check(tree.OfType<ComboBox>().Any(c=>AutoName(c)=="TTS RVC 模型"),"TTS optional RVC workflow model selector present");
   ttsText.Text="你好，这是一次本机语音合成测试。";ttsOut.Text=Path.Combine(tmp,"tts-smoke.wav");((TextBox)ttsOut).Text=ttsOut.Text;Pump();w.UpdateLayout();Pump();
   Shot(w,Path.Combine(dir,"tts.png"));

   // 4. Real MediaPlayer WAV playback / pause / stop using the page's native player control.
   var playerObj=Get(w,"ttsPlayer014");if(playerObj==null)playerObj=ttsPlayers[0];
   load.Invoke(playerObj,new object[]{wav,0});PumpFor(900);
   double duration=((TimeSpan)playerType.GetProperty("Duration",flags).GetValue(playerObj,null)).TotalSeconds;
   Check(duration>1.0&&duration<2.0,"native player opens real WAV duration "+duration.ToString("0.00")+" s");
   play.Invoke(playerObj,null);PumpFor(600);
   bool isPlaying=(bool)playerType.GetProperty("IsPlaying",flags).GetValue(playerObj,null);double pos1=((TimeSpan)playerType.GetProperty("Position",flags).GetValue(playerObj,null)).TotalMilliseconds;
   string pstatus="";try{pstatus=(string)Get(playerObj,"statusText").GetType().GetProperty("Text").GetValue(Get(playerObj,"statusText"),null);}catch{}
   Check(isPlaying&&pos1>80,"MediaPlayer real playback advances: "+pos1.ToString("0")+" ms ("+pstatus+")");
   pause.Invoke(playerObj,null);PumpFor(200);double posPause=((TimeSpan)playerType.GetProperty("Position",flags).GetValue(playerObj,null)).TotalMilliseconds;PumpFor(350);double posAfter=((TimeSpan)playerType.GetProperty("Position",flags).GetValue(playerObj,null)).TotalMilliseconds;
   Check(!(bool)playerType.GetProperty("IsPlaying",flags).GetValue(playerObj,null),"player reports paused");
   Check(Math.Abs(posAfter-posPause)<70,"pause keeps real position stable: "+posPause.ToString("0")+" -> "+posAfter.ToString("0")+" ms");
   stop.Invoke(playerObj,null);PumpFor(150);double posStop=((TimeSpan)playerType.GetProperty("Position",flags).GetValue(playerObj,null)).TotalMilliseconds;Check(posStop<80,"stop resets position: "+posStop.ToString("0")+" ms");
   Console.WriteLine("PASS native MediaPlayer WAV play/pause/stop verified");
   load.Invoke(playerObj,new object[]{wav2,1});PumpFor(500);Check(((string)playerType.GetProperty("FileB",flags).GetValue(playerObj,null)).EndsWith("player-test-660.wav"),"A/B player stores second real file in B slot");
   selectSlot.Invoke(playerObj,new object[]{1});PumpFor(200);Check((int)playerType.GetProperty("ActiveSlot",flags).GetValue(playerObj,null)==1&&((string)playerType.GetProperty("FilePath",flags).GetValue(playerObj,null)).EndsWith("player-test-660.wav"),"A/B switch selects B slot");
   selectSlot.Invoke(playerObj,new object[]{0});PumpFor(200);Check((int)playerType.GetProperty("ActiveSlot",flags).GetValue(playerObj,null)==0,"A/B switch returns to A slot");
   playerType.GetMethod("ApplySelection",flags).Invoke(playerObj,new object[]{0.20,0.60,false});Check((bool)playerType.GetProperty("HasSelection",flags).GetValue(playerObj,null)&&Math.Abs((double)playerType.GetProperty("SelectionStartSeconds",flags).GetValue(playerObj,null)-0.20)<0.001,"player range selection stores real seconds");playerType.GetMethod("ClearSelection",flags).Invoke(playerObj,null);Check(!(bool)playerType.GetProperty("HasSelection",flags).GetValue(playerObj,null),"player range selection clears");

   // 5. Real SAPI synthesis for each installed voice (Chinese and English on this machine), verify non-silent PCM.
   voiceList=(ListBox)Walk(w).OfType<ListBox>().First(x=>AutoName(x)=="TTS 语音列表");ttsText=(TextBox)Walk(w).OfType<TextBox>().First(x=>AutoName(x)=="TTS 合成文本");ttsOut=(TextBox)Walk(w).OfType<TextBox>().First(x=>AutoName(x)=="TTS 输出文件");
   var genBtn=Walk(w).OfType<Button>().First(b=>Convert.ToString(b.Content)=="生成 WAV");
   bool anyTts=false,allTtsOk=true;int voiceCount=voiceList.Items.Count;
   for(int i=0;i<voiceCount;i++){
    try{
    voiceList.SelectedIndex=i;Pump();object vi=voiceList.Items[i];string key=Convert.ToString(Get(vi,"key"));string lang=Convert.ToString(Get(vi,"lang"));bool zh=(lang??"").StartsWith("zh",StringComparison.OrdinalIgnoreCase);bool en=(lang??"").StartsWith("en",StringComparison.OrdinalIgnoreCase);if(!zh&&!en)continue;
    string outWav=Path.Combine(tmp,"tts-"+(zh?"zh":"en")+"-"+i+".wav");ttsText.Text=zh?"你好，这是一次本机语音合成测试。":"Hello, this is a real local SAPI synthesis test.";ttsOut.Text=outWav;Pump();genBtn=(Button)Walk(w).OfType<Button>().First(b=>Convert.ToString(b.Content)=="生成 WAV");
    genBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
    bool sawRunning=false;var tasks=(IList)Get(w,"taskItems014");
    foreach(var tk in tasks){if((string)Get(tk,"type")=="TTS"&&(string)Get(tk,"status")=="运行")sawRunning=true;}
    bool idle=(bool)WaitField(w,"ttsBusy014",false,90000);Pump();anyTts=true;
    string statusMsg=Convert.ToString(Get(w,"ttsStatusMessage014"));
    if(idle&&File.Exists(outWav)){
     var wavType=asm.GetType("WavInfo014");var wi=wavType.GetMethod("Load",BindingFlags.Static|BindingFlags.Public).Invoke(null,new object[]{outWav});double peak=(double)wavType.GetProperty("PeakAbs",flags).GetValue(wi,null);double dur=(double)wavType.GetField("duration",flags).GetValue(wi);
     if(peak>0.0005&&dur>0.1){Console.WriteLine("PASS SAPI "+(zh?"Chinese":"English")+" ("+key+") generated non-silent WAV: "+dur.ToString("0.00")+" s, peak "+peak.ToString("0.0000")+", taskRunningSeen="+sawRunning);}
     else{allTtsOk=false;Console.WriteLine("TTS_FAIL "+(zh?"Chinese":"English")+" ("+key+"): peak="+peak+" duration="+dur+" status="+statusMsg);}
    }else{allTtsOk=false;Console.WriteLine("TTS_FAIL "+(zh?"Chinese":"English")+" ("+key+"): "+statusMsg);}
    }catch(Exception vex){allTtsOk=false;Console.WriteLine("TTS_FAIL voiceIndex="+i+" exception="+vex);}
   }
   Check(anyTts&&allTtsOk,"all installed Chinese/English SAPI voices synthesized non-silent WAV");
   PumpFor(700);w.UpdateLayout();Pump();Shot(w,Path.Combine(dir,"tts.png"));
   var finalTasks=(IList)Get(w,"taskItems014");bool anySuccess=false;foreach(var tk in finalTasks){if((string)Get(tk,"type")=="TTS"&&(string)Get(tk,"status")=="成功")anySuccess=true;}
   Check(anySuccess,"unified task list records completed real TTS task");
   var history=(IList)Get(conf,"taskHistory014");Check(history.Count>=1,"task history persisted real TTS entries ("+history.Count+")");
   string lastTts=Convert.ToString(Get(conf,"ttsLastOutput014"));Check(!string.IsNullOrEmpty(lastTts)&&File.Exists(lastTts),"TTS last real result recorded: "+lastTts);

   // 6. Real segmented SAPI synthesis: by-line split, per-segment worker calls, PCM merge and segment export.
   var modeCombo=Walk(w).OfType<ComboBox>().First(c=>AutoName(c)=="TTS 分段模式");modeCombo.SelectedItem="按行分段";Pump();
   var keepBox=Walk(w).OfType<CheckBox>().First(c=>Convert.ToString(c.Content).Contains("保留分段"));keepBox.IsChecked=true;keepBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));Pump();
   voiceList=(ListBox)Walk(w).OfType<ListBox>().First(x=>AutoName(x)=="TTS 语音列表");ttsText=(TextBox)Walk(w).OfType<TextBox>().First(x=>AutoName(x)=="TTS 合成文本");ttsOut=(TextBox)Walk(w).OfType<TextBox>().First(x=>AutoName(x)=="TTS 输出文件");voiceList.SelectedIndex=0;Pump();
   string multiOut=Path.Combine(tmp,"tts-lines.wav");ttsText.Text="第一行真实合成。\r\n第二行合并测试。";ttsOut.Text=multiOut;Pump();genBtn=(Button)Walk(w).OfType<Button>().First(b=>Convert.ToString(b.Content)=="生成 WAV");genBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
   bool multiIdle=(bool)WaitField(w,"ttsBusy014",false,120000);Pump();
   Check(multiIdle&&File.Exists(multiOut),"segmented SAPI synthesis produced merged WAV");
   var wavType2=asm.GetType("WavInfo014");var mi=wavType2.GetMethod("Load",BindingFlags.Static|BindingFlags.Public).Invoke(null,new object[]{multiOut});double mpeak=(double)wavType2.GetProperty("PeakAbs",flags).GetValue(mi,null);double mdur=(double)wavType2.GetField("duration",flags).GetValue(mi);
   Check(mpeak>0.0005&&mdur>1.0,"merged multi-segment WAV is non-silent and longer than one second: "+mdur.ToString("0.00")+" s, peak "+mpeak.ToString("0.0000"));
   Check(File.Exists(Path.Combine(tmp,"tts-lines_seg001.wav"))&&File.Exists(Path.Combine(tmp,"tts-lines_seg002.wav")),"per-segment WAV export files exist");
   Console.WriteLine("PASS real by-line segmented SAPI synthesis + merge + per-segment export verified");
   // Optional real workflow: SAPI WAV -> native RVC inference when a complete local model exists.
   if(fullModel!=""){
    modeCombo.SelectedItem="整段合成";Pump();voiceList=(ListBox)Walk(w).OfType<ListBox>().First(x=>AutoName(x)=="TTS 语音列表");ttsText=(TextBox)Walk(w).OfType<TextBox>().First(x=>AutoName(x)=="TTS 合成文本");ttsOut=(TextBox)Walk(w).OfType<TextBox>().First(x=>AutoName(x)=="TTS 输出文件");
    var rvcModelCombo=Walk(w).OfType<ComboBox>().First(c=>AutoName(c)=="TTS RVC 模型");var rvcSpeakerCombo=Walk(w).OfType<ComboBox>().First(c=>AutoName(c)=="TTS RVC Speaker");
    voiceList.SelectedIndex=0;rvcModelCombo.SelectedItem=fullModel;Pump();if(rvcSpeakerCombo.Items.Count>0)rvcSpeakerCombo.SelectedIndex=0;Pump();
    string flowOut=Path.Combine(tmp,"tts-rvc-smoke.wav");ttsText.Text="你好，这是本机语音转变声测试。";ttsOut.Text=flowOut;Pump();
    var rvcBtn=Walk(w).OfType<Button>().First(b=>Convert.ToString(b.Content)=="SAPI 合成 → RVC 推理");rvcBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
    bool rvcIdle=(bool)WaitField(w,"ttsBusy014",false,300000);Pump();
    string rvcOut=Path.Combine(tmp,"tts-rvc-smoke_rvc.wav");Check(rvcIdle&&File.Exists(rvcOut),"optional TTS -> native RVC workflow produced WAV: "+Get(w,"ttsStatusMessage014"));
    var ri=wavType2.GetMethod("Load",BindingFlags.Static|BindingFlags.Public).Invoke(null,new object[]{rvcOut});Check((double)wavType2.GetProperty("PeakAbs",flags).GetValue(ri,null)>0.0005,"TTS -> RVC result is non-silent real audio");
    Console.WriteLine("PASS optional TTS -> native RVC workflow verified with model "+fullModel);
   }

   // 7. Dataset copy helper: must create a new copy and never modify the original dataset.
   string ds=Path.Combine(tmp,"dataset-src");Directory.CreateDirectory(ds);string dsFile=Path.Combine(ds,"original.wav");File.Copy(wav,dsFile,true);byte[] before=File.ReadAllBytes(dsFile);
   Set(conf,"trainDataset",ds);Set(w,"sepCurrentPrimary014",multiOut);Set(w,"sepCurrentSecondary014",wav2);Set(conf,"sepCopySecondary014",true);
   Set(w,"datasetCopiesRoot014",Path.Combine(tmp,"copies"));
   var copying=(System.Threading.Tasks.Task<string>)Call(w,"CopySepSelectedToDatasetCopy014");
   var copyWait=System.Diagnostics.Stopwatch.StartNew();
   while(!copying.IsCompleted&&copyWait.Elapsed.TotalSeconds<45){Pump();System.Threading.Thread.Sleep(10);}
   Check(copying.IsCompleted,"dataset copy completed");
   string copyMsg=copying.GetAwaiter().GetResult();int cp=copyMsg.IndexOf("副本：");int ce=copyMsg.IndexOf("（",cp);
   Check(cp>=0&&ce>cp,"dataset copy helper returned real destination: "+copyMsg);
   string copyDest=copyMsg.Substring(cp+3,ce-(cp+3));Check(Directory.Exists(copyDest),"new dataset copy directory exists");
   Check(File.Exists(Path.Combine(copyDest,"original.wav"))&&File.Exists(Path.Combine(copyDest,"tts-lines.wav"))&&File.Exists(Path.Combine(copyDest,"player-test-660.wav")),"dataset copy contains original dataset copy plus selected primary/secondary results");
   Check(File.ReadAllBytes(dsFile).SequenceEqual(before)&&Directory.GetFiles(ds).Length==1,"original dataset directory was not modified");
   Check(Path.GetFullPath(copyDest).StartsWith(Path.GetFullPath(Path.Combine(tmp,"copies"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"copy is isolated");
   Set(conf,"trainDataset","");
   Console.WriteLine("PASS training dataset copy verified isolated from original dataset");

   w.Close();Pump();Console.WriteLine("PASS window closed");
   try{Directory.Delete(tmp,true);Console.WriteLine("PASS temporary files cleaned");}catch(Exception ex){Console.WriteLine("CLEANUP_WARN "+ex.Message);}
   return 0;
  }catch(Exception ex){Console.WriteLine("PROBE_FAIL "+ex);return 1;}
  finally{try{if(Directory.Exists(tmp))Directory.Delete(tmp,true);}catch{}}
 }
}
