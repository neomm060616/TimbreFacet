using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Runtime.InteropServices;

static class AliasProbe014 {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateHardLink(string link,string existing,IntPtr unused);
 static Type main;
 static string resolve(string model,int id){
  return (string)main.GetMethod("speakerFile",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{model,id});
 }
 static void assert(bool ok,string name){
  if(!ok)throw new InvalidDataException(name);
  Console.WriteLine("PASS "+name);
 }
 static string newModel(string dir,int speaker,string source){
  Directory.CreateDirectory(dir);
  string graph=Path.Combine(dir,"voice.onnx");
  if(source==null)File.WriteAllText(graph,"test graph");
  else if(!CreateHardLink(graph,Path.Combine(source,"voice.onnx"),IntPtr.Zero))throw new IOException("hardlink failed");
  File.WriteAllText(Path.Combine(dir,"voice.meta.json"),"{\"speakerId\":"+speaker+",\"speakerCount\":4}");
  File.WriteAllBytes(Path.Combine(dir,"features.f32"),new byte[3072]);
  return dir;
 }
 [STAThread] static int Main(string[] args){
  try{
   main=Assembly.LoadFrom(args[0]).GetType("MainWindow");
   string root=Path.GetFullPath(args[1]);
   if(Directory.Exists(root)||File.Exists(root))throw new IOException("Test root must be new: "+root);
   string baseModel=newModel(Path.Combine(root,"main"),0,null);
   string alias=newModel(baseModel+"_s1",1,baseModel);
   newModel(baseModel+"_s2",2,null);
   newModel(baseModel+"_s3",2,baseModel);
   assert(resolve(baseModel,0)==Path.Combine(baseModel,"features.f32"),"default main index");
   assert(resolve(baseModel,1)==Path.Combine(alias,"features.f32"),"shared speaker graph uses sibling index");
   assert(resolve(alias,0)==Path.Combine(baseModel,"features.f32"),"reverse speaker lookup");
   assert(!File.Exists(resolve(baseModel,2)),"unrelated model with matching filename ignored");
   assert(!File.Exists(resolve(baseModel,3)),"metadata mismatch ignored");
   string direct=Path.Combine(baseModel,"features_spkid1.f32");
   File.WriteAllBytes(direct,new byte[3072]);assert(resolve(baseModel,1)==direct,"explicit index has priority");
   if(args.Length==3){
    string model=args[2];string other=model+"_s1";
    foreach(int id in new[]{0,1}){
     string index=resolve(model,id);
     assert(index==Path.Combine(id==0?model:other,"features.f32")&&new FileInfo(index).Length>0,
       "real trained graph speaker "+id+" index "+index+" ("+new FileInfo(index).Length+" bytes)");
    }
   }
   return 0;
  }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
 }
}
