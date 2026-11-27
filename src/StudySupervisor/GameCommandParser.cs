using System;
using System.Text.RegularExpressions;
namespace StudySupervisor {
 internal sealed class GameCommand {
  internal string Kind; internal int Value;
  internal GameCommand(string kind,int value) {Kind=kind;Value=value;}
 }
 internal static class GameCommandParser {
  static GameCommand C(string kind,int value) {return new GameCommand(kind,value);}
  internal static int Number(string s) {
   int n;if(int.TryParse(s,out n)) return n;
   if(s=="半") return 30;
   string digits="零一二三四五六七八九";s=s.Replace('两','二');int total=0,current=0;
   foreach(char c in s) {int d=digits.IndexOf(c);if(d>=0) current=d;else if(c=='十'||c=='百') {total+=(current==0?1:current)*(c=='十'?10:100);current=0;} else return -1;}
   return total+current;
  }
  internal static GameCommand Parse(string text) {
   if(string.IsNullOrWhiteSpace(text)||text.Length>80) return null;
   string s=Regex.Replace(text.ToLowerInvariant(),@"[\s，,。.!！?？]","");
   // Whole utterance grammar: quoted speech, negations, conditions and explanations never match.
   s=Regex.Replace(s,@"^(聪音|聰音|satone)","");
   s=Regex.Replace(s,@"^(可以|能不能|能|请)?(帮我|给我|麻烦你)?","");
   s=Regex.Replace(s,@"(好吗|好不好|可以吗|一下吧|一下|吧|吗)$","");
   if(Regex.IsMatch(s,@"^(关窗(户)?|把窗(户)?关(上|掉|闭)?|关闭窗(户)?)$")) return C("window",0);
   if(Regex.IsMatch(s,@"^(开窗(户)?|把窗(户)?(打)?开|打开窗(户)?)$")) return C("window",1);
   if(Regex.IsMatch(s,@"^(把)?音乐(音量|声音)?(调|调得|调节得|放)?(小|低|轻)(一点|一些|点)?$")) return C("volumeDelta",-10);
   if(Regex.IsMatch(s,@"^(把)?音乐(音量|声音)?(调|调得|调节得|放)?(大|高|响)(一点|一些|点)?$")) return C("volumeDelta",10);
   if(Regex.IsMatch(s,@"^(把音乐静音|音乐静音|静音音乐|关闭音乐声音)$")) return C("mute",1);
   if(Regex.IsMatch(s,@"^(恢复音乐声音|取消音乐静音|音乐取消静音)$")) return C("mute",0);
   var m=Regex.Match(s,@"^(把)?音乐(音量|声音)?(调到|调成|设为|设置为)(百分之)?([0-9零一二两三四五六七八九十百]+)(%|％)?$");
   if(m.Success) {int n=Number(m.Groups[5].Value);return n>=0&&n<=100?C("volume",n):C("invalidVolume",0);}
   if(Regex.IsMatch(s,@"^(暂停)(专注|番茄钟|计时|专注计时)$")) return C("pause",0);
   if(Regex.IsMatch(s,@"^(继续|恢复)(专注|番茄钟|计时|专注计时)$")) return C("resume",0);
   if(Regex.IsMatch(s,@"^(开始|启动)(专注|番茄钟|专注计时)$")) return C("start",0);
   m=Regex.Match(s,@"^(开始|启动)?(一个)?(专注|番茄钟|专注计时)([0-9零一二两三四五六七八九十百]+)分钟$");
   if(!m.Success) m=Regex.Match(s,@"^(开始|启动)(一个)?()([0-9零一二两三四五六七八九十百]+)分钟的?(专注|番茄钟|专注计时)$");
   if(m.Success) {int n=Number(m.Groups[4].Value);return n>=1&&n<=999?C("start",n):C("invalidTimer",0);}
   return null;
  }
 }
}
