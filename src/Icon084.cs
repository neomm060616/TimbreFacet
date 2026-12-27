using System;
using System.Collections.Generic;

static class Icon084 {
 public const string FontName="Segoe MDL2 Assets";
 static readonly Dictionary<string,string> glyphs=new Dictionary<string,string>{
  {"nav.workspace","\uE9D9"},
  {"nav.settings","\uE7F4"},
  {"settings.gear","\uE713"},
  {"nav.workbench","\uE9E9"},
  {"nav.mixer","\uE9F3"},
  {"nav.voice","\uE9D9"},
  {"nav.library","\uE720"},
 {"nav.webui","\uE8D2"},
  {"metrics.latency","\uE823"},
  {"audio.monitor","\uE7F6"},
  {"media.record","\uE720"},
  {"account.user","\uE77B"},
  {"account.lock","\uE72E"},
  {"account.reveal","\uE7B3"},
  {"state.unknown","\uE946"}
 };
 public static string Line014(string id){
  switch(id){
   case "param.lock":return "M4,10 L20,10 L20,22 L4,22 Z M7,10 L7,7 A5,5 0 0 1 17,7 L17,10 M12,15 L12,18";
   case "param.unlock":return "M4,10 L20,10 L20,22 L4,22 Z M7,10 L7,7 A5,5 0 0 1 17,7 M12,15 L12,18";
   case "nav.menu":return "M2,4 L22,4 M2,12 L22,12 M2,20 L22,20";
   case "nav.workspace":case "nav.voice":return "M2,10 L2,14 M7,5 L7,19 M12,2 L12,22 M17,6 L17,18 M22,10 L22,14";
   case "nav.mixer":return "M4,2 L4,22 M12,2 L12,22 M20,2 L20,22 M1,7 L7,7 M9,16 L15,16 M17,10 L23,10";
   case "nav.library":return "M3,3 L21,3 L21,21 L3,21 Z M7,7 L17,7 M7,12 L17,12 M7,17 L13,17";
   case "nav.webui":return "M2,5 L10,5 L10,2 L16,8 L10,14 L10,11 L2,11 M22,19 L14,19 L14,22 L8,16 L14,10 L14,13 L22,13";
   case "audio.speech":return "M2,3 L22,3 L22,17 L12,17 L6,22 L6,17 L2,17 Z M6,8 L18,8 M6,12 L15,12";
   case "audio.split":return "M3,12 L10,12 L18,4 M10,12 L18,20 M14,4 L21,4 L21,11 M14,20 L21,20 L21,13";
   case "nav.workbench":return "M3,7 L12,2 L21,7 L21,17 L12,22 L3,17 Z M3,7 L12,12 L21,7 M12,12 L12,22";
   case "nav.tools":case "nav.settings":case "settings.gear":return "M3,5 L21,5 M3,12 L21,12 M3,19 L21,19 M8,2 L8,8 M16,9 L16,15 M10,16 L10,22";
   case "audio.monitor":return "M3,16 L3,11 A9,9 0 0 1 21,11 L21,16 M3,12 L7,12 L7,21 L3,21 Z M17,12 L21,12 L21,21 L17,21 Z";
   case "media.record":return "M12,2 A10,10 0 1 1 11.99,2 M8,8 L16,8 L16,16 L8,16 Z";
   case "account.user":return "M12,2 A4,4 0 1 1 11.99,2 M3,22 C3,11 21,11 21,22";
   default:return "M12,2 A10,10 0 1 1 11.99,2 M12,6 L12,13 L17,16";
  }
 }
 public static string Glyph(string id){
  string glyph;
  return id!=null&&glyphs.TryGetValue(id,out glyph)?glyph:null;
 }
 public static bool IsWaveform(string id){return id=="nav.workspace"||id=="nav.voice";}
}
