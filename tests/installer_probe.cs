using System;
using System.IO;
using System.Reflection;
class CheckInstaller{
 [STAThread] static void Main(string[] args){
  var asm=Assembly.LoadFrom(args[0]);
  var extract=asm.GetType("Installer").GetMethod("extract",BindingFlags.Static|BindingFlags.NonPublic);
  for(int i=0;i<2;i++){
   extract.Invoke(null,new object[]{args[1],new Action<int,string>((n,s)=>{})});
   if(Directory.GetDirectories(args[1],".vc-*").Length!=0)throw new Exception("stage left behind");
   Console.WriteLine("PASS extraction "+(i+1));
  }
 }
}
